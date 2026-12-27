using System.Collections.Immutable;
using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Rules;

/// <summary>An attack that the rules allow.</summary>
/// <param name="Destination">Where the unit attacks from.</param>
/// <param name="Slot">The place in its inventory of the weapon, counted from 0.</param>
/// <param name="IsAssault">See <see cref="AttackOrder"/>.</param>
public sealed record AttackChoice(Tile Destination, int Slot, int TargetId, bool IsAssault);

/// <summary>A way to heal someone that the rules allow.</summary>
/// <param name="Destination">Where the unit heals from.</param>
/// <param name="Slot">The place in its inventory of the staff, counted from 0.</param>
/// <param name="HpAfter">What the target will have.</param>
public sealed record HealChoice(Tile Destination, int Slot, int TargetId, int HpAfter);

/// <summary>What a unit can do with the castle or the village where it is. In the original's order.</summary>
public enum PlaceAction
{
    /// <summary>See <see cref="EnterCastleOrder"/>.</summary>
    Enter,

    /// <summary>See <see cref="VisitCastleOrder"/>. The original also calls it to enter.</summary>
    VisitCastle,

    /// <summary>See <see cref="SeizeOrder"/>.</summary>
    Seize,

    /// <summary>See <see cref="VisitVillageOrder"/>.</summary>
    Visit,

    /// <summary>See <see cref="GuardCastleOrder"/>.</summary>
    Guard,
}

/// <summary>
/// What a unit can be asked to do in its turn: where it can end, what it can do there and whom it can attack or heal.
/// <see cref="BattleRunner"/> accepts all of it.
/// </summary>
public sealed class UnitChoices
{
    /// <summary>Up to this range, the original goes around the unit. Beyond, it goes row by row.</summary>
    private const int NearRange = 2;

    private readonly BattleState _state;
    private readonly BattleUnit _unit;
    private readonly BattleForecaster _forecaster;
    private readonly HolyBloodData _holyBlood;
    private readonly ImmutableArray<int> _slots;
    private readonly ImmutableArray<int> _staves;
    private readonly bool _leavesItsPost;

    /// <param name="unitId">One of the army whose phase it is, which has not acted.</param>
    /// <param name="goesOut">
    /// Whether a unit that guards a castle leaves it, which needs <see cref="CanLeavePost"/>. One that is inside always goes out.
    /// </param>
    public UnitChoices(
        BattleState state,
        int unitId,
        TerrainData terrain,
        HolyBloodData holyBlood,
        BattleForecaster forecaster,
        bool goesOut = false)
    {
        (_state, _unit, _forecaster, _holyBlood) = (state, state.Unit(unitId), forecaster, holyBlood);
        if (!CanAct(state, _unit))
        {
            throw new ArgumentException(
                $"Unit {unitId} cannot act now. Choose one that {nameof(CanAct)} accepts.", nameof(unitId));
        }

        if (goesOut && !CanLeavePost(state, _unit))
        {
            throw new ArgumentException(
                $"Unit {unitId} cannot go out. Ask it only of one that {nameof(CanLeavePost)} accepts.", nameof(goesOut));
        }

        _leavesItsPost = goesOut;
        if (goesOut || _unit.InsideCastle is not null)
        {
            _state = Castles.GoOut(state, _unit)!;
            _unit = _state.Unit(unitId);
        }

        Range = _unit.CantoMovement is { } left
            ? MovementRange.OfCanto(_state, unitId, terrain, left)
            : _state.IsGuarding(_unit) ? MovementRange.InPlace(_state, unitId, holyBlood)
            : MovementRange.Of(_state, unitId, terrain, holyBlood);
        // After attacking it can only move.
        _slots = _unit.CantoMovement is not null
            ? []
            : [.. Enumerable.Range(0, _unit.Inventory.Length)
                .Where(slot => Equipment.CanEquip(_unit, _unit.Inventory[slot].Item, holyBlood))
                .OrderByDescending(slot => slot == _unit.EquippedSlot)];
        _staves = _unit.CantoMovement is not null ? [] : Healing.StavesOf(_unit, holyBlood);
    }

    public MovementRange Range { get; }

    /// <summary>Where the unit starts from. If it goes out of a castle, the gate.</summary>
    public Tile Start => _unit.Position;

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

    /// <summary>Whether a unit guards a castle and can leave it by the gate.</summary>
    public static bool CanLeavePost(BattleState state, BattleUnit unit) => CanAct(state, unit)
        && unit.InsideCastle is null
        && unit.CantoMovement is null
        && Castles.GoOut(state, unit) is not null;

    /// <summary>Whether the unit can go to a tile and do something there.</summary>
    public bool CanEndAt(Tile tile) => Range.CanStopAt(tile);

    /// <summary>
    /// Whether the unit can wait on a tile. One of the player's cannot at the gate of its home castle: there it has to go in or
    /// guard, also after it attacks. The rest go in by themselves.
    /// </summary>
    public bool CanWaitAt(Tile tile) => CanEndAt(tile)
        && (_unit.Army != ChapterData.PlayerArmy || !_state.IsOwnHomeGate(tile, _unit.Army));

    /// <summary>Returns what the unit can do with the castle or the village of a tile, apart from fighting.</summary>
    public ImmutableArray<PlaceAction> PlaceActionsAt(Tile tile)
    {
        if (!CanEndAt(tile))
        {
            return [];
        }

        var unit = _unit with { Position = tile };
        if (_state.IsGuarding(unit))
        {
            var gate = tile with { Y = tile.Y + BattleState.GateDistance };
            return unit.CantoMovement is null && _state.IsOwnHomeGate(gate, unit.Army) ? [PlaceAction.Enter] : [];
        }

        var isPlayer = unit.Army == ChapterData.PlayerArmy;
        var actions = ImmutableArray.CreateBuilder<PlaceAction>();
        Add(PlaceAction.Enter, _state.IsOwnHomeGate(tile, unit.Army));
        Add(
            PlaceAction.VisitCastle,
            isPlayer && Castles.OfSideAt(_state, unit) is { } visited && visited.Id != _state.Armies[unit.Army].HomeCastle);
        Add(PlaceAction.Seize, Castles.CanTake(unit) && Castles.ToTake(_state, unit) is not null);
        Add(PlaceAction.Visit, isPlayer && Places.OpenVillageAt(_state, tile) is not null);
        Add(
            PlaceAction.Guard,
            !_leavesItsPost
                && Castles.OfSideAt(_state, unit) is { } castle
                && _state.UnitAt(new Tile(castle.X, castle.Y)) is null);
        return actions.ToImmutable();

        void Add(PlaceAction action, bool isAllowed)
        {
            if (isAllowed)
            {
                actions.Add(action);
            }
        }
    }

    /// <summary>Returns those to whom the unit can give its gold from a tile, in the original's order.</summary>
    public ImmutableArray<BattleUnit> GiftTargetsFrom(Tile tile)
    {
        // Who cannot move any more can only choose where it stays.
        if (!CanEndAt(tile) || (_unit.CantoMovement is not null && !Range.CanMove))
        {
            return [];
        }

        return [.. Around(tile, _state.Units.Where(other => other.Position.DistanceTo(tile) == 1 && Gifts.CanGive(_unit, other)))];
    }

    /// <summary>Returns those with whom the unit can talk from a tile, in the original's order.</summary>
    /// <param name="events">They tell who has something to say.</param>
    public ImmutableArray<BattleUnit> TalkTargetsFrom(Tile tile, EventRunner events)
    {
        if (!CanEndAt(tile))
        {
            return [];
        }

        var unit = _unit with { Position = tile };
        var there = _state.With(unit);
        return
        [
            .. Around(tile, there.Units.Where(other => other.Id != unit.Id
                && EventRunner.CanHear(there, unit, other)
                && events.CanTalk(there, unit, other))),
        ];
    }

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
    /// for weapons that cannot attack in any other way, and so is the gate of the home castle, where the unit cannot stay.
    /// </summary>
    public ImmutableArray<AttackChoice> AttacksOn(int targetId)
    {
        var target = _state.Unit(targetId);
        // From farther away no weapon reaches.
        var farthest = _slots.IsEmpty ? 0 : _slots.Max(slot => Math.Max(WeaponIn(slot).MaxRange, NearRange));
        return
        [
            .. Within(farthest, target.Position).SelectMany(stop => AttacksFrom(stop))
                .Where(attack => attack.TargetId == targetId)
                .GroupBy(attack => attack.Slot)
                .Select(attacks => attacks
                    .OrderBy(attack => !CanWaitAt(attack.Destination))
                    .ThenBy(attack => attack.IsAssault)
                    .ThenByDescending(attack => Range.MovementLeftAt(attack.Destination))
                    .ThenBy(attack => Range.PathTo(attack.Destination).Length)
                    .First())
                .OrderBy(attack => !CanWaitAt(attack.Destination))
                .ThenByDescending(attack => Range.MovementLeftAt(attack.Destination))
                .ThenBy(attack => _slots.IndexOf(attack.Slot)),
        ];
    }

    /// <summary>Returns every way to heal from a tile, staff by staff, with the targets in the original's order.</summary>
    public ImmutableArray<HealChoice> HealsFrom(Tile tile)
    {
        if (_staves.IsEmpty || !CanEndAt(tile))
        {
            return [];
        }

        return
        [
            .. from slot in _staves
               from target in InOrder(_state.Units.Where(other => Reaches(slot, other)), tile, slot)
               select new HealChoice(tile, slot, target.Id, Healing.HpAfter(_unit, slot, target, _holyBlood)),
        ];

        bool Reaches(int slot, BattleUnit other) =>
            other.Position.DistanceTo(tile) is var distance
            && distance >= WeaponIn(slot).MinRange
            && distance <= WeaponIn(slot).MaxRange
            && Healing.NeedsItFrom(_state, _unit, other);
    }

    /// <summary>
    /// Returns, for each staff that can reach a target, the way to heal it that takes the least movement. The gate of the home
    /// castle, where the unit cannot stay, is only for when there is no other.
    /// </summary>
    public ImmutableArray<HealChoice> HealsOn(int targetId)
    {
        var farthest = _staves.IsEmpty ? 0 : _staves.Max(slot => WeaponIn(slot).MaxRange);
        return
        [
            .. Within(farthest, _state.Unit(targetId).Position).SelectMany(stop => HealsFrom(stop))
                .Where(heal => heal.TargetId == targetId)
                .GroupBy(heal => heal.Slot)
                .Select(heals => heals
                    .OrderBy(heal => !CanWaitAt(heal.Destination))
                    .ThenByDescending(heal => Range.MovementLeftAt(heal.Destination))
                    .ThenBy(heal => Range.PathTo(heal.Destination).Length)
                    .First())
                .OrderBy(heal => heal.Slot),
        ];
    }

    private static IEnumerable<Tile> Within(int distance, Tile center) =>
        from y in Enumerable.Range(-distance, 2 * distance + 1)
        from x in Enumerable.Range(-distance, 2 * distance + 1)
        where Math.Abs(x) + Math.Abs(y) <= distance
        select new Tile(center.X + x, center.Y + y);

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
            : Around(from, targets);

    private static IEnumerable<BattleUnit> Around(Tile from, IEnumerable<BattleUnit> units) => units
        .OrderBy(unit => Angle(unit.Position.X - from.X, unit.Position.Y - from.Y))
        .ThenByDescending(unit => Math.Abs(unit.Position.X - from.X) + Math.Abs(unit.Position.Y - from.Y));

    /// <summary>Returns a number that grows clockwise from straight up.</summary>
    private static double Angle(int x, int y) => (Math.Atan2(x, -y) + 2 * Math.PI) % (2 * Math.PI);

    private WeaponData WeaponIn(int slot) => _unit.Inventory[slot].Item.Weapon!;
}
