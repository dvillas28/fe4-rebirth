using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Rules;

/// <summary>What the original tells of the tile under the cursor.</summary>
/// <param name="Terrain">Its number, as <see cref="TerrainData"/> counts them.</param>
/// <param name="Avoid">
/// What it adds to the avoid of a unit on the ground, in percent, or null where the original does not say it, as in the walls of a
/// castle. It is the same for any unit, though those that fly have <see cref="TerrainData.AvoidOf">another</see>.
/// </param>
/// <param name="Heals">Whether a unit can recover HP there when its phase begins.</param>
/// <param name="Castle">The castle that the tile is part of, if any. Its name goes instead of that of the terrain.</param>
/// <param name="Side">What the owner of the castle is to the player, or null if there is no castle or nobody has it.</param>
public sealed record TileSummary(int Terrain, int? Avoid, bool Heals, LocationData? Castle, Allegiance? Side)
{
    private const int GroundAvoid = 0;
    private const int CastleTerrain = 9;

    // The peaks, the cliffs and the walls.
    private static readonly int[] WithoutAvoid = [0, 2, 13];

    /// <summary>Throws an <see cref="ArgumentOutOfRangeException"/> if the tile is off the map.</summary>
    public static TileSummary Of(BattleState state, Tile tile, TerrainData terrains)
    {
        var terrain = state.Map.TerrainAt(tile);
        var castle = Castles.On(state, tile);
        return new TileSummary(
            terrain,
            WithoutAvoid.Contains(terrain) ? null : terrains.AvoidOf(terrain, GroundAvoid),
            terrain is CastleTerrain or TurnStart.ChurchTerrain,
            castle,
            castle is not null && state.CastleOwners.TryGetValue(castle.Id, out var owner)
                ? state.Armies[ChapterData.PlayerArmy].Relations[owner]
                : null);
    }
}
