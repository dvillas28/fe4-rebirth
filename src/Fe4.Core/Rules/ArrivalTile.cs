using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Rules;

/// <summary>Where a unit that an event brings ends up when someone is already on its tile.</summary>
internal static class ArrivalTile
{
    /// <summary>What going through someone costs, on top of the terrain.</summary>
    private const int UnitCost = 8;

    /// <summary>The original does not look farther than this.</summary>
    private const int LongestDistance = 0xFB;

    /// <summary>Returns the unit's own tile, or the nearest free one that it can reach from there.</summary>
    /// <remarks>
    /// The original looks for it like this: it goes tile by tile from the nearest to the farthest, and takes the first free
    /// one it sees next to one of them, even if another costs less. At the same distance, the last one found goes first.
    /// </remarks>
    public static Tile Nearest(BattleState state, BattleUnit unit, TerrainData terrain)
    {
        if (state.UnitAt(unit.Position) is null)
        {
            return unit.Position;
        }

        var costs = terrain.MoveCostIndexes[(int)unit.Class.MovementType];
        var found = new List<(Tile Tile, int Distance)> { (unit.Position, 1) };
        var seen = new HashSet<Tile> { unit.Position };
        for (var distance = 1; distance <= LongestDistance; distance++)
        {
            for (var i = found.Count - 1; i >= 0; i--)
            {
                if (found[i].Distance != distance)
                {
                    continue;
                }

                foreach (var next in Neighbors(found[i].Tile))
                {
                    if (MovementRange.IsEdge(state.Map, next)
                        || costs[state.Map.TerrainAt(next)] is not { } cost
                        || !seen.Add(next))
                    {
                        continue;
                    }

                    if (state.UnitAt(next) is null)
                    {
                        return next;
                    }

                    found.Add((next, distance + cost + 1 + UnitCost));
                }
            }
        }

        throw new InvalidOperationException(
            $"Character {unit.Character.Id} has no free tile near ({unit.Position.X}, {unit.Position.Y}) to arrive at.");
    }

    private static Tile[] Neighbors(Tile tile) =>
    [
        tile with { Y = tile.Y - 1 },
        tile with { X = tile.X - 1 },
        tile with { Y = tile.Y + 1 },
        tile with { X = tile.X + 1 },
    ];
}
