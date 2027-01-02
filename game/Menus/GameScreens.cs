using Fe4.Core.Data;
using Fe4.Game.Map;
using Fe4.Game.Opening;
using Fe4.Game.Play;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Menus;

/// <summary>Goes from the title to a battle, and back.</summary>
public partial class GameScreens : Node
{
    private const string FirstChapter = "prologue";

    // What the original calls it, which is how its card is chosen.
    private const int FirstChapterNumber = 0;

    internal GameAudio Sound { get; } = new();

    internal LastDevice Device { get; } = new();

    public GameScreens()
    {
        AddChild(Sound, false, InternalMode.Back);
        AddChild(Device, false, InternalMode.Back);
    }

    private string _dataFolder = "";

    /// <summary>The title could not open after a battle, because its files are no longer usable. Nothing is left to play on.</summary>
    public event Action<Exception>? TitleFailed;

    /// <summary>How the windows look, or null before <see cref="Open"/>.</summary>
    internal WindowStyle? Style { get; private set; }

    /// <summary>The title, or null during a battle.</summary>
    public TitleScreen? Title { get; private set; }

    /// <summary>What comes before the map of a new game, or null if it is over.</summary>
    public ChapterOpening? Opening { get; private set; }

    /// <summary>The battle, or null in the title. During <see cref="Opening"/>, it waits behind.</summary>
    public MapScreen? Map { get; private set; }

    /// <summary>
    /// Needs to be in the tree. Throws an <see cref="IOException"/>, <see cref="InvalidDataException"/> or
    /// <see cref="UnauthorizedAccessException"/> if the files are not usable.
    /// </summary>
    /// <param name="dataFolder">Where the extractor left its files.</param>
    public void Open(string dataFolder)
    {
        _dataFolder = dataFolder;
        var settings = GameSettings.Load();
        settings.Apply();
        // The title does not need most of the files, but whoever opens the game has to know now that they are damaged.
        MapScreen.CheckFiles(dataFolder, FirstChapter);
        ChapterOpening.CheckFiles(dataFolder, FirstChapter, FirstChapterNumber);
        Sound.Open(dataFolder);
        Style = new WindowStyle(dataFolder);
        Style.UseLetters(settings.Letters);
        FitLetters();
        Style.UseFont(settings.Font);
        ShowTitle(isFirst: true);
    }

    public override void _EnterTree() => GetViewport().SizeChanged += FitLetters;

    public override void _ExitTree()
    {
        GetViewport().SizeChanged -= FitLetters;
        // What is written after this has other letters again.
        LabelText.Use(null);
    }

    private void FitLetters() => Style?.FitLetters(GetViewport().GetFinalTransform().Scale.X);

    /// <param name="isFirst">Whether the game has just opened. After a battle, the menu is there at once.</param>
    private void ShowTitle(bool isFirst)
    {
        Title = new TitleScreen(Play);
        AddChild(Title);
        try
        {
            Title.Open(Path.Combine(_dataFolder, "title"), isFirst);
        }
        catch
        {
            // Half open, it would still answer to the keys.
            Title.Free();
            Title = null;
            throw;
        }
    }

    /// <summary>Starts a battle in place of the title. Returns what went wrong, and then the title stays, or null.</summary>
    /// <param name="slot">What to go on with, or null for a new game.</param>
    private string? Play(SaveSlot? slot)
    {
        var saved = slot?.Game;
        if (saved is not null && !Names.HasChapter(saved.Chapter))
        {
            return $"This version of the game does not have the chapter \"{saved.Chapter}\". Open the saved game with the version that saved it.";
        }

        var map = GD.Load<PackedScene>("res://Map/Map.tscn").Instantiate<MapScreen>();
        AddChild(map);
        try
        {
            map.Open(_dataFolder, saved?.Chapter ?? FirstChapter, saved, isWaiting: saved is null);
            map.Battle.SlotInUse = slot?.Number ?? 1;
            // As in the original, a saved game goes on from the map.
            if (saved is null)
            {
                Opening = new ChapterOpening();
                AddChild(Opening);
                Opening.Open(_dataFolder, FirstChapter, FirstChapterNumber, hasHistory: true);
            }
        }
        catch (Exception error)
        {
            Opening?.Free();
            Opening = null;
            map.Free();
            if (error is not (IOException or InvalidDataException or UnauthorizedAccessException))
            {
                throw;
            }

            GD.PushWarning(error.Message);
            return error.Message;
        }

        map.Left += () =>
        {
            Map = null;
            // It is what is asking to leave, so it cannot go yet.
            map.QueueFree();
            try
            {
                ShowTitle(isFirst: false);
            }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                TitleFailed?.Invoke(error);
            }
        };
        if (Opening is not null)
        {
            Opening.Ended += () =>
            {
                Opening = null;
                map.Begin();
            };
        }

        Sound.LeaveTitle();
        Map = map;
        Title!.QueueFree();
        Title = null;
        return null;
    }
}
