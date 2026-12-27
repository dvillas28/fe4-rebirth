using System.Collections.Immutable;
using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Rules;

/// <summary>The way that a unit takes in an event of the chapter. It is only for the game to show.</summary>
public static class SceneRoute
{
    /// <summary>
    /// Returns the tiles of the cheapest way, without the first one. As in the original, it goes through other units, and it can
    /// come from the edge of the map or go to it.
    /// </summary>
    /// <remarks>If the terrain leaves no way, it goes straight.</remarks>
    public static ImmutableArray<Tile> Between(BattleMap map, TerrainData terrain, MovementType movement, Tile from, Tile to)
    {
        var costs = new Dictionary<Tile, int> { [to] = 0 };
        var next = new Dictionary<Tile, Tile>();
        var pending = new PriorityQueue<Tile, int>();
        pending.Enqueue(to, 0);
        // It looks from the end, so that each tile knows where to go from there.
        while (pending.TryDequeue(out var tile, out var cost))
        {
            if (tile == from)
            {
                return Follow(next, from, to);
            }

            if (cost > costs[tile] || CostOf(tile) is not { } toEnter)
            {
                continue;
            }

            foreach (var other in Neighbors(tile).Where(other => IsOnMap(map, other)))
            {
                if ((other == from || CostOf(other) is not null)
                    && (!costs.TryGetValue(other, out var known) || cost + toEnter < known))
                {
                    costs[other] = cost + toEnter;
                    next[other] = tile;
                    pending.Enqueue(other, cost + toEnter);
                }
            }
        }

        return Straight(from, to);

        // The last tile can be one that the unit could not enter, such as the edge.
        int? CostOf(Tile tile) => tile == to ? 1
            : MovementRange.IsEdge(map, tile) ? null
            : terrain.MoveCostOf(map.TerrainAt(tile), movement);
    }

    private static ImmutableArray<Tile> Follow(Dictionary<Tile, Tile> next, Tile from, Tile to)
    {
        var route = ImmutableArray.CreateBuilder<Tile>();
        for (var tile = from; tile != to;)
        {
            tile = next[tile];
            route.Add(tile);
        }

        return route.ToImmutable();
    }

    private static ImmutableArray<Tile> Straight(Tile from, Tile to)
    {
        var route = ImmutableArray.CreateBuilder<Tile>();
        for (var tile = from; tile != to;)
        {
            tile = tile.X != to.X
                ? tile with { X = tile.X + Math.Sign(to.X - tile.X) }
                : tile with { Y = tile.Y + Math.Sign(to.Y - tile.Y) };
            route.Add(tile);
        }

        return route.ToImmutable();
    }

    private static bool IsOnMap(BattleMap map, Tile tile) =>
        tile.X >= 0 && tile.Y >= 0 && tile.X < map.Width && tile.Y < map.Height;

    private static Tile[] Neighbors(Tile tile) =>
    [
        tile with { Y = tile.Y - 1 },
        tile with { X = tile.X - 1 },
        tile with { Y = tile.Y + 1 },
        tile with { X = tile.X + 1 },
    ];
}
