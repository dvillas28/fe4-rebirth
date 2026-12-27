using System.Collections.Immutable;
using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Rules;

/// <summary>Carries out the orders of a battle. The same orders, from the same state and luck, always end the same.</summary>
/// <param name="items">Every item, because some turn into others.</param>
/// <param name="chapterEvents">Null if nothing happens in the battle apart from its orders.</param>
public sealed class BattleRunner(
    CombatData combat,
    TerrainData terrain,
    HolyBloodData holyBlood,
    IReadOnlyList<ItemData> items,
    IRandomNumbers random,
    EventRunner? chapterEvents = null)
{
    /// <summary>The number that the hero of each generation has in it: Sigurd and Seliph.</summary>
    private const int HeroGenerationId = 1;

    /// <summary>What a unit that has <see cref="Skill.Steal"/> learns by giving its gold.</summary>
    private const int ExperienceForGivingGold = 10;

    private readonly Town _town = new(holyBlood);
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
        state = chapterEvents?.Open(state, events) ?? state;
        return Finish(BeginTurn(state, events), events);
    }

    /// <summary>Returns what an order leads to, or throws <see cref="InvalidOrderException"/> and changes nothing.</summary>
    public OrderResult Execute(BattleState state, Order order)
    {
        Require(state.Turn > 0, $"The battle has not begun. Call {nameof(Begin)} first.");
        Require(state.Outcome == BattleOutcome.Undecided, "The battle has already ended.");
        RequireNothingPending(state, order);
        var events = new List<BattleEvent>();
        var after = order switch
        {
            WaitOrder wait => Wait(state, wait, events),
            AttackOrder attack => Attack(state, attack, events),
            RaidOrder raid => Raid(state, raid, events),
            SeizeOrder seize => Seize(state, seize, events),
            VisitVillageOrder visit => Visit(state, visit, events),
            EnterCastleOrder enter => Enter(state, enter, events),
            GuardCastleOrder guard => Guard(state, guard, events),
            VisitCastleOrder visit => VisitCastle(state, visit, events),
            BuyItemOrder buy => _town.Buy(state, FindActor(state, buy.UnitId), buy, events),
            SellItemOrder sell => _town.Sell(state, FindActor(state, sell.UnitId), sell, events),
            RepairItemOrder repair => Town.Repair(state, FindActor(state, repair.UnitId), repair, events),
            StoreItemOrder store => _town.Store(state, FindActor(state, store.UnitId), store, events),
            TakeStoredItemOrder take => _town.TakeStored(state, FindActor(state, take.UnitId), take, events),
            GiveGoldOrder give => GiveGold(state, give, events),
            HealOrder heal => Heal(state, heal, events),
            TalkOrder talk => Talk(state, talk, events),
            EquipOrder equip => Equip(state, equip),
            EndPhaseOrder => EndPhase(state, events),
            _ => throw new NotSupportedException($"There are no rules for {order.GetType().Name}."),
        };
        return Finish(after, events);
    }

    /// <summary>The original does not give back the control until a unit that is at it ends its action.</summary>
    private static void RequireNothingPending(BattleState state, Order order)
    {
        if (state.Units.FirstOrDefault(unit => unit.MustLeaveGate) is { } stopped)
        {
            Require(
                (order is EnterCastleOrder enter && enter.UnitId == stopped.Id)
                    || (order is GuardCastleOrder guard && guard.UnitId == stopped.Id)
                    || (order is EquipOrder equip && equip.UnitId == stopped.Id),
                $"Unit {stopped.Id} is at the gate of its army's home castle and must go in or guard it first.");
        }
        else if (state.Units.FirstOrDefault(unit => unit.CantoMovement is not null) is { } pending)
        {
            int? mover = order switch
            {
                WaitOrder wait => wait.UnitId,
                TalkOrder talk => talk.UnitId,
                SeizeOrder seize => seize.UnitId,
                VisitVillageOrder visit => visit.UnitId,
                EnterCastleOrder enter => enter.UnitId,
                GuardCastleOrder guard => guard.UnitId,
                VisitCastleOrder visit => visit.UnitId,
                BuyItemOrder buy => buy.UnitId,
                SellItemOrder sell => sell.UnitId,
                RepairItemOrder repair => repair.UnitId,
                StoreItemOrder store => store.UnitId,
                TakeStoredItemOrder take => take.UnitId,
                GiveGoldOrder give => give.UnitId,
                EquipOrder equip => equip.UnitId,
                _ => null,
            };
            Require(
                mover == pending.Id,
                $"Unit {pending.Id} must finish its second move first, even if it stays in place. It cannot attack or use staves.");
        }
    }

    private static OrderResult Finish(BattleState state, List<BattleEvent> events)
    {
        if (state.Outcome != BattleOutcome.Undecided)
        {
            events.Add(new BattleEnded(state.Outcome));
        }

        return new OrderResult(state, [.. events]);
    }

    /// <summary>Lets the events of the chapter know that something happened. Nothing else happens once the battle ends.</summary>
    private BattleState Tell(BattleState state, Occurrence happened, List<BattleEvent> events) =>
        chapterEvents is null || state.Outcome != BattleOutcome.Undecided
            ? state
            : chapterEvents.Tell(state, happened, events);

    private BattleState Wait(BattleState state, WaitOrder order, List<BattleEvent> events)
    {
        var (unit, path, _) = Move(state, order.UnitId, order.Destination);
        // The original offers the player to go in or guard instead, and sends the others in. An army that lost it can go back.
        Require(
            unit.Army != ChapterData.PlayerArmy || !state.IsOwnHomeGate(unit.Position, unit.Army),
            $"Unit {unit.Id} cannot wait at ({unit.Position.X}, {unit.Position.Y}), the gate of its army's home castle. "
            + "It has to go in or guard it.");
        Announce(state, unit, path, events);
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

        Announce(state, unit, path, events);
        // Only the player's units keep the weapon they attack with.
        var ready = unit.Army == ChapterData.PlayerArmy ? unit with { EquippedSlot = order.Slot } : unit;
        there = Tell(
            there.With(ready),
            new CharactersFought(unit.Army, unit.Character.Id, target.Army, target.Character.Id),
            events);
        var (attacker, defender, attackerWorth, defenderWorth) =
            new Fight(there, forecast, holyBlood, _items, random, events).Resolve();
        if (defender.Hp == 0)
        {
            there = Tell(there, new CharacterFell(defender.Character.Id, attacker.Character.Id), events);
            events.Add(new UnitDefeated(defender.Id, attacker.Id, Fight.OutcomeOf(defender)));
            attacker = Fight.CountVictory(attacker, order.Slot);
        }
        else if (attacker.Hp == 0)
        {
            there = Tell(there, new CharacterFell(attacker.Character.Id, defender.Character.Id), events);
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

        var loser = attacker.Hp == 0 ? attacker : defender.Hp == 0 ? defender : null;
        var isPrisoner = loser is { Status: UnitStatus.Captive };
        var after = there.WithUnits(
            there.Units.Select(other => other.Id == attacker.Id ? attacker : other.Id == defender.Id ? defender : other)
                .Where(other => other.Hp > 0 || isPrisoner));
        if (isPrisoner && after.Units.Contains(loser!))
        {
            after = Castles.Capture(after, loser!);
        }

        if (loser is { IsLeader: true, Ai: { } group })
        {
            after = after.WithLeaderlessGroup(loser.Army, group);
        }

        if (loser is { Army: ChapterData.PlayerArmy, Character.GenerationId: HeroGenerationId })
        {
            return after.WithOutcome(BattleOutcome.Lost);
        }

        // The original does not count a prisoner as lost, not even one that will not be found.
        if (loser is not null && Fight.OutcomeOf(loser) != Defeat.Captured)
        {
            after = Tell(after, new CharacterLost(loser.Character.Id, loser.Army), events);
        }

        // An event may also have taken away who is left.
        if (after.Units.FirstOrDefault(other => other.Id == attacker.Id) is not { } current)
        {
            return after;
        }

        attacker = current;

        // The original makes the rest of the armies go in at once, without a second move. The player decides.
        if (order.IsAssault && attacker.Army != ChapterData.PlayerArmy && Castles.ToTake(after, attacker) is { } castle)
        {
            return Take(after, attacker, castle, events);
        }

        return MoveAgain(after, attacker, movementLeft, events);
    }

    /// <summary>Lets a unit with <see cref="Skill.Canto"/> move with what it had left, and ends the action of the rest.</summary>
    private static BattleState MoveAgain(BattleState state, BattleUnit unit, int movementLeft, List<BattleEvent> events)
    {
        if (unit.Status != UnitStatus.Sleep && UnitSkills.Has(unit, Skill.Canto))
        {
            events.Add(new CantoStarted(unit.Id));
            return state.With(unit with { CantoMovement = movementLeft });
        }

        return EndAction(state, unit, events);
    }

    private BattleState Raid(BattleState state, RaidOrder order, List<BattleEvent> events)
    {
        var (unit, path, _) = Move(state, order.UnitId, order.Destination);
        Require(unit.Army != ChapterData.PlayerArmy, $"Unit {unit.Id} is the player's, whose units do not raid villages.");
        var village = Places.OpenVillageAt(state, order.Destination);
        Require(
            village is not null,
            $"There is no open village to raid at ({order.Destination.X}, {order.Destination.Y}).");

        Announce(state, unit, path, events);
        var before = state.GoldLeft[village!.Id];
        var left = Math.Max(0, before - LocationData.GoldPerRaid);
        events.Add(new VillageRaided(unit.Id, village.Id, before - left, left));
        var after = state.WithGoldLeft(village.Id, left);
        return EndAction(
            left == 0 ? Places.Destroy(after, village, events) : Places.Damage(after, village, village.RaidsFor(left), events),
            unit,
            events);
    }

    private BattleState Seize(BattleState state, SeizeOrder order, List<BattleEvent> events)
    {
        var (unit, path, _) = Move(state, order.UnitId, order.Destination);
        Require(
            Castles.CanTake(unit),
            $"Unit {unit.Id} is not a lord, and only lords take castles for the player.");
        var castle = Castles.ToTake(state, unit);
        Require(
            castle is not null,
            $"There is no enemy castle without a guard whose gate is ({order.Destination.X}, {order.Destination.Y}).");
        Announce(state, unit, path, events);
        return Take(state, unit, castle!, events);
    }

    private BattleState Visit(BattleState state, VisitVillageOrder order, List<BattleEvent> events)
    {
        var (unit, path, _) = Move(state, order.UnitId, order.Destination);
        Require(unit.Army == ChapterData.PlayerArmy, $"Unit {unit.Id} is not the player's, and only the player's units visit villages.");
        var village = Places.OpenVillageAt(state, order.Destination);
        Require(
            village is not null,
            $"There is no open village to visit at ({order.Destination.X}, {order.Destination.Y}).");

        Announce(state, unit, path, events);
        var gold = state.GoldLeft[village!.Id];
        events.Add(new VillageClosed(unit.Id, village.Id, gold));
        var after = state.WithClosedVillage(village.Id);
        if (village.Closed is { } closed)
        {
            events.Add(new MapChanged(closed));
            after = after.WithTiles(closed);
        }

        after = EndAction(after, unit with { Gold = Math.Min(unit.Gold + gold, TurnStart.MostGold) }, events);
        return Tell(after, new VillageVisited(unit.Character.Id, village.Id), events);
    }

    private BattleState Enter(BattleState state, EnterCastleOrder order, List<BattleEvent> events)
    {
        var (unit, path, _) = Move(state, order.UnitId, order.Destination);
        var isGuard = state.IsGuarding(unit) && order.Destination == state.Unit(unit.Id).Position;
        var gate = isGuard ? Below(unit.Position) : unit.Position;
        Require(
            state.IsOwnHomeGate(gate, unit.Army),
            $"Unit {unit.Id} cannot go in at ({order.Destination.X}, {order.Destination.Y}): it is not its army's home castle.");
        Require(!isGuard || unit.CantoMovement is null, $"Unit {unit.Id} already attacked, so it has to keep guarding the castle.");

        Announce(state, unit, path, events);
        var after = GoIn(state, unit, events);
        // For the original, who stops guarding does not come back.
        return isGuard ? after : Tell(after, new HomeCastleEntered(unit.Character.Id, state.Armies[unit.Army].HomeCastle!.Value), events);
    }

    private BattleState Guard(BattleState state, GuardCastleOrder order, List<BattleEvent> events)
    {
        var before = FindActor(state, order.UnitId);
        Require(
            !state.IsGuarding(before),
            $"Unit {before.Id} already guards a castle. If it goes out, it cannot guard one in the same turn.");
        // From inside it goes straight to its place, even if someone is at the gate.
        var isInside = before.InsideCastle is not null && Below(order.Destination) == before.Position;
        var (unit, path, _) = isInside ? (before, [], 0) : Move(state, order.UnitId, order.Destination);
        var castle = Castles.OfSideAt(state, unit);
        Require(
            castle is not null,
            $"There is no castle that unit {unit.Id} can guard at ({order.Destination.X}, {order.Destination.Y}).");
        var tile = new Tile(castle!.X, castle.Y);
        Require(state.UnitAt(tile) is null, $"Unit {state.UnitAt(tile)?.Id} already guards the castle.");

        Announce(state, unit, path, events);
        events.Add(isInside ? new WentOutOfCastle(unit.Id, tile) : new UnitPlaced(unit.Id, tile));
        return EndAction(state, unit with { Position = tile, InsideCastle = null }, events);
    }

    private static Tile Below(Tile castle) => castle with { Y = castle.Y + BattleState.GateDistance };

    private BattleState Talk(BattleState state, TalkOrder order, List<BattleEvent> events)
    {
        var (unit, path, _) = Move(state, order.UnitId, order.Destination);
        var target = state.Units.FirstOrDefault(other => other.Id == order.TargetId);
        Require(target is not null, $"There is no unit {order.TargetId} in the battle.");
        var there = state.With(unit);
        Require(
            EventRunner.CanHear(there, unit, target!),
            $"Unit {unit.Id} is not next to unit {target!.Id}, so they cannot talk.");
        // The original does not check it for the other armies.
        Require(
            unit.Army != ChapterData.PlayerArmy || chapterEvents?.CanTalk(there, unit, target) == true,
            $"Units {unit.Id} and {target.Id} have nothing to say to each other.");

        Announce(state, unit, path, events);
        var after = Tell(
            EndAction(there, unit, events), new CharactersTalked(unit.Character.Id, target.Character.Id), events);
        return after.AllUnits.FirstOrDefault(other => other.Id == unit.Id) is { TalkTargetId: not null } current
            ? after.With(current with { TalkTargetId = null })
            : after;
    }

    private BattleState VisitCastle(BattleState state, VisitCastleOrder order, List<BattleEvent> events)
    {
        var (unit, path, movementLeft) = Move(state, order.UnitId, order.Destination);
        Require(unit.Army == ChapterData.PlayerArmy, $"Unit {unit.Id} is not the player's, and only the player's units visit castles.");
        var castle = Castles.OfSideAt(state, unit);
        Require(
            castle is not null && castle.Id != state.Armies[unit.Army].HomeCastle,
            $"There is no castle to visit at ({order.Destination.X}, {order.Destination.Y}). It must be of the unit's side, and not "
            + "its home.");

        Announce(state, unit, path, events);
        events.Add(new CastleVisited(unit.Id, castle!.Id));
        return state.With(unit with { VisitedCastle = castle.Id, CantoMovement = movementLeft });
    }

    private BattleState GiveGold(BattleState state, GiveGoldOrder order, List<BattleEvent> events)
    {
        var target = state.AllUnits.FirstOrDefault(other => other.Id == order.TargetId);
        Require(
            target is not null && target.Id != order.UnitId,
            $"Unit {order.UnitId} cannot give gold to unit {order.TargetId}: there is no other with that number.");
        var before = FindActor(state, order.UnitId);
        var isInside = target!.InsideCastle is not null;
        var (unit, path, _) = isInside ? (before, [], 0) : Move(state, order.UnitId, order.Destination);
        Require(
            isInside
                ? before.InsideCastle == target.InsideCastle && order.Destination == before.Position
                : unit.Position.DistanceTo(target.Position) == 1,
            $"Unit {unit.Id} is not next to unit {target.Id}, so it cannot give it gold.");
        // Who cannot move any more can only choose where it stays.
        Require(
            unit.CantoMovement is not { } left || MovementRange.OfCanto(state, unit.Id, terrain, left).CanMove,
            $"Unit {unit.Id} has nowhere to go in its second move, so it can only end it.");
        Require(
            Gifts.IsFor(unit, target),
            $"Unit {unit.Id} cannot give gold to unit {target.Id}. It must love it, or have the skill to steal.");
        Require(unit.Gold > 0, $"Unit {unit.Id} has no gold.");
        Require(target.Gold < TurnStart.MostGold, $"Unit {target.Id} cannot carry more gold.");

        Announce(state, unit, path, events);
        var amount = Gifts.AmountFor(unit, target);
        events.Add(new GoldGiven(unit.Id, target.Id, amount));
        var giver = unit with { Gold = unit.Gold - amount };
        giver = Experience.Give(giver, Gifts.IsThief(unit) ? ExperienceForGivingGold : 0, holyBlood, random, events);
        var after = state.With(target with { Gold = target.Gold + amount });
        if (!isInside)
        {
            return EndAction(after, giver, events);
        }

        events.Add(new ActionEnded(giver.Id));
        return after.With(Rest(giver));
    }

    private BattleState Heal(BattleState state, HealOrder order, List<BattleEvent> events)
    {
        var target = state.AllUnits.FirstOrDefault(other => other.Id == order.TargetId);
        Require(
            target is not null && target.Id != order.UnitId,
            $"Unit {order.UnitId} cannot heal unit {order.TargetId}: there is no other with that number.");
        var before = FindActor(state, order.UnitId);
        var isInside = target!.InsideCastle is not null;
        var (unit, path, movementLeft) = isInside ? (before, [], 0) : Move(state, order.UnitId, order.Destination);
        Require(
            order.Slot >= 0 && order.Slot < unit.Inventory.Length,
            $"Unit {unit.Id} carries {unit.Inventory.Length} items, so it has none in place {order.Slot}.");
        var staff = unit.Inventory[order.Slot].Item;
        Require(
            Healing.CanUse(unit, staff, holyBlood),
            $"Unit {unit.Id} cannot heal with the item in place {order.Slot}. It must be a Heal staff that is not broken, of a rank "
            + "that the unit can use, and the unit must not be silenced.");
        var distance = unit.Position.DistanceTo(target.Position);
        Require(
            isInside
                ? before.InsideCastle == target.InsideCastle && order.Destination == before.Position
                : distance >= staff.Weapon!.MinRange && distance <= staff.Weapon.MaxRange,
            $"Unit {unit.Id} does not reach unit {target.Id} with the staff.");
        Require(Healing.IsFriend(state, unit, target), $"Unit {target.Id} is not on the side of unit {unit.Id}, so it cannot heal it.");
        Require(target.Hp < UnitStats.MaxHp(target), $"Unit {target.Id} has all its HP.");

        Announce(state, unit, path, events);
        var hp = Healing.HpAfter(unit, order.Slot, target, holyBlood);
        events.Add(new StaffUsed(unit.Id, order.Slot, target.Id));
        events.Add(new UnitHealed(target.Id, target.Hp, hp, HealingSource.Staff, 0));
        if (Wear.IsLastUse(unit, order.Slot))
        {
            events.Add(new WeaponBroke(unit.Id, order.Slot));
        }

        var healer = Wear.Use(unit, order.Slot, _items);
        healer = Experience.Give(healer, Healing.ExperienceFor(staff), holyBlood, random, events);
        var after = state.With(target with { Hp = hp });
        if (!isInside)
        {
            return MoveAgain(after, healer, movementLeft, events);
        }

        events.Add(new ActionEnded(healer.Id));
        return after.With(Rest(healer));
    }

    /// <summary>There is nothing to show, and the unit has not acted yet. It stays as it is if it already had that weapon.</summary>
    private BattleState Equip(BattleState state, EquipOrder order)
    {
        var unit = FindActor(state, order.UnitId);
        Require(
            unit.Army == ChapterData.PlayerArmy,
            $"Unit {unit.Id} is not the player's, and only the player's units choose a weapon without attacking.");
        // The original asks once it goes out, or takes the place of the guard.
        Require(
            unit.InsideCastle is not { } home
                || Castles.GoOut(state, unit) is not null
                || state.GuardOf(state.Locations.Single(place => place.Id == home)) is null,
            $"Unit {unit.Id} is inside a castle and can neither go out nor guard it, because both places are taken.");
        Require(
            Equipment.ChoicesOf(unit, holyBlood).Contains(order.Slot),
            $"Unit {unit.Id} cannot equip what it has in place {order.Slot}. It must be a weapon that it can use now, and it needs "
            + "another one to choose from.");
        return order.Slot == unit.EquippedSlot ? state : state.With(unit with { EquippedSlot = order.Slot });
    }

    private BattleState Take(BattleState state, BattleUnit unit, LocationData castle, List<BattleEvent> events)
    {
        var after = EndAction(Places.Take(state.With(unit), castle, unit.Army, unit.Id, events), unit, events);
        if (unit.Army == ChapterData.PlayerArmy)
        {
            // The events know of each one before the next is free, and could take the others away.
            while (Castles.CaptiveOf(after, castle.Id) is { } prisoner)
            {
                after = Tell(Castles.Free(after, prisoner, events), new CaptiveReturned(prisoner.Character.Id), events);
            }
        }

        return Tell(after, new CastleSeized(unit.Army, castle.Id), events);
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
        return (state.WithTakenDrop(drop), Equipment.Receive(winner, item, drop, holyBlood));
    }

    /// <summary>Returns the unit that an order is for, which must be able to act.</summary>
    private static BattleUnit FindActor(BattleState state, int unitId)
    {
        var unit = state.AllUnits.FirstOrDefault(unit => unit.Id == unitId);
        Require(unit is not null, $"There is no unit {unitId} in the battle.");
        Require(
            unit!.Army == state.ActiveArmy,
            $"Unit {unit.Id} belongs to army {unit.Army}, but it is the phase of army {state.ActiveArmy}.");
        Require(!unit.HasActed, $"Unit {unit.Id} has already acted in this phase.");
        Require(!Castles.IsLockedUp(state, unit), $"Unit {unit.Id} is locked up in castle {unit.InsideCastle}.");
        // One that fell asleep in a fight at the gate of its castle still has to leave it.
        Require(unit.Status != UnitStatus.Sleep || unit.MustLeaveGate, $"Unit {unit.Id} is asleep.");
        return unit;
    }

    /// <summary>Returns a unit where an order takes it, by which path, and what it could still move from there.</summary>
    private (BattleUnit Unit, ImmutableArray<Tile> Path, int MovementLeft) Move(BattleState state, int unitId, Tile destination)
    {
        var unit = FindActor(state, unitId);
        var isGuardLeaving = unit.CantoMovement is null && destination != unit.Position && state.IsGuarding(unit);
        if (isGuardLeaving || unit.InsideCastle is not null)
        {
            var outside = Castles.GoOut(state, unit);
            Require(outside is not null, $"Unit {unit.Id} cannot go out: there is someone at the gate of its castle.");
            (state, unit) = (outside!, outside!.Unit(unit.Id));
        }

        var range = unit.CantoMovement is { } left
            ? MovementRange.OfCanto(state, unit.Id, terrain, left)
            : MovementRange.Of(state, unit.Id, terrain, holyBlood);
        Require(range.CanStopAt(destination), $"Unit {unit.Id} cannot stop at ({destination.X}, {destination.Y}).");
        var path = range.PathTo(destination);
        return (
            unit with { Position = destination, VisitedCastle = null },
            isGuardLeaving ? [unit.Position, .. path] : path,
            range.MovementLeftAt(destination) ?? 0);
    }

    /// <param name="state">Before the order.</param>
    /// <param name="unit">After it moves.</param>
    private static void Announce(BattleState state, BattleUnit unit, ImmutableArray<Tile> path, List<BattleEvent> events)
    {
        if (state.Unit(unit.Id) is { InsideCastle: not null } before && unit.InsideCastle is null)
        {
            events.Add(new WentOutOfCastle(unit.Id, before.Position));
        }

        if (!path.IsEmpty)
        {
            events.Add(new UnitMoved(unit.Id, path));
        }
    }

    /// <summary>Nobody stays at the gate of its army's home castle. The player chooses what to do, and the others go in.</summary>
    private static BattleState EndAction(BattleState state, BattleUnit unit, List<BattleEvent> events)
    {
        if (state.IsOwnHomeGate(unit.Position, unit.Army))
        {
            if (unit.Army != ChapterData.PlayerArmy)
            {
                return GoIn(state, unit, events);
            }

            events.Add(new StoppedAtHomeGate(unit.Id));
            return state.With(unit with { MustLeaveGate = true, CantoMovement = 0 });
        }

        events.Add(new ActionEnded(unit.Id));
        return state.With(Rest(unit));
    }

    /// <summary>Ends the action of a unit inside its army's home castle.</summary>
    private static BattleState GoIn(BattleState state, BattleUnit unit, List<BattleEvent> events)
    {
        var after = Castles.GoIn(state, Rest(unit), state.Armies[unit.Army].HomeCastle!.Value, events);
        events.Add(new ActionEnded(unit.Id));
        return after;
    }

    private static BattleUnit Rest(BattleUnit unit) =>
        unit with { HasActed = true, CantoMovement = null, MustLeaveGate = false };

    private BattleState EndPhase(BattleState state, List<BattleEvent> events)
    {
        var rested = state.WithAllUnits(
            [.. state.AllUnits.Select(unit => unit.Army == state.ActiveArmy ? unit with { HasActed = false } : unit)]);
        var next = state.ActiveArmy + 1;
        return next < state.Armies.Length
            ? BeginPhase(rested.WithPhase(state.Turn, next), events)
            : BeginTurn(rested, events);
    }

    private BattleState BeginTurn(BattleState state, List<BattleEvent> events)
    {
        var turn = Math.Min(state.Turn + 1, BattleState.LastTurn);
        events.Add(new TurnStarted(turn));
        return BeginPhase(TurnStart.BeginTurn(state.WithPhase(turn, ChapterData.PlayerArmy), events), events);
    }

    private BattleState BeginPhase(BattleState state, List<BattleEvent> events)
    {
        var army = state.ActiveArmy;
        var isAnnounced = army == ChapterData.PlayerArmy
            || (state.Armies[army].JapaneseName is not null && state.Units.Any(unit => unit.Army == army));
        events.Add(new PhaseStarted(army, isAnnounced));
        var after = Tell(state, new PhaseBegan(state.Turn, army), events);
        return TurnStart.BeginPhase(after, random, events);
    }

    internal static void Require(bool condition, string problem)
    {
        if (!condition)
        {
            throw new InvalidOrderException(problem);
        }
    }
}
