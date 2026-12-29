using Fe4.Core.Data;
using Fe4.Game.Map;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Play;

/// <summary>
/// A box over the map with lines of text. It keeps the mouse from the map. It is dark, unless it has one of the looks of the original.
/// </summary>
public partial class GameWindow : PixelPanel
{
    public const int EdgeDistance = 16;
    protected const int SmallText = 18;
    protected const int MediumText = 22;
    protected const int LargeText = 24;

    private const int EdgeWidth = 4;
    private const int PictureScale = 3;
    private const int Corner = 6;

    protected static readonly Color Dim = new(0.76f, 0.78f, 0.85f);
    protected static readonly Color Highlight = new(0.21f, 0.35f, 0.77f);
    protected static readonly Color ProblemColor = new(1, 0.72f, 0.45f);

    private Func<WindowStyle, Theme>? _look;

    protected GameWindow()
        : this(null)
    {
    }

    /// <param name="side">Paints the top edge with the color of a side. Only for a window without the look of the original.</param>
    protected GameWindow(Allegiance? side)
    {
        var style = new StyleBoxFlat { BgColor = new Color(0.05f, 0.06f, 0.1f, 0.92f) };
        style.SetCornerRadiusAll(Corner);
        style.SetContentMarginAll(12);
        style.ContentMarginLeft = style.ContentMarginRight = 16;
        if (side is { } color)
        {
            style.BorderWidthTop = EdgeWidth;
            style.BorderColor = ColorOf(color);
        }

        AddThemeStyleboxOverride("panel", style);
        AddChild(Lines);
    }

    protected VBoxContainer Lines { get; } = new();

    public override void _EnterTree()
    {
        base._EnterTree();
        ApplyLook();
        GetViewport().SizeChanged += FitPixels;
    }

    public override void _ExitTree()
    {
        GetViewport().SizeChanged -= FitPixels;
        base._ExitTree();
    }

    /// <summary>
    /// Gives it a look of the original. It has it while it is in the screens of the game, which have the pictures, so its size may
    /// change when it enters.
    /// </summary>
    /// <param name="side">See <see cref="WindowStyle.ThemeOf"/>.</param>
    protected void SetLook(WindowLook look, Allegiance? side = null) => SetLook(style => style.ThemeOf(look, side));

    /// <summary>The same with the look of the windows of a fight.</summary>
    protected void SetFightLook(int army) => SetLook(style => style.FightThemeOf(army));

    private void SetLook(Func<WindowStyle, Theme> look)
    {
        _look = look;
        if (IsInsideTree())
        {
            ApplyLook();
        }
    }

    private void ApplyLook()
    {
        if (_look is null || this.Style() is not { } style)
        {
            return;
        }

        RemoveThemeStyleboxOverride("panel");
        ThemeTypeVariation = WindowStyle.Window;
        Theme = _look(style);
        // Only for the pictures. The letters are not made of the original's pixels.
        TextureFilter = TextureFilterEnum.Nearest;
        Lines.TextureFilter = TextureFilterEnum.Linear;
        FitPixels();
    }

    private void FitPixels()
    {
        if (GetThemeStylebox("panel") is FrameBox { Height: { } height })
        {
            var pixel = PixelGrid.UnitOf(this);
            CustomMinimumSize = CustomMinimumSize with { Y = height * pixel };
            FitPixels(pixel);
            // With smaller pixels it has to be lower, and Godot only makes it higher by itself.
            if (Size.Y > CustomMinimumSize.Y)
            {
                Size = Size with { Y = CustomMinimumSize.Y };
            }
        }
    }

    /// <summary>Only for a window that is always as high as in the original, whose size depends on that of the game's window.</summary>
    /// <param name="pixel">See <see cref="PixelGrid.UnitOf"/>.</param>
    protected virtual void FitPixels(float pixel)
    {
    }

    private static Color ColorOf(Allegiance side) => side switch
    {
        Allegiance.Own => new Color(0.29f, 0.42f, 1),
        Allegiance.Enemy => new Color(0.82f, 0.29f, 0.18f),
        Allegiance.Allied => new Color(0.22f, 0.61f, 0.29f),
        _ => new Color(0.75f, 0.7f, 0.2f),
    };

    /// <summary>
    /// Puts the window next to a tile and inside the screen. It goes to the side with more room, or to the other one if
    /// that covers less. If both cover something, it can also go below or above.
    /// </summary>
    /// <param name="tile">In the units of the window, not in tiles.</param>
    /// <param name="uncovered">Other tiles that should be seen.</param>
    public void PlaceBeside(Rect2 tile, params IReadOnlyList<Rect2> uncovered)
    {
        Size = GetCombinedMinimumSize();
        var top = tile.Position.Y - EdgeDistance;
        Vector2[] sides = [new(tile.End.X + EdgeDistance, top), new(tile.Position.X - EdgeDistance - Size.X, top)];
        if (tile.GetCenter().X >= GetViewportRect().Size.X / 2)
        {
            sides = [.. sides.Reverse()];
        }

        var left = tile.GetCenter().X - Size.X / 2;
        PlaceAtFirstFree(
            [.. sides, new(left, tile.End.Y + EdgeDistance), new(left, tile.Position.Y - EdgeDistance - Size.Y)], [.. uncovered, tile]);
    }

    /// <summary>Puts the window in the first of some places, or in the one where it covers less if it covers something in all of them.</summary>
    /// <param name="uncovered">What should be seen.</param>
    protected internal void PlaceAtFirstFree(IReadOnlyList<Vector2> places, IReadOnlyList<Rect2> uncovered)
    {
        PlaceAt(places.MinBy(Covered));

        int Covered(Vector2 place)
        {
            PlaceAt(place);
            return uncovered.Count(other => GetRect().Intersects(other));
        }
    }

    /// <summary>Puts the top left corner there, or as near as it fits.</summary>
    public void PlaceAt(Vector2 position)
    {
        Size = GetCombinedMinimumSize();
        var edge = new Vector2(EdgeDistance, EdgeDistance);
        Position = position.Clamp(edge, (GetViewportRect().Size - Size - edge).Max(edge));
    }

    protected static Label Text(string text, int size = SmallText, Color? color = null)
    {
        var label = new Label();
        label.SetGameText(text);
        label.AddThemeFontSizeOverride("font_size", size);
        if (color is { } value)
        {
            label.AddThemeColorOverride("font_color", value);
        }

        return label;
    }

    /// <param name="style">One of those of <see cref="WindowStyle"/>.</param>
    protected static Label Styled(string text, int size, string style)
    {
        var label = Text(text, size);
        label.ThemeTypeVariation = style;
        return label;
    }

    /// <summary>Two texts, one at each end of the line.</summary>
    protected static HBoxContainer Pair(string name, string value, Color? valueColor = null, int size = SmallText)
    {
        var line = new HBoxContainer();
        line.AddThemeConstantOverride("separation", 28);
        var left = Text(name, size);
        left.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        line.AddChild(left);
        line.AddChild(Text(value, size, valueColor));
        return line;
    }

    /// <summary>Something that can be clicked.</summary>
    protected static PanelContainer Button(string text, Action pressed, Color color)
    {
        var button = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var style = new StyleBoxFlat { BgColor = color };
        style.SetCornerRadiusAll(Corner);
        style.ContentMarginLeft = style.ContentMarginRight = 14;
        style.ContentMarginTop = style.ContentMarginBottom = 4;
        button.AddThemeStyleboxOverride("panel", style);
        var label = Text(text);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        button.AddChild(label);
        OnClick(button, pressed);
        return button;
    }

    private static void OnClick(Control button, Action pressed) => button.GuiInput += input =>
    {
        if (IsClick(input))
        {
            button.AcceptEvent();
            pressed();
        }
    };

    /// <summary>The same with the look of the original, in a window that has it.</summary>
    /// <param name="isMain">Whether it is the one that goes on.</param>
    protected static PixelPanel StyledButton(string text, Action pressed, bool isMain = false)
    {
        var button = new PixelPanel
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            ThemeTypeVariation = isMain ? WindowStyle.MainButton : WindowStyle.Button,
            TextureFilter = TextureFilterEnum.Nearest,
        };
        var label = Styled(text, WindowStyle.SmallText, isMain ? WindowStyle.MainButtonText : WindowStyle.ButtonText);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.TextureFilter = TextureFilterEnum.Linear;
        button.AddChild(label);
        OnClick(button, pressed);
        return button;
    }

    /// <summary>A name in the color of an army, as in the windows of a fight.</summary>
    protected static PixelPanel ArmyName(string name, int army)
    {
        var tag = new PixelPanel
        {
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            ThemeTypeVariation = WindowStyle.NameOf(army),
            TextureFilter = TextureFilterEnum.Nearest,
        };
        var label = Styled(name, WindowStyle.SmallText, WindowStyle.NameTextOf(army));
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.TextureFilter = TextureFilterEnum.Linear;
        tag.AddChild(label);
        return tag;
    }

    /// <summary>A button as tall as a finger needs, and only as wide as its text.</summary>
    /// <param name="style">To change its color.</param>
    protected static PanelContainer TallButton(string text, Action pressed, Color color, out StyleBoxFlat style)
    {
        var button = Button(text, pressed, color);
        button.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        style = (StyleBoxFlat)button.GetThemeStylebox("panel");
        style.ContentMarginTop = style.ContentMarginBottom = 8;
        button.GetChild<Label>(0).AddThemeFontSizeOverride("font_size", MediumText);
        return button;
    }

    /// <summary>A list that moves up and down if it does not fit.</summary>
    protected static ScrollContainer Scrolling(Control list)
    {
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        list.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        scroll.AddChild(list);
        return scroll;
    }

    /// <summary>Moves a list to show one of its rows. It does it later, because new rows have no place yet.</summary>
    /// <param name="row">Tells which one, because by then it may be another. It may also not exist any more.</param>
    protected void ShowRow(ScrollContainer scroll, Func<int> row) => Callable.From(() =>
    {
        if (IsInstanceValid(this) && IsInsideTree() && scroll.GetChild(0) is var list && row() < list.GetChildCount())
        {
            scroll.EnsureControlVisible(list.GetChild<Control>(row()));
        }
    }).CallDeferred();

    /// <summary>The unit stands on a tile at the bottom, because the tall ones also take the tile above.</summary>
    protected static Control PlaceFor(MapUnit picture)
    {
        const int size = MapFrame.TileSize * PictureScale;
        var place = new Control { CustomMinimumSize = new Vector2(size + 16, 0), MouseFilter = MouseFilterEnum.Ignore };
        var tile = new Node2D
        {
            Position = new Vector2(8, 26),
            Scale = new Vector2(PictureScale, PictureScale),
            TextureFilter = TextureFilterEnum.Nearest,
        };
        picture.PlaceAt(Vector2I.Zero);
        tile.AddChild(picture);
        place.AddChild(tile);
        return place;
    }

    /// <summary>Takes everything out of a box.</summary>
    protected static void Empty(Node box)
    {
        foreach (var child in box.GetChildren())
        {
            box.RemoveChild(child);
            child.QueueFree();
        }
    }

    protected static bool IsClick(InputEvent input) =>
        input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true };

    protected void Clear() => Empty(Lines);
}
