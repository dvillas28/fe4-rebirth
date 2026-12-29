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

    /// <param name="item">What is being drawn. It can be moved and scaled, but not turned.</param>
    /// <param name="place">In the units of the item.</param>
    public static PixelGrid Of(CanvasItem item, Rect2 place)
    {
        var toScreen = item.GetViewport().GetFinalTransform() * item.GetGlobalTransformWithCanvas();
        var scale = Math.Max(1, Mathf.RoundToInt(PixelSize * toScreen.Scale.X));
        var start = (toScreen * place.Position).Round();
        var end = (toScreen * place.End).Round();
        var toPixels = new Transform2D(new Vector2(scale, 0), new Vector2(0, scale), start);
        return new(scale, (end - start) / scale, toScreen.AffineInverse() * toPixels);
    }
}
