using Fe4.Core.Data;
using Fe4.Game.Play;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Opening;

/// <summary>What the original shows before the map of a chapter, over everything else: one screen after another, each from black to black.</summary>
/// <remarks>It does not touch the battle, so it does not matter whether the player sees it or skips it.</remarks>
public partial class ChapterOpening : CanvasLayer
{
    // Over the conversations, which have their own layer.
    private const int Front = 10;

    // How long the original stays black before each one, with the Japanese ROM. The song of the narration is asked for before, but it takes that
    // long to load, so it is heard from the first frame.
    private const int BlackBeforeNarration = 75;
    private const int BlackBeforeCard = 21;
    private const float TicksPerSecond = 60;

    // In seconds, as in the title.
    private const double Hurry = 0.35;

    private readonly List<(OpeningScreen Screen, int BlackBefore)> _screens = [];
    private readonly ColorRect _black = new() { Color = Colors.Black, MouseFilter = Control.MouseFilterEnum.Ignore };
    private OpeningSkip? _skip;
    private double _blackTime;

    // Whether the last buttons were for the screen before, and how long ago the last one was.
    private bool _isHurrying;
    private double _sinceButton = Hurry;

    public ChapterOpening()
    {
        Layer = Front;
        // After the screens, so that it knows where they are in this frame.
        ProcessPriority = 1;
        _black.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_black);
    }

    /// <summary>The map can start. From then on this only keeps away from it the buttons of whoever was hurrying.</summary>
    public event Action? Ended;

    /// <summary>What is seen now, or null once it has ended.</summary>
    public OpeningScreen? Current => _screens.FirstOrDefault().Screen;

    /// <summary>What the mouse skips it with.</summary>
    internal OpeningSkip? SkipButton => _skip;

    /// <summary>Throws the same as <see cref="Open"/> if the files are not usable.</summary>
    public static void CheckFiles(string dataFolder, string name, int chapter)
    {
        var opening = new ChapterOpening();
        try
        {
            opening.Open(dataFolder, name, chapter, hasHistory: true);
        }
        finally
        {
            opening.Free();
        }
    }

    /// <summary>Throws an <see cref="IOException"/> or <see cref="InvalidDataException"/> if the files are not usable.</summary>
    /// <param name="dataFolder">Where the extractor left its files.</param>
    /// <param name="name">What the files of the chapter are called.</param>
    /// <param name="chapter">Its number. 0 is the prologue.</param>
    /// <param name="hasHistory">Whether the history of Jugdral comes first, which the original only shows in a new game.</param>
    public void Open(string dataFolder, string name, int chapter, bool hasHistory)
    {
        var folder = Path.Combine(dataFolder, "opening");
        var data = OpeningData.Load(folder);
        if (hasHistory)
        {
            Add(new HistoryScreen(data.History), folder, blackBefore: 0);
        }

        var card = data.Card.Chapters.FirstOrDefault(card => card.Chapter == chapter)
            ?? throw new InvalidDataException($"{folder} does not have the card of the chapter {chapter}. Run the extractor again, as the README says.");

        var map = Path.Combine(dataFolder, "world-map");
        Add(NarrationScreen.Open(Path.Combine(dataFolder, "chapters", $"{name}-narration.json"), map), map, BlackBeforeNarration);
        Add(new CardScreen(data.Card, card), folder, BlackBeforeCard);
        _skip = new OpeningSkip(Skip);
        AddChild(_skip);
        Show(Current!);
    }

    /// <summary>Goes to the map at once. For the tests.</summary>
    internal void End()
    {
        while (Current is not null)
        {
            Next();
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (!@event.IsAnyButton())
        {
            return;
        }

        // Whoever presses many times to skip a screen has not seen the next one, or the map.
        _isHurrying &= _sinceButton < Hurry;
        _sinceButton = 0;
        if (_isHurrying)
        {
            GetViewport().SetInputAsHandled();
            return;
        }

        if (Current is null)
        {
            QueueFree();
            return;
        }

        // The same as with the conversations and the events.
        if (@event.IsActionPressed("open_menu") || @event.IsActionPressed("skip_event"))
        {
            Skip();
        }
        // The same as with the conversations. A click only counts if it is not on the button, so it comes later.
        else if (@event.IsActionPressed("accept") || @event.IsActionPressed("cancel"))
        {
            Current.Accept();
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
        {
            Current?.Accept();
        }
    }

    public override void _Process(double delta)
    {
        _sinceButton += delta;
        if (Current is not { } screen)
        {
            if (_sinceButton >= Hurry)
            {
                QueueFree();
            }

            return;
        }

        _skip!.Refresh(screen.CanSkip);
        if (screen.IsOver)
        {
            _blackTime += delta * TicksPerSecond;
            if (_screens.Count == 1 || _blackTime >= _screens[1].BlackBefore)
            {
                Next();
            }
        }
    }

    private void Skip()
    {
        if (Current is { CanSkip: true } screen)
        {
            screen.Skip();
        }
    }

    /// <param name="folder">With what it shows.</param>
    /// <param name="blackBefore">How long it stays black after the screen before.</param>
    private void Add(OpeningScreen screen, string folder, int blackBefore)
    {
        _screens.Add((screen, blackBefore));
        // Before loading, so that it goes away with the rest even if that fails.
        AddChild(screen);
        screen.Hide();
        screen.ProcessMode = ProcessModeEnum.Disabled;
        screen.Load(folder);
        // Also what is heard: once the title is gone, nobody could say what is wrong with it.
        foreach (var sound in screen.Song is { } song ? screen.Effects.Prepend(song) : screen.Effects)
        {
            this.Audio()?.Prepare(sound);
        }
    }

    private static void Show(OpeningScreen screen)
    {
        screen.ProcessMode = ProcessModeEnum.Inherit;
        screen.Show();
    }

    private void Next()
    {
        var old = _screens[0].Screen;
        _screens.RemoveAt(0);
        old.QueueFree();
        old.Hide();
        (_blackTime, _isHurrying) = (0, true);
        if (Current is { } next)
        {
            Show(next);
            return;
        }

        _skip!.Refresh(false);
        _black.Hide();
        Ended?.Invoke();
    }
}

/// <summary>What the mouse or a finger needs to skip the opening. It is at the top right, as in the conversations.</summary>
public partial class OpeningSkip : GameWindow
{
    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private OpeningSkip()
    {
    }

    public OpeningSkip(Action skip)
    {
        SetLook(WindowLook.Buttons);
        MouseFilter = MouseFilterEnum.Ignore;
        Lines.MouseFilter = MouseFilterEnum.Ignore;
        Lines.AddChild(StyledButton("Skip", skip));
        Hide();
    }

    public void Refresh(bool canSkip)
    {
        Visible = canSkip;
        PlaceAt(new Vector2(GetViewportRect().Size.X, 24));
    }
}
