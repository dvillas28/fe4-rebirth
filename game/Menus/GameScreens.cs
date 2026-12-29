using Fe4.Core.Data;
using Fe4.Game.Map;
using Fe4.Game.Play;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Menus;

/// <summary>Goes from the title to a battle, and back.</summary>
public partial class GameScreens : Node
{
    private const string FirstChapter = "prologue";

    internal GameAudio Sound { get; } = new();

    public GameScreens() => AddChild(Sound, false, InternalMode.Back);

    private string _dataFolder = "";

    /// <summary>The title could not open after a battle, because its files are no longer usable. Nothing is left to play on.</summary>
    public event Action<Exception>? TitleFailed;

    /// <summary>How the windows look, or null before <see cref="Open"/>.</summary>
    internal WindowStyle? Style { get; private set; }

    /// <summary>The title, or null during a battle.</summary>
    public TitleScreen? Title { get; private set; }

    /// <summary>The battle, or null in the title.</summary>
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
        // Nothing of the title needs most of the files, but whoever opens the game has to know now that they are damaged.
        var folder = MapFolderOf(FirstChapter);
        MapScreen.CheckFiles(dataFolder, FirstChapter);
        Sound.Open(dataFolder);
        Style = new WindowStyle(dataFolder);
        Style.UseLetters(settings.Letters);
        ShowTitle(folder);
    }

    private string MapFolderOf(string chapter) => Path.Combine(_dataFolder, "maps", chapter);

    private void ShowTitle(string mapFolder)
    {
        Title = new TitleScreen(Play);
        AddChild(Title);
        try
        {
            Title.Open(mapFolder);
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
            map.Open(_dataFolder, saved?.Chapter ?? FirstChapter, saved);
            map.Battle.SlotInUse = slot?.Number ?? 1;
        }
        catch (Exception error)
        {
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
            Sound.Title();
            Map = null;
            // It is what is asking to leave, so it cannot go yet.
            map.QueueFree();
            try
            {
                ShowTitle(MapFolderOf(FirstChapter));
            }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                TitleFailed?.Invoke(error);
            }
        };
        Map = map;
        Title!.QueueFree();
        Title = null;
        return null;
    }
}
