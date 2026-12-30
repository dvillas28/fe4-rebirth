using Fe4.Core.Battle;
using Godot;

namespace Fe4.Game.Map;

/// <summary>
/// Marks the tiles that the enemies can attack. It has stripes and an edge, so that it does not look like the range of a unit, which
/// goes over it, even to someone who sees both colors as the same.
/// </summary>
public partial class DangerOverlay : Node2D
{
    private const int Size = MapFrame.TileSize;
    private const float EdgeWidth = 1.5f;

    // So that its button does not make it flicker.
    private const float FadeSeconds = 0.12f;

    // The shader tells them apart by their green.
    private static readonly Color InsideColor = new(0.62f, 0.12f, 0.85f, 0.2f);
    private static readonly Color EdgeColor = new(0.93f, 0.6f, 1, 0.95f);

    private IReadOnlySet<Tile> _tiles = new HashSet<Tile>();

    public DangerOverlay()
    {
        // As in HealGlow, C# lets go of what Godot already keeps.
        using var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Map/danger_zone.gdshader") };
        Material = material;
        Visible = false;
        Modulate = Colors.Transparent;
    }

    /// <summary>Whether it is on the map, or coming to it.</summary>
    public bool IsShown { get; private set; }

    /// <summary>The tiles that it marks when it is shown.</summary>
    public IReadOnlySet<Tile> Tiles => _tiles;

    /// <summary>Shows or hides it, which takes a moment.</summary>
    public void Fade(bool isShown) => IsShown = isShown;

    /// <summary>Shows or hides it in this same frame, because of what else begins or ends on the map.</summary>
    public void Cut(bool isShown)
    {
        (IsShown, Visible) = (isShown, isShown);
        Modulate = isShown ? Colors.White : Colors.Transparent;
    }

    public void ShowTiles(IReadOnlySet<Tile> tiles)
    {
        _tiles = tiles;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        var opacity = Mathf.MoveToward(Modulate.A, IsShown ? 1 : 0, (float)delta / FadeSeconds);
        if (opacity != Modulate.A)
        {
            Modulate = new Color(1, 1, 1, opacity);
        }

        Visible = opacity > 0;
    }

    public override void _Draw()
    {
        // The tiles that go together in a row are only one rectangle, because there may be more than a thousand.
        foreach (var start in _tiles.Where(tile => !_tiles.Contains(tile with { X = tile.X - 1 })))
        {
            var end = start.X + 1;
            while (_tiles.Contains(start with { X = end }))
            {
                end++;
            }

            DrawRect(new Rect2(start.X * Size, start.Y * Size, (end - start.X) * Size, Size), InsideColor);
        }

        foreach (var (x, y) in _tiles)
        {
            var (left, top) = (x * Size, y * Size);
            DrawEdge(new Tile(x, y - 1), new Rect2(left, top, Size, EdgeWidth));
            DrawEdge(new Tile(x, y + 1), new Rect2(left, top + Size - EdgeWidth, Size, EdgeWidth));
            DrawEdge(new Tile(x - 1, y), new Rect2(left, top, EdgeWidth, Size));
            DrawEdge(new Tile(x + 1, y), new Rect2(left + Size - EdgeWidth, top, EdgeWidth, Size));
        }
    }

    private void DrawEdge(Tile outside, Rect2 line)
    {
        if (!_tiles.Contains(outside))
        {
            DrawRect(line, EdgeColor);
        }
    }
}
