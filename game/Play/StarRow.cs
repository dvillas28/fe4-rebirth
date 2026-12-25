using Godot;

namespace Fe4.Game.Play;

/// <summary>Some stars in a row. They are drawn because the font does not have any.</summary>
public partial class StarRow : Control
{
    private const int Points = 5;
    private const float Radius = 9;
    private const float InnerRadius = 3.8f;
    private const float Width = 20;

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private StarRow()
    {
    }

    public StarRow(int count)
    {
        Count = count;
        CustomMinimumSize = new Vector2(count * Width, 2 * Radius);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public int Count { get; }

    public override void _Draw()
    {
        for (var i = 0; i < Count; i++)
        {
            var center = new Vector2((i + 0.5f) * Width, Size.Y / 2);
            DrawColoredPolygon(
                [
                    .. Enumerable.Range(0, 2 * Points).Select(corner =>
                        center + Vector2.Up.Rotated(corner * Mathf.Pi / Points) * (corner % 2 == 0 ? Radius : InnerRadius)),
                ],
                Colors.White);
        }
    }
}
