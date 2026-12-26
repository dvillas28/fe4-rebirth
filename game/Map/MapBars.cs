using Godot;

namespace Fe4.Game.Map;

/// <summary>Paints black what is past the edges of the map. It covers what sticks out of them, like a head or the cursor.</summary>
public partial class MapBars : Node2D
{
    // More than the camera ever shows. See MapFrame.
    private const int Thickness = 4 * MapFrame.TileSize;

    private Vector2 _mapSize;

    public void Start(int width, int height)
    {
        _mapSize = new Vector2(width, height) * MapFrame.TileSize;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var wide = new Vector2(_mapSize.X + 2 * Thickness, Thickness);
        var tall = new Vector2(Thickness, _mapSize.Y);
        DrawRect(new Rect2(new Vector2(-Thickness, -Thickness), wide), Colors.Black);
        DrawRect(new Rect2(new Vector2(-Thickness, _mapSize.Y), wide), Colors.Black);
        DrawRect(new Rect2(new Vector2(-Thickness, 0), tall), Colors.Black);
        DrawRect(new Rect2(new Vector2(_mapSize.X, 0), tall), Colors.Black);
    }
}
