using Fe4.Game.Play;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Map;

/// <summary>
/// Tells what each button does now, below everything else. The map and its windows leave it its place, so it covers nothing. It has
/// the buttons of what the player used last.
/// </summary>
public partial class ControlStrip : Control
{
    // In units of the interface, but for the rounding.
    private const int LeastHeight = 38;
    private const int Separation = 22;
    private const int ButtonSeparation = 8;
    private static readonly Color Background = new("#101018");

    private readonly HBoxContainer _line = new() { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore };

    private MapScreen? _map;
    private GameSettings _settings = null!;
    private LastDevice? _device;
    private InputDevice _shownDevice;
    private IReadOnlyList<ControlHint> _shown = [];

    public ControlStrip()
    {
        Visible = false;
        // The map knows that nothing of it is here.
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.BottomWide);
        var background = new ColorRect { Color = Background, MouseFilter = MouseFilterEnum.Ignore };
        background.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(background);
        _line.AddThemeConstantOverride("separation", Separation);
        _line.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(_line);
        Snap(_line);
    }

    /// <summary>How much of the bottom of the screen it takes, in the screen's pixels. 0 if it is hidden.</summary>
    public int PixelHeight => Visible ? Mathf.RoundToInt(LeastHeight * GetViewport().GetFinalTransform().Scale.Y) : 0;

    /// <summary>The same in units of the interface.</summary>
    public float Height => PixelHeight / GetViewport().GetFinalTransform().Scale.Y;

    /// <summary>What is seen now, with the names of the buttons.</summary>
    internal IReadOnlyList<(string Button, string Text)> Texts =>
        [.. _shown.Where(hint => hint.IsAvailable).Select(hint => (hint.ButtonOf(_shownDevice)!, hint.Text))];

    /// <summary>How long all of it is.</summary>
    internal Rect2 Content => _line.GetChildCount() == 0
        ? default
        : _line.GetChild<Control>(0).GetGlobalRect().Merge(_line.GetChild<Control>(-1).GetGlobalRect());

    public override void _EnterTree() => GetViewport().SizeChanged += Fit;

    public override void _ExitTree() => GetViewport().SizeChanged -= Fit;

    public void Start(MapScreen map, GameSettings settings)
    {
        (_map, _settings) = (map, settings);
        for (Node? owner = this; owner is not null; owner = owner.GetParent())
        {
            if (owner is Menus.GameScreens screens)
            {
                _device = screens.Device;
            }
        }

        Theme = this.Style()?.ThemeOf(WindowLook.DarkScreen, null);
        Refresh();
    }

    public override void _Process(double delta) => Refresh();

    /// <summary>Shows what the buttons do now. Whoever is about to use the room of the screen calls it, so that it knows how much there is.</summary>
    public void Refresh()
    {
        // The map can also be opened without the screens of the game, which have the pictures.
        if (_map is null || Theme is null || _device is null)
        {
            return;
        }

        var device = _device.Current;
        // An event takes the whole screen and has its own buttons in sight. With a finger there are no buttons.
        var isSeen = _settings.ShowsControls && device != InputDevice.Touch && !_map.Battle.Playback.Scene.IsInEvent;
        if (isSeen != Visible)
        {
            Visible = isSeen;
            // All that has a place on the screen already knows what to do when the screen has another size.
            GetViewport().EmitSignal(Viewport.SignalName.SizeChanged);
        }

        if (!isSeen)
        {
            return;
        }

        ControlHint[] hints = [.. _map.Battle.HintsFor(device).Where(hint => hint.ButtonOf(device) is not null)];
        if (device != _shownDevice || !hints.SequenceEqual(_shown))
        {
            (_shown, _shownDevice) = (hints, device);
            Write();
        }
    }

    private void Fit()
    {
        OffsetTop = -Height;
        // The letters of the original have another size in another window.
        if (Visible)
        {
            Write();
        }
    }

    private void Write()
    {
        foreach (var child in _line.GetChildren())
        {
            _line.RemoveChild(child);
            child.QueueFree();
        }

        foreach (var hint in _shown)
        {
            var pair = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Modulate = hint.IsAvailable ? Colors.White : Colors.Transparent };
            pair.AddThemeConstantOverride("separation", ButtonSeparation);
            var button = new PixelPanel
            {
                ThemeTypeVariation = WindowStyle.KeyCap,
                TextureFilter = TextureFilterEnum.Nearest,
                MouseFilter = MouseFilterEnum.Ignore,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
            };
            button.AddChild(Text(hint.ButtonOf(_shownDevice)!, WindowStyle.ButtonText));
            pair.AddChild(button);
            var text = Text(hint.Text, "");
            text.CustomMinimumSize = new Vector2(hint.Others.Append(hint.Text).Max(WidthOf), 0);
            pair.AddChild(text);
            Snap(pair);
            Snap(button);
            _line.AddChild(pair);
        }
    }

    /// <summary>
    /// Puts what a box has on whole pixels of the screen, each time that it gets its place. Between two of them, the letters of the
    /// original would lose some of their lines.
    /// </summary>
    private static void Snap(Container box) => box.SortChildren += () =>
    {
        var scale = box.GetViewport().GetFinalTransform().Scale;
        foreach (var child in box.GetChildren().Cast<Control>())
        {
            child.Position = (child.Position * scale).Round() / scale;
        }
    };

    private static float WidthOf(string text) =>
        Mathf.Ceil(LabelText.FontFor(text, WindowStyle.FightText).GetStringSize(text, fontSize: WindowStyle.FightText).X);

    private static Label Text(string text, string style)
    {
        var label = new Label { ThemeTypeVariation = style, MouseFilter = MouseFilterEnum.Ignore };
        label.AddThemeFontSizeOverride("font_size", WindowStyle.FightText);
        label.SetGameText(text);
        return label;
    }
}

public static class ScreenRoom
{
    /// <summary>
    /// How much of the screen there is for a node of the map, from the top left: all but the <see cref="ControlStrip"/>. Out of the map,
    /// all of it.
    /// </summary>
    public static Vector2 Room(this CanvasItem item)
    {
        var screen = item.GetViewportRect().Size;
        for (Node? owner = item; owner is not null; owner = owner.GetParent())
        {
            if (owner is MapScreen map)
            {
                return screen - new Vector2(0, map.Strip.Height);
            }
        }

        return screen;
    }
}
