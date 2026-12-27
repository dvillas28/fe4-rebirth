using System.Collections.Immutable;
using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Rules.Ai;

/// <summary>
/// Decides the orders of the armies that the game controls, as the original does. In each phase, call
/// <see cref="NextUnit"/> and then <see cref="Decide"/> until there is nobody left, and carry out each order before
/// asking for the next. One object goes with a whole battle, because it remembers things from one phase to another.
/// </summary>
/// <param name="random">The same one that the fights use.</param>
/// <param name="memory">What another one remembered, to go on with its battle. Null if the battle begins.</param>
public sealed class ArmyAi(
    PlanData plans,
    CombatData combat,
    TerrainData terrain,
    HolyBloodData holyBlood,
    IRandomNumbers random,
    AiMemory? memory = null)
{
    private const int LongRange = 10;

    /// <summary>The staffs from this one on do harm. The original counts them as weapons to know how far a unit reaches.</summary>
    private const int FirstHarmfulStaff = 12;

    /// <summary>Those from here to the harmful ones have effects that the AI never uses.</summary>
    private const int FirstUtilityStaff = 6;

    private const int CastleTerrain = 9;
    private const int RampartTerrain = 13;
    private const int GateTerrain = 12;

    /// <summary>What it costs to go through a castle when choosing where to go, not when moving.</summary>
    private const int WallCost = 16;

    /// <summary>What a tile with someone in the way costs, on top of its terrain.</summary>
    private const int BlockedCost = 24;

    private const int HighestThreat = 7;

    /// <summary>The foes that count as a threat are in a square of this many tiles around the group.</summary>
    private const int ThreatDistance = 16;

    /// <summary>With this HP or more, a unit's health does not matter.</summary>
    private const int HealthyHp = 21;
    private const int DefeatBonus = 20;
    private const int BaseLeadership = 50;
    private const int LeadershipPerStar = 10;

    /// <summary>From this turn on, the guard of a castle is attacked even if that does nothing.</summary>
    private const int DesperateTurn = 64;

    private readonly DamageGuess _guess = new(combat, terrain, holyBlood);

    // The original does not forget these between groups, and sometimes uses them without setting them again.
    private readonly Dictionary<int, int> _lastDestinationRows =
        (memory?.DestinationRows ?? []).Index().ToDictionary(row => row.Index, row => row.Item);
    private int _attackTerrain = memory?.AttackTerrain ?? 0;

    private (int Turn, int Army)? _phase;

    /// <summary>The battle when the phase ended. Null while it goes on.</summary>
    private BattleState? _phaseEnd;
    private ImmutableArray<Target> _targets = [];
    private int _groupNumber;
    private Group? _group;
    private bool _hasDecided;

    /// <summary>What it has to remember from one phase to another. A saved game keeps it.</summary>
    public AiMemory Memory => new(
        [.. Enumerable.Range(0, _lastDestinationRows.Count).Select(place => _lastDestinationRows[place])], _attackTerrain);

    /// <summary>Returns the unit whose turn it is, or null if the phase is over. Asking again gives the same one.</summary>
    /// <param name="state">With what the last order changed.</param>
    public int? NextUnit(BattleState state)
    {
        if (state.Turn == 0 || state.ActiveArmy == ChapterData.PlayerArmy)
        {
            throw new InvalidOperationException("The AI only decides in the phases of the other armies.");
        }

        // The last turn repeats its number, so a battle that went on after the phase ended is in another one.
        if (_phase != (state.Turn, state.ActiveArmy) || (_phaseEnd is not null && _phaseEnd != state))
        {
            BeginPhase(state);
        }

        while (true)
        {
            if (_group is { } group)
            {
                var id = group.Members[group.Current].Id;
                // After an attack with Canto, it is still its turn.
                if (CanAct(state, id) && (!_hasDecided || state.Unit(id).CantoMovement is not null))
                {
                    _hasDecided = false;
                    return id;
                }

                _hasDecided = false;
                _group = Advance(group) ? group : null;
                continue;
            }

            if (_groupNumber == PlanData.GroupCount)
            {
                _phaseEnd = state;
                return null;
            }

            _groupNumber++;
            _group = BeginGroup(state);
        }
    }

    /// <summary>Returns the order for the unit that <see cref="NextUnit"/> gave, or null if it does nothing.</summary>
    public Order? Decide(BattleState state)
    {
        if (_group is null || _hasDecided || _phase != (state.Turn, state.ActiveArmy))
        {
            throw new InvalidOperationException($"Call {nameof(NextUnit)} first.");
        }

        _hasDecided = true;
        var member = _group.Members[_group.Current];
        return CanAct(state, member.Id) ? new Turn(this, state, _group, member).Decide() : null;
    }

    private static bool CanAct(BattleState state, int id) => state.Units.FirstOrDefault(unit => unit.Id == id) is { } unit
        && !unit.HasActed
        && unit.Status is not (UnitStatus.Cured or UnitStatus.Freelancer or UnitStatus.Captive or UnitStatus.Sleep);

    /// <summary>Goes on to the next unit of a group. Returns whether there is one.</summary>
    private static bool Advance(Group group)
    {
        if (group.StartsOutOfOrder)
        {
            (group.StartsOutOfOrder, group.Current) = (false, 0);
            return true;
        }

        group.Current++;
        return group.Current < group.Members.Length;
    }

    private void BeginPhase(BattleState state)
    {
        if (state.UnitsInside.FirstOrDefault(
            unit => unit.Army == state.ActiveArmy && unit.Status != UnitStatus.Captive) is { } inside)
        {
            throw new NotSupportedException($"The AI does not know how to take unit {inside.Id} out of its castle yet.");
        }

        (_phase, _phaseEnd) = ((state.Turn, state.ActiveArmy), null);
        (_group, _groupNumber, _hasDecided) = (null, 0, false);
        _targets =
        [
            .. state.Units.Where(unit => IsFoe(state, unit))
                .OrderBy(unit => unit.Id)
                .Select(unit => AiFighter.Of(unit, unit.EquippedSlot, holyBlood))
                // A foe without strength still counts as if it had some.
                .Select(fighter => new Target(
                    fighter with { Might = Math.Max(1, fighter.Might) }, state.Map.TerrainAt(fighter.Unit.Position))),
        ];
    }

    private static bool IsFoe(BattleState state, BattleUnit unit) =>
        state.Armies[state.ActiveArmy].Relations[unit.Army] == Allegiance.Enemy;

    /// <summary>Returns the group whose number comes now, or null if it has nothing to do.</summary>
    private Group? BeginGroup(BattleState state)
    {
        var units = state.Units.Where(unit => unit.Army == state.ActiveArmy && unit.Ai == _groupNumber).Reverse().ToArray();
        if (units.Length == 0 || plans.Armies[state.ActiveArmy] is not { Count: > 0 } armyPlans)
        {
            return null;
        }

        var plan = armyPlans.TryGetValue(_groupNumber, out var steps)
            ? steps
            : throw new InvalidOperationException(
                $"Unit {units[0].Id} is in group {_groupNumber} of army {state.ActiveArmy}, which has no plan.");
        // If there were several, the original keeps the last.
        var leader = units.LastOrDefault(unit => unit.IsLeader);
        var center = leader ?? units[0];
        var isGuarding = state.IsGuarding(center);
        var group = new Group(_groupNumber, [.. units.Select(NewMember)])
        {
            LeaderId = leader?.Id,
            Leadership = BaseLeadership + LeadershipPerStar * (leader?.Character.LeadershipStars ?? 0),
            LostLeader = state.LeaderlessGroups.Contains((state.ActiveArmy, _groupNumber)),
            Center = isGuarding ? center.Position with { Y = center.Position.Y + BattleState.GateDistance } : center.Position,
            IsCenterGuarding = isGuarding,
        };
        group.Goal = group.Center;
        group.IsFoeNear = _targets.Any(target => state.Units.Any(unit => unit.Id == target.Id)
            && units.Zip(group.Members).Any(pair => pair.First.Position.DistanceTo(target.Position) <= pair.Second.Reach));

        if (group.LostLeader && units.Max(LongestRangeOf) < LongRange)
        {
            AttackAll(state, group);
        }
        else
        {
            Follow(plan, state, group);
        }

        if (group.Objective == Objective.None)
        {
            return null;
        }

        if (group.Mode is not (AttackMode.Advance or AttackMode.Normal or AttackMode.Hold or AttackMode.Stand or AttackMode.AvoidCastles))
        {
            throw new NotSupportedException(
                $"The AI does not know the mode {group.Mode} yet, which the plan of group {_groupNumber} of army {state.ActiveArmy} has.");
        }

        if (group.IsFoeNear && group.Mode == AttackMode.Advance)
        {
            group.Mode = AttackMode.Normal;
        }

        SetDestinations(state, group);
        return group;
    }

    private Member NewMember(BattleUnit unit) => new(
        unit.Id,
        AiFighter.Of(unit, unit.EquippedSlot, holyBlood),
        TilesReachedWith(UnitStats.Movement(unit).Total + 1) + LongestRangeOf(unit));

    /// <summary>Follows a plan until a step gives the group something to do. Returns whether one did.</summary>
    private bool Follow(PlanStep[] plan, BattleState state, Group group)
    {
        foreach (var step in plan)
        {
            switch (step)
            {
                case SetMode set:
                    group.Mode = set.Mode;
                    break;
                case IfTurnReached turn when state.Turn >= turn.Turn:
                    return Follow(turn.Then, state, group);
                case IfEventHappened happened when state.PastEvents.Contains(happened.Event):
                    return Follow(happened.Then, state, group);
                case IfTurnReached or IfEventHappened:
                    break;
                case AttackCastle attack when IsHeldByFoe(state, attack.Castle):
                    group.Goals.Add(BattleState.EntranceOf(PlaceOf(state, attack.Castle)));
                    (group.Objective, group.Mode) = (Objective.TakeCastle, attack.Mode);
                    return true;
                case AttackCastle:
                    break;
                case DefendCastle defend when !IsOwn(state, defend.Castle):
                    break;
                case DefendCastle { Mode: AttackMode.Stand }:
                    if (group.IsFoeNear)
                    {
                        (group.Objective, group.Mode) = (Objective.Stand, AttackMode.Stand);
                        return true;
                    }

                    break;
                case RaidVillages:
                    if (state.Locations.Any(state.IsOpenVillage))
                    {
                        group.Objective = Objective.RaidVillages;
                        return true;
                    }

                    break;
                case AttackFoes:
                    AttackAll(state, group);
                    return true;
                case AttackOrHold:
                    if (FindFight(state, group))
                    {
                        AttackAll(state, group);
                    }
                    else
                    {
                        (group.Objective, group.Mode) = (Objective.Hold, AttackMode.Hold);
                    }

                    return true;
                case TalkTo talk:
                    if (state.Units.FirstOrDefault(unit => unit.Character.Id == talk.CharacterId) is { } other)
                    {
                        group.Goals.Add(other.Position);
                        (group.Objective, group.TalkTargetId) = (Objective.Talk, other.Id);
                        return true;
                    }

                    break;
                default:
                    throw new NotSupportedException(
                        $"The AI does not know how to follow {step} yet, which is in the plan of group {group.Number} of army {state.ActiveArmy}.");
            }
        }

        return false;
    }

    private static void AttackAll(BattleState state, Group group)
    {
        group.Goals.UnionWith(state.Units.Where(unit => IsFoe(state, unit)).Select(unit => unit.Position));
        group.Objective = Objective.AttackFoes;
    }

    /// <summary>Looks for the first of a group that can fight someone, and gives it the first turn.</summary>
    private bool FindFight(BattleState state, Group group)
    {
        if (!group.IsFoeNear)
        {
            return false;
        }

        for (var i = 0; i < group.Members.Length; i++)
        {
            if (CanFightSomeone(state, group.Members[i]))
            {
                (group.Current, group.StartsOutOfOrder) = (i, true);
                return true;
            }
        }

        group.IsFoeNear = false;
        return false;
    }

    private bool CanFightSomeone(BattleState state, Member member)
    {
        var unit = state.Unit(member.Id);
        var item = LongestReachSlot(unit) is { } slot ? unit.Inventory[slot].Item : null;
        // Its strength is still that of the weapon it has equipped.
        member.Fighter = member.Fighter with { Weapon = item };
        if (item?.Weapon is not { } weapon)
        {
            return false;
        }

        RequireShortRange(unit, weapon);
        // The original takes a weapon without a range, which is a drained tome, for one that reaches one and two tiles.
        var reach = weapon.MaxRange == 0 ? weapon with { MinRange = 1, MaxRange = 2 } : weapon;
        var movement = UnitStats.Movement(unit).Total * MovementRange.PointInTenths;
        var reached = AttackedFrom(MovementRange.Walk(state, unit, terrain, movement, other => IsInTheWay(state, unit, other)).Keys, reach);
        // The original also counts those who fell in this phase.
        return _targets.Any(target => reached.Contains(target.Position)
            && (!_guess.DoesAnything(member.Fighter, target.Fighter, movement + 1)
                || unit.Hp + member.Fighter.DefenseAgainst(target.Fighter.Type) >= target.Fighter.Might));
    }

    /// <summary>Decides where each unit of a group goes if it finds nothing better to do.</summary>
    private void SetDestinations(BattleState state, Group group)
    {
        var destination = ChooseDestination(state, group);
        for (var i = 0; i < group.Members.Length; i++)
        {
            var unit = state.Unit(group.Members[i].Id);
            group.Members[i].Destination = destination is not { } tile ? unit.Position
                // The original forgets to set the row of those who guard a castle.
                : state.IsGuarding(unit) ? unit.Position with { Y = _lastDestinationRows.GetValueOrDefault(i) }
                // Slot 31 reads past the default pattern into the next one ($87:DD34).
                // The prologue uses the default orientation. Coordinates wrap as bytes.
                : unit.Formation == 31 ? tile with { Y = (tile.Y - 3) & 0xFF }
                : tile;
            _lastDestinationRows[i] = group.Members[i].Destination.Y;
        }
    }

    private Tile? ChooseDestination(BattleState state, Group group)
    {
        if (group.Goals.Count == 0)
        {
            return null;
        }

        var planner = state.Unit(group.LeaderId ?? group.Members[0].Id);
        var map = new DistanceMap(state.Map, group.Center, CostForPlanner, group.Goals.Contains);
        if (map.Found is not { } goal)
        {
            return null;
        }

        group.Goal = goal;
        if (!group.LostLeader)
        {
            if (group.IsCenterGuarding)
            {
                return goal;
            }

            if (group.LeaderId is null)
            {
                return group.Mode is AttackMode.Hold or AttackMode.Stand ? null : goal;
            }
        }

        // The leader plans with 70% of its movement, so that the rest can keep up.
        var movement = (UnitStats.Movement(planner).Total * MovementRange.PointInTenths + 1) * 179 / 256;
        var reached = MovementRange.Walk(
            state, planner with { Position = group.Center }, terrain, movement, other => IsInTheWay(state, planner, other));
        return map.WalkBack(goal, reached.ContainsKey);

        int? CostForPlanner(Tile tile) => state.Map.TerrainAt(tile) is CastleTerrain or RampartTerrain
            ? WallCost
            : CostOf(state, planner, tile);
    }

    /// <summary>Returns what the original uses to compare distances. It is not what moving costs, but grows with it.</summary>
    private int? CostOf(BattleState state, BattleUnit unit, Tile tile) =>
        terrain.MoveCostIndexes[(int)unit.Class.MovementType][state.Map.TerrainAt(tile)] + 1;

    private static bool IsInTheWay(BattleState state, BattleUnit unit, BattleUnit other) =>
        state.RelationBetween(unit, other) is Allegiance.Enemy or Allegiance.Neutral;

    private static LocationData PlaceOf(BattleState state, int id) => state.Locations.FirstOrDefault(place => place.Id == id)
        ?? throw new InvalidOperationException($"A plan refers to location {id}, which is not in the battle.");

    private static bool IsHeldByFoe(BattleState state, int castle) => state.CastleOwners.TryGetValue(castle, out var owner)
        && state.Armies[state.ActiveArmy].Relations[owner] == Allegiance.Enemy;

    private static bool IsOwn(BattleState state, int castle) =>
        state.CastleOwners.TryGetValue(castle, out var owner) && owner == state.ActiveArmy;

    /// <summary>Returns how many tiles some movement points are by road, which costs 7 tenths. The original rounds up.</summary>
    private static int TilesReachedWith(int movement) => (movement * 256 + 178) / 179;

    /// <summary>Returns the place of what reaches the farthest, even if the unit cannot use it. The first wins a tie.</summary>
    private static int? LongestReachSlot(BattleUnit unit)
    {
        int? longest = null;
        for (var slot = 0; slot < unit.Inventory.Length; slot++)
        {
            if (unit.Inventory[slot].Item is { Weapon: { } weapon } item
                && (item.EquipmentType == EquipmentType.Weapon || item.StaffEffectId >= FirstHarmfulStaff)
                && (longest is null || weapon.MaxRange > unit.Inventory[longest.Value].Item.Weapon!.MaxRange))
            {
                longest = slot;
            }
        }

        return longest;
    }

    private static int LongestRangeOf(BattleUnit unit) =>
        LongestReachSlot(unit) is { } slot ? unit.Inventory[slot].Item.Weapon!.MaxRange : 0;

    private static void RequireShortRange(BattleUnit unit, WeaponData weapon)
    {
        if (weapon.MaxRange >= LongRange)
        {
            throw new NotSupportedException(
                $"The AI does not know how to use the long range weapon of unit {unit.Id} yet. The prologue has none.");
        }
    }

    /// <summary>Returns the tiles that a weapon reaches from any of some others, by its shortest and longest range.</summary>
    private static HashSet<Tile> AttackedFrom(IEnumerable<Tile> stops, WeaponData weapon)
    {
        var attacked = new HashSet<Tile>();
        foreach (var stop in stops)
        {
            for (var y = -2; y <= 2; y++)
            {
                for (var x = -2; x <= 2; x++)
                {
                    var distance = Math.Abs(x) + Math.Abs(y);
                    if (distance is 1 or 2 && (distance == weapon.MinRange || distance == weapon.MaxRange))
                    {
                        attacked.Add(new Tile(stop.X + x, stop.Y + y));
                    }
                }
            }
        }

        return attacked;
    }

    /// <summary>The turn of a unit.</summary>
    private sealed class Turn
    {
        private readonly ArmyAi _ai;
        private readonly BattleState _state;
        private readonly Group _group;
        private readonly Member _member;
        private readonly BattleUnit _unit;
        private readonly bool _isGuarding;
        private readonly ImmutableDictionary<Tile, int> _reached;
        private readonly Dictionary<Tile, int> _threats;

        public Turn(ArmyAi ai, BattleState state, Group group, Member member)
        {
            (_ai, _state, _group, _member, _unit) = (ai, state, group, member, state.Unit(member.Id));
            _isGuarding = state.IsGuarding(_unit);
            if (_unit.Status == UnitStatus.Berserk)
            {
                throw new NotSupportedException($"The AI does not know what a berserk unit does yet, like unit {_unit.Id}.");
            }

            _reached = MovementRange.Walk(
                state,
                _unit,
                ai.Terrain,
                _unit.CantoMovement ?? UnitStats.Movement(_unit).Total * MovementRange.PointInTenths,
                other => IsInTheWay(state, _unit, other));
            _threats = group.Mode is AttackMode.Hold or AttackMode.Stand ? [] : CountThreats();
        }

        private bool IsCanto => _unit.CantoMovement is not null;

        public Order? Decide()
        {
            if (TakeCastle() is { } siege)
            {
                return siege;
            }

            var goal = (Tile: _member.Destination, Order: (Func<Tile, Order>?)null);
            if (_isGuarding)
            {
                if (AttackAtGate() is { } sally)
                {
                    return sally;
                }
            }
            else
            {
                switch (_group.Objective)
                {
                    case Objective.Hold or Objective.Stand when !_group.IsFoeNear:
                        return MoveTowards(goal.Tile, null);
                    case Objective.RaidVillages when NearestVillage() is { } village:
                        return MoveTowards(village, tile => new RaidOrder(_unit.Id, tile));
                    case Objective.Talk when Talk() is { } talk:
                        return talk;
                }
            }

            return IsCanto || ChooseAttack() is not { } attack ? MoveTowards(goal.Tile, goal.Order) : attack;
        }

        /// <summary>Takes a castle in reach, or attacks who guards it.</summary>
        private Order? TakeCastle()
        {
            if (_group.Mode == AttackMode.AvoidCastles)
            {
                return null;
            }

            foreach (var castle in _state.Locations.Where(place => place.Kind == LocationKind.Castle))
            {
                var gate = BattleState.EntranceOf(castle);
                if (!IsHeldByFoe(_state, castle.Id)
                    || _state.DestroyedLocations.Contains(castle.Id)
                    || !_reached.ContainsKey(gate)
                    || !IsFreeFor(gate))
                {
                    continue;
                }

                if (_state.GuardOf(castle) is not { } guard)
                {
                    return new SeizeOrder(_unit.Id, gate);
                }

                if (!IsCanto && FightAcrossGate(guard, _state.Turn >= DesperateTurn) is { } slot)
                {
                    // Two weapons that reach two tiles fight without coming any closer.
                    var isFromAfar = guard.EquippedWeapon?.Weapon is { MaxRange: not 2 }
                        && _member.Fighter.Weapon?.Weapon?.MaxRange == 2;
                    return new AttackOrder(_unit.Id, gate, slot, guard.Id, IsAssault: !isFromAfar);
                }
            }

            return null;
        }

        /// <summary>Attacks, from the castle that the unit guards, who is at its gate.</summary>
        private AttackOrder? AttackAtGate() =>
            !IsCanto
            && _state.UnitAt(_unit.Position with { Y = _unit.Position.Y + BattleState.GateDistance }) is { } foe
            && IsInTheWay(_state, _unit, foe)
            && FightAcrossGate(foe, isDesperate: false) is { } slot
                ? new AttackOrder(_unit.Id, _unit.Position, slot, foe.Id, IsAssault: true)
                : null;

        /// <summary>Returns the place of the weapon for a fight between a castle and its gate, or null if it is no use.</summary>
        private int? FightAcrossGate(BattleUnit other, bool isDesperate) =>
            _unit.EquippedWeapon is { Weapon.MinRange: 1 } item
            && CanUse(item)
            && (isDesperate || _ai._guess.DoesAnythingAcrossGate(
                AiFighter.Of(_unit, _unit.EquippedSlot, _ai.HolyBlood),
                AiFighter.Of(other, other.EquippedSlot, _ai.HolyBlood),
                CastleTerrain))
                ? _unit.EquippedSlot
                : null;

        private bool CanUse(ItemData item) => Equipment.CanEquip(_unit, item, _ai.HolyBlood)
            && !(_unit.Status == UnitStatus.Silence && AiFighter.IsMagic(item.Weapon!.Type));

        private Tile? NearestVillage()
        {
            var villages = _state.Locations.Where(place => _state.IsOpenVillage(place))
                .Select(BattleState.EntranceOf)
                .Where(IsFreeFor)
                .ToHashSet();
            return villages.Count == 0
                ? null
                : new DistanceMap(_state.Map, _unit.Position, tile => _ai.CostOf(_state, _unit, tile), villages.Contains).Found;
        }

        private TalkOrder? Talk()
        {
            if (IsCanto || _unit.Id != _group.LeaderId || _state.Units.FirstOrDefault(unit => unit.Id == _group.TalkTargetId) is not { } other)
            {
                return null;
            }

            var (x, y) = (other.Position.X, other.Position.Y);
            foreach (var tile in new Tile[] { new(x, y - 1), new(x - 1, y), new(x + 1, y), new(x, y + 1) })
            {
                if (_reached.ContainsKey(tile) && IsFreeFor(tile) && _state.Map.TerrainAt(tile) != GateTerrain)
                {
                    return new TalkOrder(_unit.Id, tile, other.Id);
                }
            }

            return null;
        }

        /// <summary>Whether a tile is empty, or the unit is on it.</summary>
        private bool IsFreeFor(Tile tile) => _state.UnitAt(tile) is not { } other || other.Id == _unit.Id;

        /// <summary>Looks at every way to attack every foe, and returns the best one, or null if there is none.</summary>
        private AttackOrder? ChooseAttack()
        {
            var mode = _isGuarding ? AttackMode.Stand : _group.Mode;
            AttackOrder? best = null;
            var (bestScore, bestDistance) = (0, 0);
            for (var slot = 0; slot < _unit.Inventory.Length; slot++)
            {
                var item = _unit.Inventory[slot].Item;
                _member.Fighter = AiFighter.Of(_unit, slot, _ai.HolyBlood);
                if (item is { EquipmentType: EquipmentType.Staff, StaffEffectId: < FirstUtilityStaff or >= FirstHarmfulStaff })
                {
                    throw new NotSupportedException($"The AI does not know how to use the staff of unit {_unit.Id} yet. The prologue has none.");
                }

                if (!CanUse(item))
                {
                    continue;
                }

                RequireShortRange(_unit, item.Weapon!);
                foreach (var target in _ai._targets)
                {
                    if (_state.Units.FirstOrDefault(unit => unit.Id == target.Id) is not { } foe
                        || (_group.Mode == AttackMode.AvoidCastles && _state.IsGuarding(foe))
                        || _unit.Position.DistanceTo(foe.Position) > _member.Reach)
                    {
                        continue;
                    }

                    foreach (var tile in TilesAround(foe.Position, item.Weapon!))
                    {
                        if (Score(tile, target, foe, mode) is not { } score)
                        {
                            continue;
                        }

                        var distance = _unit.Position.DistanceTo(tile);
                        if (best is null || IsBetter(score, distance))
                        {
                            (bestScore, bestDistance) = (score, distance);
                            best = new AttackOrder(_unit.Id, tile, slot, foe.Id);
                        }
                    }
                }
            }

            return best;

            // The fewer stars the leader has, the more often luck decides.
            bool IsBetter(int score, int distance) => _ai.Random.Next() is var roll && roll >= _group.Leadership
                ? roll % 2 == 0
                : score > bestScore || (score == bestScore && distance < bestDistance);
        }

        /// <summary>
        /// Returns the tiles from which a weapon reaches another, from the shortest range to the longest. Each round starts
        /// below and goes clockwise.
        /// </summary>
        private IEnumerable<Tile> TilesAround(Tile center, WeaponData weapon)
        {
            for (var range = weapon.MinRange; range <= weapon.MaxRange; range++)
            {
                var (x, y) = (center.X, center.Y + range);
                foreach (var (stepX, stepY) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
                {
                    for (var i = 0; i < range; i++, x += stepX, y += stepY)
                    {
                        var tile = new Tile(x, y);
                        if (!MovementRange.IsEdge(_state.Map, tile))
                        {
                            yield return tile;
                        }
                    }
                }
            }
        }

        /// <summary>Returns how good it is to attack from a tile, or null if the unit would not.</summary>
        private int? Score(Tile tile, Target target, BattleUnit foe, int mode)
        {
            if (tile != _unit.Position)
            {
                if (_state.UnitAt(tile) is not null)
                {
                    return null;
                }

                // The original does not look at the terrain where the unit already is, and keeps the last one, even if
                // nobody could stand there.
                _ai._attackTerrain = _state.Map.TerrainAt(tile);
                if (_ai.CostOf(_state, _unit, tile) is null)
                {
                    return null;
                }
            }

            if (_ai._attackTerrain == GateTerrain || !IsAllowed(tile, mode))
            {
                return null;
            }

            var own = _member.Fighter;
            var distance = foe.Position.DistanceTo(tile);
            if (_ai._guess.Between(own, target.Fighter, target.Terrain, distance) is not { } dealt)
            {
                return null;
            }

            var taken = _ai._guess.Between(target.Fighter, own, _ai._attackTerrain, distance)?.Expected ?? 0;
            return dealt.Expected
                + Math.Max(0, HealthyHp - foe.Hp) + (dealt.OnHit >= foe.Hp ? DefeatBonus : 0)
                - taken
                - Math.Max(0, HealthyHp - _unit.Hp)
                - Math.Min(HighestThreat, _threats.GetValueOrDefault(tile));
        }

        private bool IsAllowed(Tile tile, int mode) => mode switch
        {
            AttackMode.Normal or AttackMode.AvoidCastles => _reached.ContainsKey(tile),
            AttackMode.Stand => tile == _unit.Position,
            _ => throw new NotSupportedException(
                $"The AI does not know how to choose a target in the mode {mode} yet, which group {_group.Number} of army {_unit.Army} has."),
        };

        /// <summary>Counts the foes that could attack each tile in their next phase.</summary>
        private Dictionary<Tile, int> CountThreats()
        {
            var threats = new Dictionary<Tile, int>();
            var (left, top) = (LowerLimit(_group.Center.X), LowerLimit(_group.Center.Y));
            var (right, bottom) = (UpperLimit(_group.Center.X), UpperLimit(_group.Center.Y));
            foreach (var target in _ai._targets)
            {
                var (x, y) = (target.Position.X, target.Position.Y);
                if (x < left || x >= right || y < top || y >= bottom
                    || target.Fighter.Weapon?.Weapon is not { MinRange: <= 2 } weapon
                    || _state.Units.All(unit => unit.Id != target.Id))
                {
                    continue;
                }

                var movement = UnitStats.Movement(target.Fighter.Unit).Total * MovementRange.PointInTenths;
                var reached = MovementRange.Walk(
                    _state,
                    target.Fighter.Unit,
                    _ai.Terrain,
                    movement,
                    other => _state.Armies[_unit.Army].Relations[other.Army] is Allegiance.Own or Allegiance.Allied);
                foreach (var tile in AttackedFrom(reached.Keys, weapon))
                {
                    threats[tile] = threats.GetValueOrDefault(tile) + 1;
                }
            }

            return threats;

            static int LowerLimit(int center) => center < ThreatDistance ? 1 : center - ThreatDistance;
            static int UpperLimit(int center) => center + ThreatDistance >= 64 ? 63 : center + ThreatDistance;
        }

        /// <summary>Goes as near as it can to a tile, or to the goal of the group if there is no way to get closer.</summary>
        /// <param name="act">What to do there, if it arrives.</param>
        private Order? MoveTowards(Tile destination, Func<Tile, Order>? act)
        {
            if (destination == _unit.Position && act is null)
            {
                return StayPut();
            }

            foreach (var goal in new[] { destination, _group.Goal })
            {
                if (ClosestTo(goal) is { } tile)
                {
                    return tile == goal && act is not null ? act(tile) : new WaitOrder(_unit.Id, tile);
                }
            }

            return StayPut();
        }

        /// <summary>The original does not even end the turn of who does not move, except after an attack.</summary>
        private WaitOrder? StayPut() => IsCanto ? new WaitOrder(_unit.Id, _unit.Position) : null;

        /// <summary>
        /// Returns the tile that takes the unit the closest to another, or null if it is already the one or there is no way.
        /// </summary>
        private Tile? ClosestTo(Tile goal)
        {
            if (goal.X is < 1 or > 62 || goal.Y is < 1 or > 62)
            {
                return null;
            }

            if (goal == _unit.Position)
            {
                return goal;
            }

            var distances = new DistanceMap(_state.Map, goal, CostWithUnits, tile => tile == _unit.Position);
            if (distances.Found is null)
            {
                return null;
            }

            var radius = TilesReachedWith(UnitStats.Movement(_unit).Total + 1);
            var closest = (
                from y in Enumerable.Range(_unit.Position.Y - radius, 2 * radius + 1)
                from x in Enumerable.Range(_unit.Position.X - radius, 2 * radius + 1)
                let tile = new Tile(x, y)
                where _reached.ContainsKey(tile) && IsFreeFor(tile) && _state.Map.TerrainAt(tile) != GateTerrain
                let distance = distances.At(tile)
                where distance is not null
                select (Tile: tile, Distance: distance, Threat: _threats.GetValueOrDefault(tile)))
                .OrderBy(option => option.Distance)
                .ThenBy(option => option.Threat)
                .Select(option => (Tile?)option.Tile)
                .FirstOrDefault();
            // The original stays, and ends the unit's turn, if it can stop nowhere.
            return closest is null ? _unit.Position : closest == _unit.Position ? null : closest;

            int? CostWithUnits(Tile tile) => _ai.CostOf(_state, _unit, tile)
                + (_state.UnitAt(tile) is { } other && IsInTheWay(_state, _unit, other) ? BlockedCost : 0);
        }
    }

    private TerrainData Terrain => terrain;

    private HolyBloodData HolyBlood => holyBlood;

    private IRandomNumbers Random => random;
}
