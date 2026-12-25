using Fe4.Core.Battle;
using Fe4.Core.Rules;
using Godot;

namespace Fe4.Game.Map;

/// <summary>Colors the tiles a unit can go to and those it can attack, and draws the way to one of them.</summary>
public partial class RangeOverlay : Node2D
{
    private const int Size = MapFrame.TileSize;

    // The original's: blue to move and red to attack.
    private static readonly Color MoveColor = new(0.2f, 0.43f, 1, 0.42f);
    private static readonly Color AttackColor = new(0.92f, 0.2f, 0.2f, 0.42f);
    private static readonly Color GridColor = new(1, 1, 1, 0.16f);
    private static readonly Color RouteColor = new(1, 0.89f, 0.48f);
    private static readonly Color RouteEdge = new(0.05f, 0.05f, 0.12f, 0.6f);

    private readonly List<(Rect2 Place, Color Color)> _tiles = [];
    private Vector2[] _route = [];

    /// <summary>The way shown, with the tile where it starts. Empty if there is none.</summary>
    public IReadOnlyList<Tile> Route { get; private set; } = [];

    public bool HasRange => _tiles.Count > 0;

    /// <summary>Whether a tile has the color of those to go to.</summary>
    public bool IsMarkedToMove(Tile tile) => _tiles.Contains((RectOf(tile), MoveColor));

    /// <param name="canEndAt">Which tiles the unit can go to.</param>
    public void ShowRange(MovementRange range, Func<Tile, bool> canEndAt, int width, int height)
    {
        _tiles.Clear();
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var tile = new Tile(x, y);
                if (canEndAt(tile))
                {
                    _tiles.Add((RectOf(tile), MoveColor));
                }
                else if (range.CanAttack(tile))
                {
                    _tiles.Add((RectOf(tile), AttackColor));
                }
            }
        }

        ShowRoute([]);
    }

    /// <param name="route">With the tile where it starts, or empty to show none.</param>
    public void ShowRoute(IReadOnlyList<Tile> route)
    {
        Route = route;
        _route = [.. route.Select(tile => RectOf(tile).GetCenter())];
        QueueRedraw();
    }

    public void Clear()
    {
        _tiles.Clear();
        ShowRoute([]);
    }

    public override void _Draw()
    {
        foreach (var (place, color) in _tiles)
        {
            DrawRect(place, color);
            DrawRect(place.Grow(-0.25f), GridColor, filled: false, width: 0.5f);
        }

        if (_route.Length < 2)
        {
            return;
        }

        var end = _route[^1];
        var forward = (end - _route[^2]).Normalized();
        var aside = new Vector2(-forward.Y, forward.X);
        Vector2[] tip = [end + forward * 5, end - forward * 3 + aside * 5, end - forward * 3 - aside * 5];
        // It stops before the end, so as not to show behind the tip.
        Vector2[] line = [.. _route[..^1], end - forward * 2];
        DrawPolyline(line, RouteEdge, 4.5f);
        DrawPolyline([.. tip, tip[0]], RouteEdge, 1.5f);
        DrawPolyline(line, RouteColor, 2.5f);
        DrawColoredPolygon(tip, RouteColor);
    }

    private static Rect2 RectOf(Tile tile) => new(tile.X * Size, tile.Y * Size, Size, Size);
}
