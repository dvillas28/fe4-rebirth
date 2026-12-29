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

    private (WindowLook Look, Allegiance? Side)? _look;

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    protected GameWindow()
        : this(null)
    {
    }

    /// <param name="side">Paints the top edge with the color of a side.</param>
    public GameWindow(Allegiance? side)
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
    }

    /// <summary>
    /// Gives it a look of the original. It has it while it is in the screens of the game, which have the pictures, so its size may
    /// change when it enters.
    /// </summary>
    /// <param name="side">See <see cref="WindowStyle.ThemeOf"/>.</param>
    protected void SetLook(WindowLook look, Allegiance? side = null)
    {
        _look = (look, side);
        if (IsInsideTree())
        {
            ApplyLook();
        }
    }

    private void ApplyLook()
    {
        if (_look is not { } look || this.Style() is not { } style)
        {
            return;
        }

        RemoveThemeStyleboxOverride("panel");
        ThemeTypeVariation = WindowStyle.Window;
        Theme = style.ThemeOf(look.Look, look.Side);
        // Only for the pictures. The letters are not made of the original's pixels.
        TextureFilter = TextureFilterEnum.Nearest;
        Lines.TextureFilter = TextureFilterEnum.Linear;
    }

    public static Color ColorOf(Allegiance side) => side switch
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
        PlaceAt(sides.Append(new(left, tile.End.Y + EdgeDistance)).Append(new(left, tile.Position.Y - EdgeDistance - Size.Y)).MinBy(Covered));

        int Covered(Vector2 side)
        {
            PlaceAt(side);
            return uncovered.Append(tile).Count(other => GetRect().Intersects(other));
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
        button.GuiInput += input =>
        {
            if (IsClick(input))
            {
                button.AcceptEvent();
                pressed();
            }
        };
        return button;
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
