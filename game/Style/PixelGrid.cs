using Godot;

namespace Fe4.Game.Style;

/// <summary>
/// Where to draw a picture of the original so that each of its pixels takes a whole number of the screen's, whatever the size of the
/// game's window is. Otherwise some would look wider than their neighbors.
/// </summary>
/// <param name="Scale">How many of the screen's pixels each one takes.</param>
/// <param name="Size">Of the place to draw in, in the picture's pixels.</param>
/// <param name="ToItem">From the picture's pixels, with 0 at the top left of the place, to the units of what is being drawn.</param>
public readonly record struct PixelGrid(int Scale, Vector2 Size, Transform2D ToItem)
{
    /// <summary>
    /// How many units of the interface each pixel takes, but for the rounding. The map starts as close as this, so the pixels of both
    /// are alike.
    /// </summary>
    public const int PixelSize = 3;

    /// <summary>How many units of the interface each pixel really takes, which depends on the size of the game's window.</summary>
    /// <param name="item">It has to be in the tree.</param>
    /// <param name="scale">How many of the screen's pixels each one takes, or null for the same as in the rest of the interface.</param>
    public static float UnitOf(CanvasItem item, int? scale = null)
    {
        var toScreen = ToScreen(item).Scale.X;
        return (scale ?? ScaleOf(toScreen)) / toScreen;
    }

    /// <param name="item">What is being drawn. It can be moved and scaled, but not turned.</param>
    /// <param name="place">In the units of the item.</param>
    /// <param name="scale">How many of the screen's pixels each one takes, or null for the same as in the rest of the interface.</param>
    public static PixelGrid Of(CanvasItem item, Rect2 place, int? scale = null)
    {
        var toScreen = ToScreen(item);
        var side = scale ?? ScaleOf(toScreen.Scale.X);
        var start = (toScreen * place.Position).Round();
        var end = (toScreen * place.End).Round();
        var toPixels = new Transform2D(new Vector2(side, 0), new Vector2(0, side), start);
        return new(side, (end - start) / side, toScreen.AffineInverse() * toPixels);
    }

    /// <summary>Draws a picture at the top left of the place.</summary>
    /// <param name="item">What is being drawn.</param>
    /// <param name="region">What to draw of the picture.</param>
    /// <param name="offset">From the top left of the place, in pixels of the picture.</param>
    public void Draw(CanvasItem item, Texture2D picture, Rect2 region, Vector2 offset = default)
    {
        item.DrawSetTransformMatrix(ToItem);
        item.DrawTextureRectRegion(picture, new Rect2(offset, region.Size), region);
        item.DrawSetTransformMatrix(Transform2D.Identity);
    }

    private static Transform2D ToScreen(CanvasItem item) => item.GetViewport().GetFinalTransform() * item.GetGlobalTransformWithCanvas();

    private static int ScaleOf(float toScreen) => Math.Max(1, Mathf.RoundToInt(PixelSize * toScreen));
}
