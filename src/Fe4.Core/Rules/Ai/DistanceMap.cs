using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Rules.Ai;

/// <summary>
/// How far each tile is from another, for the AI. It stops as soon as it touches what it looks for, so the tiles that
/// it did not get to count as out of reach. Which target it finds first, and where it stops, depend on the order in
/// which the original looks at the tiles.
/// </summary>
internal sealed class DistanceMap
{
    /// <summary>The original gives up here.</summary>
    private const int LongestDistance = 0xFC;
    private const int Wall = 0xFF;
    private const int Unknown = 0;

    private static readonly (int X, int Y)[] SpreadOrder = [(0, -1), (-1, 0), (1, 0), (0, 1)];
    private static readonly (int X, int Y)[] EvenOrder = [(0, -1), (1, 0), (0, 1), (-1, 0)];
    private static readonly (int X, int Y)[] OddOrder = [(-1, 0), (0, 1), (1, 0), (0, -1)];

    private readonly int _width;
    private readonly int _height;
    private readonly int[] _distances;

    /// <param name="costOf">What it takes to enter a tile, or null if it cannot be entered. It can still be a target.</param>
    public DistanceMap(BattleMap map, Tile start, Func<Tile, int?> costOf, Func<Tile, bool> isTarget)
    {
        (_width, _height) = (map.Width, map.Height);
        _distances = new int[_width * _height];
        for (var i = 0; i < _distances.Length; i++)
        {
            _distances[i] = MovementRange.IsEdge(map, TileOf(i)) ? Wall : Unknown;
        }

        Found = isTarget(start) ? start : Fill(start, costOf, isTarget);
    }

    /// <summary>The target it touched first. Null if none can be reached.</summary>
    public Tile? Found { get; }

    /// <summary>Returns the distance to a tile, or null if it is unknown.</summary>
    public int? At(Tile tile) => this[tile] is var distance and not Unknown ? distance : null;

    /// <summary>
    /// Goes back from a tile towards the start, always to the nearest neighbor, until one that is accepted or until it
    /// cannot get any closer.
    /// </summary>
    public Tile WalkBack(Tile from, Func<Tile, bool> isAccepted)
    {
        var tile = from;
        // On a tie, the original takes turns between two orders.
        for (var turn = from.X; !isAccepted(tile); turn++)
        {
            Tile? next = null;
            var nearest = this[tile];
            foreach (var (x, y) in turn % 2 == 0 ? EvenOrder : OddOrder)
            {
                var neighbor = new Tile(tile.X + x, tile.Y + y);
                if (this[neighbor] != Unknown && this[neighbor] < nearest)
                {
                    (next, nearest) = (neighbor, this[neighbor]);
                }
            }

            if (next is null)
            {
                break;
            }

            tile = next.Value;
        }

        return tile;
    }

    private int this[Tile tile]
    {
        get => tile.X < 0 || tile.Y < 0 || tile.X >= _width || tile.Y >= _height ? Wall : _distances[tile.Y * _width + tile.X];
        set => _distances[tile.Y * _width + tile.X] = value;
    }

    private Tile? Fill(Tile start, Func<Tile, int?> costOf, Func<Tile, bool> isTarget)
    {
        this[start] = 1;
        var pending = new List<Tile> { start };
        for (var distance = 1; pending.Count > 0 && distance < LongestDistance; distance++)
        {
            // The last ones found go first, and those they lead to wait for the next round.
            for (var i = pending.Count - 1; i >= 0; i--)
            {
                var tile = pending[i];
                if (this[tile] != distance)
                {
                    continue;
                }

                foreach (var (x, y) in SpreadOrder)
                {
                    var next = new Tile(tile.X + x, tile.Y + y);
                    if (this[next] != Unknown)
                    {
                        continue;
                    }

                    if (costOf(next) is { } cost)
                    {
                        // The original keeps it in a byte.
                        this[next] = (distance + cost) & 0xFF;
                        pending.Add(next);
                    }
                    else
                    {
                        this[next] = Wall;
                    }

                    if (isTarget(next))
                    {
                        return next;
                    }
                }
            }

            pending.RemoveAll(tile => this[tile] == distance);
        }

        return null;
    }

    private Tile TileOf(int index) => new(index % _width, index / _width);
}
