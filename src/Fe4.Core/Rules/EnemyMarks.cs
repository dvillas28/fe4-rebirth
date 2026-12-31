using System.Collections.Immutable;
using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Rules;

/// <summary>
/// The enemies that the player follows, to see only where those can attack. The original has nothing like it. Nothing in the battle
/// depends on them.
/// </summary>
public sealed class EnemyMarks
{
    public static readonly EnemyMarks None = new([]);

    private EnemyMarks(ImmutableSortedSet<int> unitIds) => UnitIds = unitIds;

    /// <summary>The numbers of the marked ones in the battle.</summary>
    public ImmutableSortedSet<int> UnitIds { get; }

    public bool IsEmpty => UnitIds.IsEmpty;

    /// <summary>
    /// Whether a unit can be marked: any enemy on the map, even one that cannot attack now. It has no zone until it can, and the mark tells who
    /// to look at when it wakes up.
    /// </summary>
    public static bool CanMark(BattleState state, BattleUnit unit) => unit.InsideCastle is null && CanKeep(state, unit);

    /// <summary>Whether a marked one keeps its mark, which it also does inside a castle.</summary>
    private static bool CanKeep(BattleState state, BattleUnit unit) =>
        DangerZone.IsEnemy(state, unit) && unit.Status != UnitStatus.Captive;

    /// <summary>Marks an enemy, or takes its mark away.</summary>
    public EnemyMarks Switch(BattleState state, int unitId)
    {
        if (!CanMark(state, state.Unit(unitId)))
        {
            throw new InvalidOperationException($"Unit {unitId} is not an enemy that can be marked. Ask CanMark before.");
        }

        return new EnemyMarks(UnitIds.Contains(unitId) ? UnitIds.Remove(unitId) : UnitIds.Add(unitId));
    }

    /// <summary>
    /// Returns those that are still enemies in a battle. Whoever falls, leaves or changes sides loses its mark, and does not get it
    /// back. It is the same object if nobody does.
    /// </summary>
    public EnemyMarks In(BattleState state)
    {
        if (IsEmpty)
        {
            return this;
        }

        var kept = UnitIds.Intersect(state.AllUnits.Where(unit => CanKeep(state, unit)).Select(unit => unit.Id));
        return kept.Count == UnitIds.Count ? this : new EnemyMarks(kept);
    }

    /// <summary>Returns every tile that some of them can attack. See <see cref="DangerZone"/>.</summary>
    public IReadOnlySet<Tile> ZoneIn(BattleState state, TerrainData terrain, HolyBloodData holyBlood) =>
        DangerZone.Of(state, UnitIds.Contains, terrain, holyBlood);

    /// <summary>
    /// Returns the zone of every enemy from that of the marked ones, without working theirs out again. Many enemies may change in a
    /// moment, and each one takes its time.
    /// </summary>
    /// <param name="own">What <see cref="ZoneIn"/> gives for the same battle.</param>
    public IReadOnlySet<Tile> WholeZoneIn(BattleState state, IReadOnlySet<Tile> own, TerrainData terrain, HolyBloodData holyBlood)
    {
        var zone = new HashSet<Tile>(DangerZone.Of(state, id => !UnitIds.Contains(id), terrain, holyBlood));
        zone.UnionWith(own);
        return zone;
    }
}
