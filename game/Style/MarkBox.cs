using Godot;

namespace Fe4.Game.Style;

/// <summary>What marks the chosen row of a list: a band, and the original's hand at its left.</summary>
public partial class MarkBox : StyleBox
{
    private readonly Texture2D _hand = null!;
    private readonly Color _band;

    /// <summary>For Godot, which needs to be able to create any resource by itself.</summary>
    private MarkBox()
    {
    }

    public MarkBox(Texture2D hand, Color band) => (_hand, _band) = (hand, band);

    public override void _Draw(Rid toCanvasItem, Rect2 rect)
    {
        RenderingServer.CanvasItemAddRect(toCanvasItem, rect, _band);
        var grid = PixelGrid.Of(GetCurrentItemDrawn(), rect);
        var size = _hand.GetSize();
        var place = new Vector2(0, MathF.Round((grid.Size.Y - size.Y) / 2));
        RenderingServer.CanvasItemAddSetTransform(toCanvasItem, grid.ToItem);
        RenderingServer.CanvasItemAddTextureRect(toCanvasItem, new Rect2(place, size), _hand.GetRid());
        RenderingServer.CanvasItemAddSetTransform(toCanvasItem, Transform2D.Identity);
    }
}
