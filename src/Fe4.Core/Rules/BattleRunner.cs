using System.Collections.Immutable;
using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Rules;

/// <summary>Carries out the orders of a battle. The same orders, from the same state and luck, always end the same.</summary>
/// <param name="items">Every item, because some turn into others.</param>
public sealed class BattleRunner(
    CombatData combat, TerrainData terrain, HolyBloodData holyBlood, IReadOnlyList<ItemData> items, IRandomNumbers random)
{
    private const int LastTurn = 999;

    private readonly BattleForecaster _forecaster = new(combat, terrain, holyBlood, items);
    private readonly ImmutableDictionary<int, ItemData> _items = items.ToImmutableDictionary(item => item.Id);

    /// <summary>Starts the first turn, with the player's phase.</summary>
    public OrderResult Begin(BattleState state)
    {
        if (state.Turn != 0)
        {
            throw new InvalidOperationException($"The battle has already begun: it is turn {state.Turn}.");
        }

        var events = new List<BattleEvent>();
        return new OrderResult(BeginTurn(state, events), [.. events]);
    }

    /// <summary>Returns what an order leads to, or throws <see cref="InvalidOrderException"/> and changes nothing.</summary>
    public OrderResult Execute(BattleState state, Order order)
    {
        Require(state.Turn > 0, $"The battle has not begun. Call {nameof(Begin)} first.");
        // The original does not give back the control until the second move ends.
        var pending = state.Units.FirstOrDefault(unit => unit.CantoMovement is not null);
        Require(
            pending is null || (order is WaitOrder move && move.UnitId == pending.Id),
            $"Unit {pending?.Id} attacked and must finish its second move first, even if it stays in place.");
        var events = new List<BattleEvent>();
        var after = order switch
        {
            WaitOrder wait => Wait(state, wait, events),
            AttackOrder attack => Attack(state, attack, events),
            RaidOrder raid => Raid(state, raid, events),
            SeizeOrder seize => Seize(state, seize, events),
            EndPhaseOrder => EndPhase(state, events),
            _ => throw new NotSupportedException($"There are no rules for {order.GetType().Name}."),
        };
        return new OrderResult(after, [.. events]);
    }

    private BattleState Wait(BattleState state, WaitOrder order, List<BattleEvent> events)
    {
        var (unit, path, _) = Move(state, order.UnitId, order.Destination);
        Announce(unit, path, events);
        return EndAction(state, unit, events);
    }

    private BattleState Attack(BattleState state, AttackOrder order, List<BattleEvent> events)
    {
        var (unit, path, movementLeft) = Move(state, order.UnitId, order.Destination);
        Require(
            order.Slot >= 0 && order.Slot < unit.Inventory.Length,
            $"Unit {unit.Id} carries {unit.Inventory.Length} items, so it has none in place {order.Slot}.");
        Require(
            Equipment.CanEquip(unit, unit.Inventory[order.Slot].Item, holyBlood),
            $"Unit {unit.Id} cannot fight with the item in place {order.Slot}.");
        var target = state.Units.FirstOrDefault(other => other.Id == order.TargetId);
        Require(target is not null, $"There is no unit {order.TargetId} in the battle.");
        Require(
            state.RelationBetween(unit, target!) == Allegiance.Enemy,
            $"Unit {target!.Id} is not an enemy of unit {unit.Id}.");

        var there = state.With(unit);
        if (order.IsAssault)
        {
            Require(
                there.IsAcrossGate(unit, target) || there.IsAcrossGate(target, unit),
                $"Unit {unit.Id} cannot assault unit {target.Id}: one must guard a castle and the other be at its gate.");
            Require(
                unit.Inventory[order.Slot].Item.Weapon!.MinRange == 1,
                $"Unit {unit.Id} needs a weapon that reaches one tile to assault.");
        }

        var forecast = _forecaster.Of(there, unit.Id, order.Slot, target.Id, order.IsAssault);
        Require(
            forecast.Attacker.StrikesPerTurn > 0,
            $"Unit {unit.Id} cannot strike unit {target.Id} with the item in place {order.Slot}: "
            + "it does not reach, or it is magic and the unit is silenced.");

        Announce(unit, path, events);
        // Only the player's units keep the weapon they attack with.
        var ready = unit.Army == ChapterData.PlayerArmy ? unit with { EquippedSlot = order.Slot } : unit;
        var (attacker, defender, attackerWorth, defenderWorth) =
            new Fight(there.With(ready), forecast, holyBlood, _items, random, events).Resolve();
        if (defender.Hp == 0)
        {
            events.Add(new UnitDefeated(defender.Id, attacker.Id, Fight.OutcomeOf(defender)));
            attacker = Fight.CountVictory(attacker, order.Slot);
        }
        else if (attacker.Hp == 0)
        {
            events.Add(new UnitDefeated(attacker.Id, defender.Id, Fight.OutcomeOf(attacker)));
            defender = Fight.CountVictory(defender, forecast.Defender.WeaponSlot!.Value);
        }

        attacker = Experience.Give(attacker, attackerWorth, holyBlood, random, events);
        defender = Experience.Give(defender, defenderWorth, holyBlood, random, events);
        // It comes after the experience, so what it gives does not help to learn.
        if (defender.Hp == 0)
        {
            (there, attacker) = TakeDrop(there, attacker, defender, events);
        }
        else if (attacker.Hp == 0)
        {
            (there, defender) = TakeDrop(there, defender, attacker, events);
        }

        var after = there.WithUnits(
            there.Units.Select(other => other.Id == attacker.Id ? attacker : other.Id == defender.Id ? defender : other)
                .Where(other => other.Hp > 0));
        var loser = attacker.Hp == 0 ? attacker : defender.Hp == 0 ? defender : null;
        if (loser is { IsLeader: true, Ai: { } group })
        {
            after = after.WithLeaderlessGroup(loser.Army, group);
        }

        if (attacker.Hp == 0)
        {
            return after;
        }

        // The original makes the rest of the armies go in at once, without a second move. The player decides.
        if (order.IsAssault && attacker.Army != ChapterData.PlayerArmy && CastleToTake(after, attacker) is { } castle)
        {
            return Take(after, attacker, castle, events);
        }

        if (attacker.Status != UnitStatus.Sleep && UnitSkills.Has(attacker, Skill.Canto))
        {
            events.Add(new CantoStarted(attacker.Id));
            return after.With(attacker with { CantoMovement = movementLeft });
        }

        return EndAction(after, attacker, events);
    }

    private BattleState Raid(BattleState state, RaidOrder order, List<BattleEvent> events)
    {
        var (unit, path, _) = Move(state, order.UnitId, order.Destination);
        Require(unit.Army != ChapterData.PlayerArmy, $"Unit {unit.Id} is the player's, whose units do not raid villages.");
        var village = state.Locations.FirstOrDefault(
            place => place.Kind == LocationKind.Village && BattleState.EntranceOf(place) == order.Destination);
        Require(
            village is not null && !state.DestroyedLocations.Contains(village.Id),
            $"There is no village to raid at ({order.Destination.X}, {order.Destination.Y}).");

        Announce(unit, path, events);
        var before = state.GoldLeft[village!.Id];
        var left = Math.Max(0, before - LocationData.GoldPerRaid);
        events.Add(new VillageRaided(unit.Id, village.Id, before - left, left));
        var after = state.WithGoldLeft(village.Id, left);
        return EndAction(
            left == 0 ? Destroy(after, village, events) : Damage(after, village, village.RaidsFor(left), events),
            unit,
            events);
    }

    private BattleState Seize(BattleState state, SeizeOrder order, List<BattleEvent> events)
    {
        var (unit, path, _) = Move(state, order.UnitId, order.Destination);
        if (unit.Army == ChapterData.PlayerArmy)
        {
            throw new NotSupportedException("The player cannot take castles yet. It is part of DAN-69.");
        }

        var castle = CastleToTake(state, unit);
        Require(
            castle is not null,
            $"There is no enemy castle without a guard whose gate is ({order.Destination.X}, {order.Destination.Y}).");
        Announce(unit, path, events);
        return Take(state, unit, castle!, events);
    }

    /// <summary>Returns the castle that a unit can take from where it is, or null if there is none.</summary>
    private static LocationData? CastleToTake(BattleState state, BattleUnit unit) => state.Locations.FirstOrDefault(
        place => place.Kind == LocationKind.Castle
            && BattleState.EntranceOf(place) == unit.Position
            && !state.DestroyedLocations.Contains(place.Id)
            && state.CastleOwners.TryGetValue(place.Id, out var owner)
            && state.Armies[unit.Army].Relations[owner] == Allegiance.Enemy
            && state.GuardOf(place) is null);

    private static BattleState Take(BattleState state, BattleUnit unit, LocationData castle, List<BattleEvent> events)
    {
        var wasPlayers = state.CastleOwners[castle.Id] == ChapterData.PlayerArmy;
        events.Add(new CastleTaken(unit.Id, castle.Id, unit.Army));
        var after = state.WithCastleOwner(castle.Id, unit.Army);
        // The player's home is not destroyed, because losing it ends the game.
        return EndAction(
            wasPlayers && castle.Id != state.Armies[ChapterData.PlayerArmy].HomeCastle ? Destroy(after, castle, events) : after,
            unit,
            events);
    }

    private static BattleState Destroy(BattleState state, LocationData place, List<BattleEvent> events)
    {
        var after = Damage(state.WithDestroyed(place.Id), place, raidsLeft: 0, events);
        events.Add(new LocationDestroyed(place.Id));
        return after;
    }

    /// <summary>Changes the map as a place gets damaged.</summary>
    /// <param name="raidsLeft">How many more it would take to destroy it.</param>
    private static BattleState Damage(BattleState state, LocationData place, int raidsLeft, List<BattleEvent> events)
    {
        if (place.Damage is not { } damage)
        {
            return state;
        }

        var change = damage[^(raidsLeft + 1)];
        events.Add(new MapChanged(change));
        return state.WithTiles(change);
    }

    /// <summary>Gives the player's unit the item of who it defeated, unless the player already got it from another.</summary>
    private (BattleState State, BattleUnit Winner) TakeDrop(
        BattleState state, BattleUnit winner, BattleUnit loser, List<BattleEvent> events)
    {
        if (winner.Army != ChapterData.PlayerArmy
            || loser.Army == ChapterData.PlayerArmy
            || loser.Character is not { DropId: { } drop, DropItemId: { } itemId }
            || state.TakenDrops.Contains(drop))
        {
            return (state, winner);
        }

        var item = _items.TryGetValue(itemId, out var found)
            ? found
            : throw new InvalidOperationException(
                $"There is no item {itemId}, which character {loser.Character.Id} drops. Run the extractor again, as the README says.");
        events.Add(new ItemObtained(winner.Id, item));
        winner = winner with { Inventory = winner.Inventory.Add(new InventoryItem(item, item.Durability)) };
        if (winner.EquippedSlot is null)
        {
            winner = winner with { EquippedSlot = Equipment.FirstUsableWeapon(winner, holyBlood) };
        }

        return (state.WithTakenDrop(drop), winner);
    }

    /// <summary>Returns a unit where an order takes it, by which path, and what it could still move from there.</summary>
    private (BattleUnit Unit, ImmutableArray<Tile> Path, int MovementLeft) Move(BattleState state, int unitId, Tile destination)
    {
        var (x, y) = (destination.X, destination.Y);
        var unit = state.Units.FirstOrDefault(unit => unit.Id == unitId);
        Require(unit is not null, $"There is no unit {unitId} in the battle.");
        Require(
            unit!.Army == state.ActiveArmy,
            $"Unit {unit.Id} belongs to army {unit.Army}, but it is the phase of army {state.ActiveArmy}.");
        Require(!unit.HasActed, $"Unit {unit.Id} has already acted in this phase.");
        Require(unit.Status != UnitStatus.Sleep, $"Unit {unit.Id} is asleep.");

        var range = unit.CantoMovement is { } left
            ? MovementRange.OfCanto(state, unit.Id, terrain, left)
            : MovementRange.Of(state, unit.Id, terrain, holyBlood);
        Require(range.CanStopAt(destination), $"Unit {unit.Id} cannot stop at ({x}, {y}).");
        // The original offers the player to go in or guard instead, and sends the others in. An army that lost it can go back.
        Require(
            destination != state.HomeGateOf(unit.Army)
                || state.CastleOwners[state.Armies[unit.Army].HomeCastle!.Value] != unit.Army,
            $"Unit {unit.Id} cannot end at ({x}, {y}), the gate of its army's home castle.");
        return (unit with { Position = destination }, range.PathTo(destination), range.MovementLeftAt(destination) ?? 0);
    }

    private static void Announce(BattleUnit unit, ImmutableArray<Tile> path, List<BattleEvent> events)
    {
        if (!path.IsEmpty)
        {
            events.Add(new UnitMoved(unit.Id, path));
        }
    }

    private static BattleState EndAction(BattleState state, BattleUnit unit, List<BattleEvent> events)
    {
        events.Add(new ActionEnded(unit.Id));
        return state.With(unit with { HasActed = true, CantoMovement = null });
    }

    private BattleState EndPhase(BattleState state, List<BattleEvent> events)
    {
        var rested = state.WithUnits(
            [.. state.Units.Select(unit => unit.Army == state.ActiveArmy ? unit with { HasActed = false } : unit)]);
        var next = state.ActiveArmy + 1;
        return next < state.Armies.Length
            ? BeginPhase(rested.WithPhase(state.Turn, next), events)
            : BeginTurn(rested, events);
    }

    private BattleState BeginTurn(BattleState state, List<BattleEvent> events)
    {
        var turn = Math.Min(state.Turn + 1, LastTurn);
        events.Add(new TurnStarted(turn));
        return BeginPhase(TurnStart.BeginTurn(state.WithPhase(turn, ChapterData.PlayerArmy), events), events);
    }

    private BattleState BeginPhase(BattleState state, List<BattleEvent> events)
    {
        var army = state.ActiveArmy;
        var isAnnounced = army == ChapterData.PlayerArmy
            || (state.Armies[army].JapaneseName is not null && state.Units.Any(unit => unit.Army == army));
        events.Add(new PhaseStarted(army, isAnnounced));
        return TurnStart.BeginPhase(state, random, events);
    }

    private static void Require(bool condition, string problem)
    {
        if (!condition)
        {
            throw new InvalidOrderException(problem);
        }
    }
}
