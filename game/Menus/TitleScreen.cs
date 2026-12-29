using Fe4.Game.Play;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Menus;

/// <summary>The first thing the player sees: the title of the original with the emblem of the project, and the main menu after pressing a button.</summary>
public partial class TitleScreen : Control
{
    public const string Notice = "A fan project, not affiliated with Nintendo or Intelligent Systems.";

    private const int MessageWidth = 900;
    private const int NoticeText = 18;

    // In seconds. Less than what the menu takes to appear, so whoever waits for it can choose at once.
    private const double Hurry = 0.35;

    private readonly TitleStage _stage = new();

    // What makes room for another window.
    private readonly Control _content = new() { MouseFilter = MouseFilterEnum.Ignore };
    private readonly VBoxContainer _menuPlace = new() { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore };
    private readonly TitleMessage _message = new(MessageWidth);
    private readonly Func<SaveSlot?, string?> _play = _ => null;
    private GameSettings _settings = null!;
    private ChoiceMenu? _menu;
    private SaveScreen? _saves;
    private ControlsScreen? _controls;
    private Action _goBack = () => { };

    // Whether the last buttons were to get to the menu, and how long ago the last one was.
    private bool _isHurrying;
    private double _sinceButton;

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private TitleScreen()
    {
    }

    /// <param name="play">
    /// Starts a new game, or goes on with a saved one. Returns what went wrong, or null if nothing did.
    /// </param>
    public TitleScreen(Func<SaveSlot?, string?> play)
    {
        _play = play;
        SetAnchorsPreset(LayoutPreset.FullRect);
        // Before opening, so that they go away with the title even if that fails.
        AddChild(_stage);
        AddContent();
    }

    /// <summary>The window to load or to delete a game, if it is open.</summary>
    public SaveScreen? Saves => _saves;

    /// <summary>How to play, if it is open.</summary>
    public ControlsScreen? Controls => _controls;

    /// <summary>Whether the player has got to the menu.</summary>
    public bool HasMenu => _menu is not null;

    /// <summary>The main menu or the options. Only if <see cref="HasMenu"/>.</summary>
    public ChoiceMenu Menu => _menu!;

    internal TitleStage Stage => _stage;

    /// <summary>What went wrong the last time.</summary>
    public string Message => _message.Content;

    /// <summary>Needs to be in the tree. Throws an <see cref="IOException"/> or <see cref="InvalidDataException"/> if the files are not usable.</summary>
    /// <param name="folder">Where the extractor left the title.</param>
    /// <param name="isFirst">Whether to put it together before the player's eyes. Otherwise it opens with the menu.</param>
    public void Open(string folder, bool isFirst)
    {
        _settings = GameSettings.Load();
        _stage.Load(folder);
        if (isFirst)
        {
            // The scenes of the intro go here, before it.
            _stage.Begin();
        }
        else
        {
            _stage.OpenAtOnce();
            OpenMainMenu();
        }
    }

    /// <summary>Goes to the menu without waiting for anything. For the tests.</summary>
    internal void ShowMenu()
    {
        _stage.Rise(isInstant: true);
        OpenMenuIfRisen();
    }

    public override void _Input(InputEvent @event)
    {
        if (_menu is null)
        {
            if (IsAnyButton(@event))
            {
                GetViewport().SetInputAsHandled();
                _sinceButton = 0;
                GoOn();
            }

            return;
        }

        // Whoever presses many times to get here has not seen what there is to choose.
        if (_isHurrying && IsAnyButton(@event))
        {
            _isHurrying = _sinceButton < Hurry;
            _sinceButton = 0;
            if (_isHurrying)
            {
                GetViewport().SetInputAsHandled();
                return;
            }
        }

        Action? action = @event.IsActionPressed("accept") ? Accept
            : @event.IsActionPressed("cancel") ? () => _goBack()
            : null;
        if (action is not null)
        {
            GetViewport().SetInputAsHandled();
            action();
        }
    }

    public override void _Process(double delta)
    {
        _sinceButton += delta;
        if (_menu is null)
        {
            OpenMenuIfRisen();
            return;
        }

        // The directions are read here, and not from their events.
        if (_isHurrying && _sinceButton < Hurry)
        {
            return;
        }

        var x = Pressed("cursor_left", "cursor_right");
        var y = Pressed("cursor_up", "cursor_down");
        var jump = x != 0 ? x : Pressed("previous_unit", "next_unit");
        if (_controls is not null)
        {
            if (jump != 0)
            {
                _controls.Jump(jump);
            }
        }
        else if (_saves is not null && (x != 0 || y != 0))
        {
            _saves.Move(x, y);
        }
        else if (_saves is null && y != 0)
        {
            _menu.Move(y);
        }
        else if (_saves is null && x != 0)
        {
            _menu.Change(x);
        }

        static int Pressed(StringName negative, StringName positive) =>
            (Input.IsActionJustPressed(positive) ? 1 : 0) - (Input.IsActionJustPressed(negative) ? 1 : 0);
    }

    /// <summary>Of any device. The wheel, the sticks and the keys that only go with others are not buttons.</summary>
    private static bool IsAnyButton(InputEvent input) => input switch
    {
        InputEventKey key => key is { Pressed: true, Echo: false } && key.Keycode is not (Key.Shift or Key.Ctrl or Key.Alt or Key.Meta),
        InputEventMouseButton button => button.Pressed && button.ButtonIndex
            is not (MouseButton.WheelUp or MouseButton.WheelDown or MouseButton.WheelLeft or MouseButton.WheelRight),
        InputEventJoypadButton button => button.Pressed,
        _ => false,
    };

    /// <summary>First the title is whole, and then it makes room for the menu.</summary>
    private void GoOn()
    {
        if (!_stage.IsWhole)
        {
            _stage.Skip();
        }
        else if (!_stage.IsRising)
        {
            this.Sound("title-fade");
            _stage.Rise();
            _isHurrying = true;
        }
    }

    private void OpenMenuIfRisen()
    {
        if (_menu is null && _stage.IsRisen)
        {
            OpenMainMenu();
        }
    }

    private void Accept()
    {
        if (_saves is not null)
        {
            _saves.Accept();
        }
        else if (_controls is null)
        {
            _menu!.Choose();
        }
    }

    private void AddContent()
    {
        _content.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(_content);
        _menuPlace.SetAnchorsPreset(LayoutPreset.BottomWide);
        _menuPlace.OffsetBottom = -TitleStage.NoticeHeight;
        // Also when the window of the game changes, because the borders do too.
        _menuPlace.MinimumSizeChanged += MakeRoom;
        _content.AddChild(_menuPlace);
        // Over the emblem, right above the menu.
        _message.SetAnchorsPreset(LayoutPreset.CenterBottom);
        (_message.GrowHorizontal, _message.GrowVertical) = (GrowDirection.Both, GrowDirection.Begin);
        _content.AddChild(_message);
        MakeRoom();
        AddNotice(Notice, HorizontalAlignment.Center, 0);
        AddNotice(About.Version, HorizontalAlignment.Right, 16);
    }

    private void AddNotice(string text, HorizontalAlignment side, int margin)
    {
        var notice = new Label
        {
            Text = text,
            HorizontalAlignment = side,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        notice.AddThemeFontSizeOverride("font_size", NoticeText);
        _stage.AddChild(notice);
        notice.SetAnchorsPreset(LayoutPreset.BottomWide);
        (notice.OffsetTop, notice.OffsetBottom, notice.OffsetRight) = (-TitleStage.NoticeHeight, 0, -margin);
    }

    private void OpenMainMenu() => OpenMainMenu(null);

    /// <param name="selected">The place of the one marked at first, or null for the one the player most likely wants.</param>
    private void OpenMainMenu(int? selected)
    {
        var slots = SaveScreen.Slots.Read();
        var latest = SaveSlots.LatestOf(slots);
        var isEmpty = slots.All(slot => slot.IsEmpty);
        Open(
            new ChoiceMenu(
                [
                    new Choice("New game", () => Play(null)),
                    new Choice(
                        "Continue",
                        () => Play(latest),
                        latest is null ? null : SaveScreen.SummaryOf(latest),
                        latest is not null ? null : isEmpty ? "There are no saved games" : "No saved game can be loaded. Load game says why"),
                    new Choice("Load game", () => OpenSaves(SavePurpose.Load), Problem: isEmpty ? "There are no saved games" : null),
                    new Choice("Delete game", () => OpenSaves(SavePurpose.Delete), Problem: isEmpty ? "There are no saved games" : null),
                    new Choice("Options", () => OpenOptions(0)),
                    new Choice("Controls", OpenControls),
                    new Choice("Quit", () => GetTree().Quit()),
                ],
                selected ?? (latest is null ? 0 : 1)),
            () => { });
    }

    private void Play(SaveSlot? saved) => _message.Say(_play(saved) ?? "");

    private void OpenOptions(int selected) =>
        Open(OptionsMenu.Create(_settings, this.Style(), selected, OpenOptions), () =>
        {
            this.Sound("cancel");
            OpenMainMenu(4);
        });

    private void OpenControls()
    {
        ShowContent(false);
        ControlsScreen controls = null!;
        controls = new ControlsScreen(Close);
        (_controls, _goBack) = (controls, Close);
        AddChild(controls);

        void Close()
        {
            this.Sound("cancel");
            controls.QueueFree();
            controls.Hide();
            _controls = null;
            ShowContent(true);
            OpenMainMenu(5);
        }
    }

    /// <summary>The windows of the saved games and the controls need the place of the emblem.</summary>
    private void ShowContent(bool isShown) => _content.Visible = _stage.ShowsEmblem = isShown;

    private void Open(ChoiceMenu menu, Action goBack)
    {
        // It may be the one that is telling what was chosen.
        foreach (var old in _menuPlace.GetChildren())
        {
            _menuPlace.RemoveChild(old);
            old.QueueFree();
        }

        _message.Say("");
        (_menu, _goBack) = (menu, goBack);
        menu.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        _menuPlace.AddChild(menu);
        MakeRoom();
    }

    /// <summary>The options are taller than the main menu, and the emblem leaves them the place they need.</summary>
    private void MakeRoom()
    {
        _stage.MenuRoom = Math.Max(TitleStage.MenuHeight, _menuPlace.GetCombinedMinimumSize().Y);
        _menuPlace.OffsetTop = _message.OffsetTop = _message.OffsetBottom = -TitleStage.NoticeHeight - _stage.MenuRoom;
    }

    /// <param name="purpose">To load or to delete.</param>
    private void OpenSaves(SavePurpose purpose)
    {
        ShowContent(false);
        SaveScreen saves = null!;
        saves = purpose == SavePurpose.Delete
            ? new SaveScreen(SaveScreen.Slots.Read(), purpose, current: 1, Delete, Close)
            : new SaveScreen(SaveScreen.Slots.Read(), purpose, current: null, _play, Close);
        (_saves, _goBack) = (saves, saves.GoBack);
        AddChild(saves);

        string? Delete(SaveSlot slot)
        {
            bool isDeleted;
            try
            {
                isDeleted = SaveScreen.Slots.TryDelete(slot);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                return $"The game could not be deleted. Check that its folder can be written. {error.Message}";
            }

            saves.Refresh(SaveScreen.Slots.Read());
            // Another window of the game changed it, and nobody has been asked about losing what it has now.
            return isDeleted ? null : $"Slot {slot.Number} had changed, so nothing was deleted. Now you see what it has.";
        }

        void Close()
        {
            saves.QueueFree();
            saves.Hide();
            _saves = null;
            ShowContent(true);
            // With nothing left to load or to delete, a new game is all there is.
            OpenMainMenu(SaveScreen.Slots.Read().All(slot => slot.IsEmpty) ? null : purpose == SavePurpose.Load ? 2 : 3);
        }
    }
}

/// <summary>What went wrong with what was chosen in the title. It is seen only while it says something.</summary>
public partial class TitleMessage : GameWindow
{
    private readonly Label _text = Styled("", WindowStyle.SmallText, WindowStyle.Problem);

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private TitleMessage()
    {
    }

    /// <param name="width">Of its text, in units of the interface.</param>
    public TitleMessage(int width)
    {
        SetLook(WindowLook.Menu);
        _text.CustomMinimumSize = new Vector2(width, 0);
        _text.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _text.HorizontalAlignment = HorizontalAlignment.Center;
        Lines.AddChild(_text);
        Hide();
    }

    public string Content => _text.Text;

    public void Say(string text)
    {
        _text.SetGameText(text);
        Visible = text.Length > 0;
        // With less to say it has to be lower, and Godot only makes it higher by itself.
        ResetSize();
    }
}
