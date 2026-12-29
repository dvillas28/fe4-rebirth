using Godot;

namespace Fe4.Game.Style;

/// <summary>A window of the original, of any size: its border, and its pattern as many times as it fits.</summary>
public partial class FrameBox : StyleBox
{
    private readonly Texture2D _picture = null!;
    private readonly Rect2 _seen;
    private readonly Vector2 _topLeft;
    private readonly Vector2 _bottomRight;
    private readonly Color _color = Colors.White;

    /// <summary>For Godot, which needs to be able to create any resource by itself.</summary>
    private FrameBox()
    {
    }

    /// <param name="border">How many pixels of each side of the picture do not repeat.</param>
    public FrameBox(Texture2D picture, int border)
        : this(picture, new Vector2(border, border), new Vector2(border, border), Colors.White, isStrip: false)
    {
    }

    private FrameBox(Texture2D picture, Vector2 topLeft, Vector2 bottomRight, Color color, bool isStrip)
    {
        (_picture, _color) = (picture, color);
        // The pictures have some room around that nobody sees. With it, the window would look smaller than it is.
        using var image = picture.GetImage();
        _seen = image.GetUsedRect();
        Height = isStrip ? (int)_seen.Size.Y : null;
        _topLeft = (topLeft - _seen.Position).Max(Vector2.Zero);
        _bottomRight = (bottomRight - (picture.GetSize() - _seen.End)).Max(Vector2.Zero);
    }

    /// <summary>How many pixels high the window always is, or null if it can have any height.</summary>
    public int? Height { get; }

    /// <summary>A window that only repeats to the sides, so it is always as high as its picture.</summary>
    /// <param name="border">How many pixels of the left and of the right do not repeat.</param>
    /// <param name="color">What to multiply the picture by.</param>
    public static FrameBox Strip(Texture2D picture, int border, Color color) => Strip(picture, border, border, color);

    /// <summary>The same when each side has its own.</summary>
    public static FrameBox Strip(Texture2D picture, int left, int right, Color color) =>
        new(picture, new Vector2(left, 0), new Vector2(right, 0), color, isStrip: true);

    public override void _Draw(Rid toCanvasItem, Rect2 rect)
    {
        var grid = PixelGrid.Of(GetCurrentItemDrawn(), rect);
        RenderingServer.CanvasItemAddSetTransform(toCanvasItem, grid.ToItem);
        RenderingServer.CanvasItemAddNinePatch(
            toCanvasItem,
            new Rect2(Vector2.Zero, new Vector2(grid.Size.X, Height ?? grid.Size.Y)),
            _seen,
            _picture.GetRid(),
            _topLeft,
            _bottomRight,
            RenderingServer.NinePatchAxisMode.Tile,
            RenderingServer.NinePatchAxisMode.Tile,
            modulate: _color);
        RenderingServer.CanvasItemAddSetTransform(toCanvasItem, Transform2D.Identity);
    }
}
