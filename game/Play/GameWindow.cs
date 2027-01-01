using Fe4.Core.Data;
using Fe4.Game.Map;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Play;

/// <summary>
/// A box over the map with lines of text. It keeps the mouse from the map. Each one asks for its look with
/// <see cref="SetLook(WindowLook, Allegiance?)"/>.
/// </summary>
public partial class GameWindow : PixelPanel
{
    public const int EdgeDistance = 16;

    private const int PictureScale = 3;
    protected const int PictureSize = MapFrame.TileSize * PictureScale;

    private Func<WindowStyle, Theme>? _look;
    private bool _fillsRoom;

    // How much of the bottom of the screen it has left free.
    private float _taken;

    protected GameWindow() => AddChild(Lines);

    protected VBoxContainer Lines { get; } = new();

    public override void _EnterTree()
    {
        base._EnterTree();
        FitRoom();
        ApplyLook();
        GetViewport().SizeChanged += FitRoom;
        GetViewport().SizeChanged += FitPixels;
    }

    public override void _ExitTree()
    {
        GetViewport().SizeChanged -= FitRoom;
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

        ThemeTypeVariation = WindowStyle.Window;
        Theme = _look(style);
        // Only for the pictures. The letters are not made of the original's pixels.
        TextureFilter = TextureFilterEnum.Nearest;
        Lines.TextureFilter = TextureFilterEnum.Linear;
        FitPixels();
    }

    /// <summary>Makes it as large as what there is of the screen for it. See <see cref="ScreenRoom.Room"/>.</summary>
    protected void FillRoom()
    {
        _fillsRoom = true;
        SetAnchorsPreset(LayoutPreset.FullRect);
    }

    /// <summary>Those that go in the middle also go in that of what there is.</summary>
    private void FitRoom()
    {
        var taken = GetViewportRect().Size.Y - this.Room().Y;
        if (taken == _taken)
        {
            return;
        }

        _taken = taken;
        if (_fillsRoom)
        {
            OffsetBottom = -taken;
        }
        else if (IsInMiddle)
        {
            PlaceInMiddle();
        }
    }

    /// <summary>Puts one that is <see cref="IsInMiddle"/> in its place again, only as high as what it has inside.</summary>
    protected void PlaceInMiddle() => OffsetTop = OffsetBottom = -_taken / 2;

    /// <summary>Whether it is in the middle of the screen, and grows from there.</summary>
    protected bool IsInMiddle { get; init; }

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
        if (tile.GetCenter().X >= this.Room().X / 2)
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
        Position = position.Clamp(edge, (this.Room() - Size - edge).Max(edge));
    }

    protected static Label Text(string text, int size)
    {
        var label = new Label();
        label.AddThemeFontSizeOverride("font_size", size);
        label.SetGameText(text);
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
    protected static HBoxContainer Pair(string name, string value, int size)
    {
        var line = new HBoxContainer();
        line.AddThemeConstantOverride("separation", 28);
        var left = Text(name, size);
        left.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        line.AddChild(left);
        line.AddChild(Text(value, size));
        return line;
    }

    private static void OnClick(Control button, Action pressed) => button.GuiInput += input =>
    {
        if (IsClick(input))
        {
            button.AcceptEvent();
            pressed();
        }
    };

    /// <summary>Something that can be clicked.</summary>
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
        tag.AddChild(label);
        return tag;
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
        var place = new Control { CustomMinimumSize = new Vector2(PictureSize + 16, 0), MouseFilter = MouseFilterEnum.Ignore };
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
