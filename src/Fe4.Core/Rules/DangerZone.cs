using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Rules;

/// <summary>Where the enemies of the player can attack in their next phase. The original only shows the range of one unit at a time.</summary>
public static class DangerZone
{
    /// <summary>
    /// Returns every tile that some enemy can attack from where the units are now. It does not look at what the enemies plan, which
    /// the player cannot know, so some of them may not come. Units that another army has as neutral or allied do not count.
    /// </summary>
    public static IReadOnlySet<Tile> Of(BattleState state, TerrainData terrain, HolyBloodData holyBlood) =>
        Of(state, _ => true, terrain, holyBlood);

    /// <summary>Returns the part of the zone that is of some of the enemies.</summary>
    /// <param name="counts">Whether an enemy counts, by its number in the battle.</param>
    internal static IReadOnlySet<Tile> Of(BattleState state, Func<int, bool> counts, TerrainData terrain, HolyBloodData holyBlood)
    {
        var zone = new HashSet<Tile>();
        foreach (var unit in state.Units.Where(unit => IsEnemy(state, unit) && counts(unit.Id)))
        {
            AddAttacksOf(zone, state, unit, terrain, holyBlood);
        }

        return zone;
    }

    /// <summary>
    /// Returns every tile that a unit can attack, also those that it can enter, which <see cref="MovementRange.CanAttack"/> leaves
    /// out. None if its status does not let it act or it has no weapon that it can use now.
    /// </summary>
    public static IReadOnlySet<Tile> Of(BattleState state, int unitId, TerrainData terrain, HolyBloodData holyBlood)
    {
        var zone = new HashSet<Tile>();
        AddAttacksOf(zone, state, state.Unit(unitId), terrain, holyBlood);
        return zone;
    }

    internal static bool IsEnemy(BattleState state, BattleUnit unit) =>
        state.Armies[unit.Army].Relations[ChapterData.PlayerArmy] == Allegiance.Enemy;

    /// <summary>
    /// Whether its status lets a unit act once its phase begins. Most only count down when a turn begins, but those that give a
    /// reward do it then too.
    /// </summary>
    private static bool CanActInItsPhase(BattleUnit unit) => unit.Status switch
    {
        UnitStatus.Sleep or UnitStatus.Captive => false,
        UnitStatus.Cured or UnitStatus.Freelancer => unit.StatusTurnsLeft == 1,
        _ => true,
    };

    private static void AddAttacksOf(
        HashSet<Tile> zone, BattleState state, BattleUnit unit, TerrainData terrain, HolyBloodData holyBlood)
    {
        if (!CanActInItsPhase(unit))
        {
            return;
        }

        WeaponData[] weapons =
        [
            .. unit.Inventory
                .Where(carried => carried.Item.EquipmentType == EquipmentType.Weapon && Equipment.IsUseful(unit, carried.Item, holyBlood))
                .Select(carried => carried.Item.Weapon!),
        ];
        if (weapons.Length == 0)
        {
            return;
        }

        var isGuarding = state.IsGuarding(unit);
        var range = isGuarding
            ? MovementRange.InPlace(state, unit.Id, holyBlood)
            : MovementRange.Of(state, unit.Id, terrain, holyBlood);
        var offsets = OffsetsOf(weapons);
        foreach (var stop in range.Stops)
        {
            foreach (var (x, y) in offsets)
            {
                var target = new Tile(stop.X + x, stop.Y + y);
                if (!MovementRange.IsEdge(state.Map, target))
                {
                    zone.Add(target);
                }
            }
        }

        // Between a castle and its gate, a weapon that reaches one tile is enough.
        if (!weapons.Any(weapon => weapon.MinRange == 1))
        {
            return;
        }

        if (isGuarding)
        {
            zone.Add(unit.Position with { Y = unit.Position.Y + BattleState.GateDistance });
        }

        foreach (var castle in state.Locations.Where(place => place.Kind == LocationKind.Castle && IsOfFoe(place)))
        {
            if (range.CanStopAt(BattleState.EntranceOf(castle)))
            {
                zone.Add(new Tile(castle.X, castle.Y));
            }
        }

        bool IsOfFoe(LocationData castle) => state.CastleOwners.TryGetValue(castle.Id, out var owner)
            && state.Armies[unit.Army].Relations[owner] == Allegiance.Enemy;
    }

    /// <summary>Returns how far from the unit is each tile that some of the weapons reach.</summary>
    private static (int X, int Y)[] OffsetsOf(WeaponData[] weapons)
    {
        var farthest = weapons.Max(weapon => weapon.MaxRange);
        return
        [
            .. from y in Enumerable.Range(-farthest, 2 * farthest + 1)
               from x in Enumerable.Range(-farthest, 2 * farthest + 1)
               let distance = Math.Abs(x) + Math.Abs(y)
               where weapons.Any(weapon => distance >= weapon.MinRange && distance <= weapon.MaxRange)
               select (x, y),
        ];
    }
}
