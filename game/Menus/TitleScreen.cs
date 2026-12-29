using Fe4.Core.Data;
using Fe4.Game.Map;
using Fe4.Game.Play;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Menus;

/// <summary>The first thing the player sees: the project's emblem, which has its name, over a map, and the main menu.</summary>
public partial class TitleScreen : Control
{
    public const string Notice = "A fan project, not affiliated with Nintendo or Intelligent Systems.";

    private const int EmblemSize = 250;

    // At the bottom, for the notice and the version.
    private const int NoticeHeight = 34;

    private readonly MapCamera _camera = new() { IsHeld = true };
    private readonly MapView _view = new();
    private readonly VBoxContainer _content = new() { Alignment = BoxContainer.AlignmentMode.Center };
    // As tall as the main menu with a reason below, so that the emblem stays where it is.
    private readonly VBoxContainer _menuPlace = new() { CustomMinimumSize = new Vector2(0, 356) };
    private readonly Label _message = new();
    private readonly Func<SaveSlot?, string?> _play = _ => null;
    private GameSettings _settings = null!;
    private ChoiceMenu _menu = null!;
    private SaveScreen? _saves;
    private ControlsScreen? _controls;
    private Action _goBack = () => { };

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
        AddChild(_view);
        AddChild(_camera);
        AddShade();
        AddContent();
    }

    /// <summary>The window to load or to delete a game, if it is open.</summary>
    public SaveScreen? Saves => _saves;

    /// <summary>How to play, if it is open.</summary>
    public ControlsScreen? Controls => _controls;

    public ChoiceMenu Menu => _menu;

    /// <summary>What went wrong the last time.</summary>
    public string Message => _message.Text;

    /// <summary>Needs to be in the tree. Throws an <see cref="IOException"/> or <see cref="InvalidDataException"/> if the map's files are not usable.</summary>
    /// <param name="mapFolder">Of the map behind the menu.</param>
    public void Open(string mapFolder)
    {
        _settings = GameSettings.Load();
        var map = MapData.Load(mapFolder);
        _view.Show(map, mapFolder);
        _camera.Start(_view, map.Width, map.Height, alwaysFills: true);
        OpenMainMenu();
    }

    public override void _Input(InputEvent @event)
    {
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

    private void Accept()
    {
        if (_saves is not null)
        {
            _saves.Accept();
        }
        else if (_controls is null)
        {
            _menu.Choose();
        }
    }

    private void AddShade()
    {
        var shade = new ColorRect { Color = new Color(0.02f, 0.03f, 0.08f, 0.68f) };
        shade.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(shade);
    }

    private void AddContent()
    {
        _content.SetAnchorsPreset(LayoutPreset.FullRect);
        _content.OffsetBottom = -NoticeHeight;
        _content.AddThemeConstantOverride("separation", 4);
        AddChild(_content);
        _content.AddChild(new TextureRect
        {
            Texture = GD.Load<Texture2D>("res://Menus/emblem.png"),
            CustomMinimumSize = new Vector2(EmblemSize, EmblemSize),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = TextureFilterEnum.LinearWithMipmaps,
        });
        _content.AddChild(new Control { CustomMinimumSize = new Vector2(0, 8) });
        _content.AddChild(_menuPlace);
        Centered(_message, 18, new Color(1, 0.72f, 0.45f));
        _message.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _message.CustomMinimumSize = new Vector2(900, 54);
        _message.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        _content.AddChild(_message);

        var notice = Centered(new Label(), 15, new Color(0.76f, 0.78f, 0.85f));
        notice.Text = Notice;
        notice.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide);
        notice.OffsetTop = -NoticeHeight;
        notice.OffsetBottom = -12;
        AddChild(notice);

        var version = new Label { Text = About.Version, HorizontalAlignment = HorizontalAlignment.Right };
        version.AddThemeFontSizeOverride("font_size", 15);
        version.AddThemeColorOverride("font_color", new Color(0.76f, 0.78f, 0.85f));
        version.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide);
        (version.OffsetTop, version.OffsetBottom, version.OffsetRight) = (-NoticeHeight, -12, -16);
        AddChild(version);
    }

    private static Label Centered(Label label, int size, Color color)
    {
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        return label;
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

    private void Play(SaveSlot? saved) => _message.SetGameText(_play(saved) ?? "");

    private void OpenOptions(int selected) =>
        Open(OptionsMenu.Create(_settings, this.Style(), selected, OpenOptions), () =>
        {
            this.Sound("cancel");
            OpenMainMenu(4);
        });

    private void OpenControls()
    {
        _content.Hide();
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
            _content.Show();
            OpenMainMenu(5);
        }
    }

    private void Open(ChoiceMenu menu, Action goBack)
    {
        // It may be the one that is telling what was chosen.
        foreach (var old in _menuPlace.GetChildren())
        {
            _menuPlace.RemoveChild(old);
            old.QueueFree();
        }

        _message.Text = "";
        (_menu, _goBack) = (menu, goBack);
        menu.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        _menuPlace.AddChild(menu);
    }

    /// <param name="purpose">To load or to delete.</param>
    private void OpenSaves(SavePurpose purpose)
    {
        _content.Hide();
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
            _content.Show();
            // With nothing left to load or to delete, a new game is all there is.
            OpenMainMenu(SaveScreen.Slots.Read().All(slot => slot.IsEmpty) ? null : purpose == SavePurpose.Load ? 2 : 3);
        }
    }
}
