using System.Collections.Immutable;
using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Rules;

/// <summary>An attack that the rules allow.</summary>
/// <param name="Destination">Where the unit attacks from.</param>
/// <param name="Slot">The place in its inventory of the weapon, counted from 0.</param>
/// <param name="IsAssault">See <see cref="AttackOrder"/>.</param>
public sealed record AttackChoice(Tile Destination, int Slot, int TargetId, bool IsAssault);

/// <summary>
/// What a unit can be asked to do in its turn: where it can end and whom it can attack from there.
/// <see cref="BattleRunner"/> accepts all of it.
/// </summary>
public sealed class UnitChoices
{
    /// <summary>Up to this range, the original goes around the unit. Beyond, it goes row by row.</summary>
    private const int NearRange = 2;

    private readonly BattleState _state;
    private readonly BattleUnit _unit;
    private readonly BattleForecaster _forecaster;
    private readonly ImmutableArray<int> _slots;

    /// <param name="unitId">One of the army whose phase it is, which has not acted.</param>
    public UnitChoices(
        BattleState state, int unitId, TerrainData terrain, HolyBloodData holyBlood, BattleForecaster forecaster)
    {
        (_state, _unit, _forecaster) = (state, state.Unit(unitId), forecaster);
        if (!CanAct(state, _unit))
        {
            throw new ArgumentException(
                $"Unit {unitId} cannot act now. Choose one that {nameof(CanAct)} accepts.", nameof(unitId));
        }

        if (_unit.InsideCastle is not null)
        {
            _state = Castles.GoOut(state, _unit)!;
            _unit = _state.Unit(unitId);
        }

        Range = _unit.CantoMovement is { } left
            ? MovementRange.OfCanto(state, unitId, terrain, left)
            : MovementRange.Of(state, unitId, terrain, holyBlood);
        // After attacking it can only move.
        _slots = _unit.CantoMovement is not null
            ? []
            : [.. Enumerable.Range(0, _unit.Inventory.Length)
                .Where(slot => Equipment.CanEquip(_unit, _unit.Inventory[slot].Item, holyBlood))
                .OrderByDescending(slot => slot == _unit.EquippedSlot)];
    }

    public MovementRange Range { get; }

    /// <summary>
    /// Whether a unit can move: in its army's phase, once, and awake. During Canto, nobody else can. Nor can who is inside a
    /// castle and cannot go out.
    /// </summary>
    public static bool CanAct(BattleState state, BattleUnit unit) =>
        unit.Army == state.ActiveArmy
        && !unit.HasActed
        && (unit.Status != UnitStatus.Sleep || unit.MustLeaveGate)
        && (unit.InsideCastle is null || Castles.GoOut(state, unit) is not null)
        && state.Units.All(other => other.CantoMovement is null || other.Id == unit.Id);

    /// <summary>
    /// Whether the unit can wait on a tile. Not at the gate of its army's home castle, where it has to go in or guard. The rules
    /// let it attack from there, but these choices leave it out until the game can ask what to do next, which is part of DAN-75.
    /// </summary>
    public bool CanEndAt(Tile tile) => Range.CanStopAt(tile) && !_state.IsOwnHomeGate(tile, _unit.Army);

    /// <summary>
    /// Returns every attack from a tile. The equipped weapon comes first, and the targets of each weapon follow the
    /// original's order.
    /// </summary>
    public ImmutableArray<AttackChoice> AttacksFrom(Tile tile)
    {
        if (_slots.IsEmpty || !CanEndAt(tile))
        {
            return [];
        }

        var there = _state.With(_unit with { Position = tile });
        return
        [
            .. from isAssault in new[] { true, false }
               from slot in _slots
               from target in InOrder(there.Units.Where(other => IsTarget(there, slot, other, isAssault)), tile, slot)
               select new AttackChoice(tile, slot, target.Id, isAssault),
        ];
    }

    /// <summary>
    /// Returns, for each weapon that can reach a target, the attack that takes the least movement. The one that takes
    /// the least of all comes first, and the equipped weapon goes before others that take the same. An assault is only
    /// for weapons that cannot attack in any other way.
    /// </summary>
    public ImmutableArray<AttackChoice> AttacksOn(int targetId)
    {
        var target = _state.Unit(targetId);
        // From farther away no weapon reaches.
        var farthest = _slots.IsEmpty ? 0 : _slots.Max(slot => Math.Max(WeaponIn(slot).MaxRange, NearRange));
        var stops =
            from y in Enumerable.Range(-farthest, 2 * farthest + 1)
            from x in Enumerable.Range(-farthest, 2 * farthest + 1)
            where Math.Abs(x) + Math.Abs(y) <= farthest
            select new Tile(target.Position.X + x, target.Position.Y + y);
        return
        [
            .. stops.SelectMany(stop => AttacksFrom(stop))
                .Where(attack => attack.TargetId == targetId)
                .GroupBy(attack => attack.Slot)
                .Select(attacks => attacks
                    .OrderBy(attack => attack.IsAssault)
                    .ThenByDescending(attack => Range.MovementLeftAt(attack.Destination))
                    .ThenBy(attack => Range.PathTo(attack.Destination).Length)
                    .First())
                .OrderByDescending(attack => Range.MovementLeftAt(attack.Destination))
                .ThenBy(attack => _slots.IndexOf(attack.Slot)),
        ];
    }

    private bool IsTarget(BattleState there, int slot, BattleUnit other, bool isAssault)
    {
        var unit = there.Unit(_unit.Id);
        if (there.RelationBetween(unit, other) != Allegiance.Enemy
            || (isAssault
                && (WeaponIn(slot).MinRange != 1 || !(there.IsAcrossGate(unit, other) || there.IsAcrossGate(other, unit)))))
        {
            return false;
        }

        return _forecaster.Of(there, unit.Id, slot, other.Id, isAssault).Attacker.StrikesPerTurn > 0;
    }

    /// <summary>Near ones, clockwise from above and the farthest first. With a weapon that reaches farther, row by row.</summary>
    private IEnumerable<BattleUnit> InOrder(IEnumerable<BattleUnit> targets, Tile from, int slot) =>
        WeaponIn(slot).MaxRange > NearRange
            ? targets.OrderBy(target => target.Position.Y).ThenBy(target => target.Position.X)
            : targets
                .OrderBy(target => Angle(target.Position.X - from.X, target.Position.Y - from.Y))
                .ThenByDescending(target => Math.Abs(target.Position.X - from.X) + Math.Abs(target.Position.Y - from.Y));

    /// <summary>Returns a number that grows clockwise from straight up.</summary>
    private static double Angle(int x, int y) => (Math.Atan2(x, -y) + 2 * Math.PI) % (2 * Math.PI);

    private WeaponData WeaponIn(int slot) => _unit.Inventory[slot].Item.Weapon!;
}
