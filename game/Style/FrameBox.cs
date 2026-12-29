using Godot;

namespace Fe4.Game.Style;

/// <summary>A window of the original, of any size: its border, and its pattern as many times as it fits.</summary>
public partial class FrameBox : StyleBox
{
    private readonly Texture2D _picture = null!;
    private readonly Rect2 _seen;
    private readonly Vector2 _topLeft;
    private readonly Vector2 _bottomRight;

    /// <summary>For Godot, which needs to be able to create any resource by itself.</summary>
    private FrameBox()
    {
    }

    /// <param name="border">How many pixels of each side of the picture do not repeat.</param>
    public FrameBox(Texture2D picture, int border)
    {
        _picture = picture;
        // The pictures have some room around that nobody sees. With it, the window would look smaller than it is.
        using var image = picture.GetImage();
        _seen = image.GetUsedRect();
        var sides = new Vector2(border, border);
        _topLeft = sides - _seen.Position;
        _bottomRight = sides - (picture.GetSize() - _seen.End);
    }

    public override void _Draw(Rid toCanvasItem, Rect2 rect)
    {
        var grid = PixelGrid.Of(GetCurrentItemDrawn(), rect);
        RenderingServer.CanvasItemAddSetTransform(toCanvasItem, grid.ToItem);
        RenderingServer.CanvasItemAddNinePatch(
            toCanvasItem,
            new Rect2(Vector2.Zero, grid.Size),
            _seen,
            _picture.GetRid(),
            _topLeft,
            _bottomRight,
            RenderingServer.NinePatchAxisMode.Tile,
            RenderingServer.NinePatchAxisMode.Tile);
        RenderingServer.CanvasItemAddSetTransform(toCanvasItem, Transform2D.Identity);
    }
}
