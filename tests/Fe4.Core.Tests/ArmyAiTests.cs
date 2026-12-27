using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;
using Fe4.Core.Rules.Ai;

namespace Fe4.Core.Tests;

/// <summary>The enemies stand to the left and the player's units to the right, on plains that cost one point of movement.</summary>
public sealed class ArmyAiTests
{
    private const int Player = 0;
    private const int Enemies = 1;
    private const int Friends = 2;

    private const int Plains = 1;
    private const int Woods = 2;
    private const int Wall = 20;
    private const int CastleTerrain = 9;
    private const int GateTerrain = 12;

    private const int Width = 24;
    private const int Height = 14;

    private const int Home = 0;
    private const int Fort = 1;
    private const int NearVillage = 2;
    private const int FarVillage = 3;

    /// <summary>Low enough for the best option to always win.</summary>
    private const int BadLuckNeverDecides = 0;

    private static readonly LocationData[] Locations =
    [
        new(Home, LocationKind.Castle, "城", 21, 3),
        new(Fort, LocationKind.Castle, "城", 12, 9),
        new(NearVillage, LocationKind.Village, null, 6, 12, 5000),
        new(FarVillage, LocationKind.Village, null, 18, 12, 5000),
    ];

    private static readonly ArmyData[] Armies =
    [
        new("味方", Home, [Allegiance.Own, Allegiance.Enemy, Allegiance.Allied]),
        new("敵", null, [Allegiance.Enemy, Allegiance.Own, Allegiance.Enemy]),
        new(null, null, [Allegiance.Allied, Allegiance.Enemy, Allegiance.Own]),
    ];

    private static readonly PlanStep[] Fight = [new SetMode(2), new AttackFoes()];

    [Fact]
    public void FormationSlot31OffsetsTheDestinationEvenWithoutALeader()
    {
        var member = Enemy(1, 5, 5) with { Inventory = [], EquippedSlot = null, Formation = 31 };
        var target = Foe(10, 8, 8);
        var move = Assert.IsType<WaitOrder>(Decide(Battle(member, target), Fight));
        Assert.Equal(new Tile(8, 5), move.Destination);
        var ordinary = Assert.IsType<WaitOrder>(Decide(Battle(member with { Formation = 0 }, target), Fight));
        Assert.NotEqual(move.Destination, ordinary.Destination);
    }

    // Whom it attacks.

    [Fact]
    public void AttacksWhomItHurtsTheMost()
    {
        var tough = Foe(10, 8, 3) with { PersonalStats = Defense(4) };
        var soft = Foe(11, 8, 7) with { PersonalStats = Defense(0) };

        Assert.Equal(soft.Id, Attack(Battle(Enemy(1, 5, 5), tough, soft)).TargetId);
        Assert.Equal(tough.Id, Attack(Battle(Enemy(1, 5, 5), tough with { PersonalStats = Defense(0) }, soft with { PersonalStats = Defense(4) })).TargetId);
    }

    [Fact]
    public void PrefersWhoIsHurt()
    {
        var healthy = Foe(10, 8, 3) with { Hp = 21 };
        var hurt = Foe(11, 8, 7) with { Hp = 20 };

        Assert.Equal(hurt.Id, Attack(Battle(Enemy(1, 5, 5), healthy, hurt)).TargetId);
        // Above 20 it makes no difference, and the one with the lowest number is looked at first.
        Assert.Equal(healthy.Id, Attack(Battle(Enemy(1, 5, 5), healthy, hurt with { Hp = 40 })).TargetId);
    }

    [Fact]
    public void PrefersWhoWouldFall()
    {
        // The second would hit back harder, so it is only worth it because it falls.
        var healthier = Foe(10, 8, 3) with { Hp = 12 };
        var falling = Unit(11, 8, 7, Sword(might: 15)) with { Hp = 11 };
        var enemy = Enemy(1, 5, 5, items: Sword(might: 11));

        Assert.Equal(falling.Id, Attack(Battle(enemy, healthier, falling)).TargetId);
        Assert.Equal(healthier.Id, Attack(Battle(enemy, healthier, falling with { Hp = 12 })).TargetId);
    }

    [Fact]
    public void PrefersWhoCannotAnswer()
    {
        var armed = Foe(10, 8, 3);
        var unarmed = Foe(11, 8, 7) with { Inventory = [], EquippedSlot = null };

        Assert.Equal(unarmed.Id, Attack(Battle(Enemy(1, 5, 5), armed, unarmed)).TargetId);
    }

    [Fact]
    public void AttacksFromAfarIfThatIsSafer()
    {
        var javelin = Sword(minRange: 1, maxRange: 2);

        var order = Attack(Battle(Enemy(1, 5, 5, items: javelin), Foe(10, 9, 5)));

        Assert.Equal(2, Distance(order.Destination, new Tile(9, 5)));
    }

    [Fact]
    public void ChoosesTheBestOfItsWeapons()
    {
        var state = Battle(Enemy(1, 5, 5, items: [Sword(might: 1), Sword(might: 6, id: 2), Sword(might: 3, id: 3)]), Foe(10, 8, 5));

        Assert.Equal(1, Attack(state).Slot);
    }

    [Fact]
    public void SilencedUnitDoesNotUseMagic()
    {
        var tome = Weapon(WeaponType.Fire, might: 20, id: 2);
        var enemy = Enemy(1, 5, 5, items: [tome, Sword()]) with
        {
            Class = TestData.Class((WeaponType.Sword, WeaponRank.A), (WeaponType.Fire, WeaponRank.A)),
        };

        Assert.Equal(0, Attack(Battle(enemy, Foe(10, 8, 5))).Slot);
        Assert.Equal(1, Attack(Battle(enemy with { Status = UnitStatus.Silence }, Foe(10, 8, 5))).Slot);
    }

    [Fact]
    public void AttacksFromTheNearestTileIfAllAreAsGood() =>
        Assert.Equal(new Tile(7, 5), Attack(Battle(Enemy(1, 5, 5), Foe(10, 8, 5))).Destination);

    [Fact]
    public void AvoidsTheTilesThatMoreFoesCanAttack()
    {
        // Who cannot move only threatens the tiles next to it, and nobody wants to attack who has a lot of defense.
        var target = Foe(10, 8, 5) with { Class = Immobile };
        var guard = Foe(11, 7, 4) with { Class = Immobile, PersonalStats = Defense(50) };

        var order = Attack(Battle(Enemy(1, 5, 5), target, guard));

        Assert.Equal((target.Id, new Tile(8, 6)), (order.TargetId, order.Destination));
    }

    [Fact]
    public void WithoutAGoodLeaderLuckCanDecide()
    {
        // There are four tiles from which to attack: below, left, above and right. The first takes no number.
        var state = Battle(Enemy(1, 5, 5), Foe(10, 8, 5));

        Assert.Equal(new Tile(7, 5), Attack(state, 49, 49, 49).Destination);
        // From 50 on, an even number changes the option and an odd one does not, whatever they are worth.
        Assert.Equal(new Tile(9, 5), Attack(state, 49, 49, 50).Destination);
        Assert.Equal(new Tile(8, 6), Attack(state, 51, 51, 51).Destination);
    }

    [Fact]
    public void StarsOfTheLeaderLeaveLessToLuck()
    {
        var leader = Enemy(1, 5, 5) with
        {
            IsLeader = true,
            Character = TestData.Character() with { LeadershipStars = 2 },
        };

        Assert.Equal(new Tile(7, 5), Attack(Battle(leader, Foe(10, 8, 5)), 69, 69, 69).Destination);
        Assert.Equal(new Tile(9, 5), Attack(Battle(leader, Foe(10, 8, 5)), 70, 70, 70).Destination);
    }

    [Fact]
    public void AttacksOnlyWhereItCanDoDamage()
    {
        var order = Decide(Battle(Enemy(1, 5, 5), Foe(10, 8, 5) with { PersonalStats = Defense(50) }), Fight);

        Assert.IsType<WaitOrder>(order);
    }

    [Fact]
    public void PrefersWhoHasNoCoverFromTheTerrain()
    {
        var state = Battle([Enemy(1, 5, 5), Foe(10, 8, 3), Foe(11, 8, 7)], (new Tile(8, 3), Woods));

        Assert.Equal(11, Attack(state).TargetId);
    }

    /// <summary>A raid can take the cover from the terrain in the middle of a phase.</summary>
    [Fact]
    public void RemembersTheTerrainThatItsFoesHadWhenThePhaseBegan()
    {
        var enemies = new[] { Enemy(1, 5, 5), Enemy(2, 2, 2) };
        var (one, other) = (Foe(10, 8, 3), Foe(11, 8, 7));
        var before = Battle([.. enemies, one, other], (one.Position, Woods));
        var after = Battle([.. enemies, one, other], (other.Position, Woods));
        var ai = Ai(Fight);

        Assert.Equal(2, ai.NextUnit(before));
        ai.Decide(before);
        Assert.Equal(1, ai.NextUnit(after));

        Assert.Equal(other.Id, Assert.IsType<AttackOrder>(ai.Decide(after)).TargetId);
    }

    /// <summary>As the original does, a unit that stays where it is uses the terrain of the last tile that another one looked at.</summary>
    [Fact]
    public void GoesOnWithWhatAnotherRemembered()
    {
        // It looks at its own tile first, and it cannot go to the others.
        var state = Battle(Enemy(1, 5, 5) with { Class = Immobile }, Foe(10, 5, 4));

        Assert.IsType<AttackOrder>(DecideWith(new AiMemory([], Plains)));
        Assert.IsNotType<AttackOrder>(DecideWith(new AiMemory([], GateTerrain)));

        Order? DecideWith(AiMemory memory)
        {
            var ai = new ArmyAi(
                new PlanData([Plan(), Plan(Fight), Plan()]),
                TestData.Combat,
                Terrain,
                TestData.HolyBlood,
                new SameNumber(BadLuckNeverDecides),
                memory);
            Assert.Equal(memory.AttackTerrain, ai.Memory.AttackTerrain);
            ai.NextUnit(state);
            return ai.Decide(state);
        }
    }

    [Theory]
    [InlineData(1, 254)]
    [InlineData(2, 255)]
    [InlineData(3, 0)]
    public void FormationRowsWrapAsBytes(int row, int expected)
    {
        var ai = Ai(Fight);
        var state = Battle(Enemy(1, 5, 5) with { Formation = 31 }, Foe(10, 8, row));
        Assert.Equal(1, ai.NextUnit(state));
        Assert.Equal(expected, Assert.Single(ai.Memory.DestinationRows));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(31)]
    public void GuardGoesTowardsTheRowThatAnotherRemembered(int? slot)
    {
        var state = Battle(Enemy(1, 12, 9) with { Formation = slot }, Foe(10, 20, 9)).WithCastleOwner(Fort, Enemies);

        Assert.NotEqual(DecideWith(0), DecideWith(13));

        Order? DecideWith(int row)
        {
            var ai = new ArmyAi(
                new PlanData([Plan(), Plan(Fight), Plan()]),
                TestData.Combat,
                Terrain,
                TestData.HolyBlood,
                new SameNumber(BadLuckNeverDecides),
                new AiMemory([row], 0));
            ai.NextUnit(state);
            Assert.Equal(row, Assert.Single(ai.Memory.DestinationRows));
            return ai.Decide(state);
        }
    }

    /// <summary>The turns stop at the last number, but the battle goes on.</summary>
    [Fact]
    public void ActsEachTimeThatTheLastTurnRepeats()
    {
        var state = Battle(Enemy(1, 5, 5), Foe(10, 8, 5));
        var turn = (state.Turn, state.ActiveArmy);
        var ai = Ai(Fight);
        Assert.Equal(1, ai.NextUnit(state));
        ai.Decide(state);
        Assert.Null(ai.NextUnit(state));
        Assert.Null(ai.NextUnit(state));

        var again = state.WithPhase(turn.Turn, Player).WithPhase(turn.Turn, turn.ActiveArmy);

        Assert.Equal(1, ai.NextUnit(again));
        Assert.IsType<AttackOrder>(ai.Decide(again));
    }

    [Fact]
    public void AttacksTheFriendsOfItsFoesToo() =>
        Assert.Equal(10, Attack(Battle(Enemy(1, 5, 5), Foe(10, 8, 5) with { Army = Friends })).TargetId);

    // Where it goes.

    [Fact]
    public void GoesTowardsTheNearestFoe()
    {
        var order = Decide(Battle(Enemy(1, 2, 5), Foe(10, 20, 5), Foe(11, 2, 12) with { Position = new Tile(19, 12) }), Fight);

        var wait = Assert.IsType<WaitOrder>(order);
        Assert.Equal((6, 12), (Distance(wait.Destination, new Tile(2, 5)), Distance(wait.Destination, new Tile(20, 5))));
    }

    [Fact]
    public void LeaderDoesNotLeaveTheRestBehind()
    {
        var state = Battle(Enemy(1, 2, 5) with { IsLeader = true }, Foe(10, 20, 5));

        var wait = Assert.IsType<WaitOrder>(Decide(state, Fight));

        // It is 70% of the 6 that it could.
        Assert.Equal(4, Distance(wait.Destination, new Tile(2, 5)));
    }

    [Fact]
    public void DoesNotStopOnAnotherUnitNorOnAGate()
    {
        // The nearest tile it reaches is taken by a friend in one case, and is the gate of the fort in the other.
        var inTheWay = Battle(Enemy(1, 2, 5) with { Ai = 2 }, Enemy(2, 8, 5) with { Class = Immobile }, Foe(10, 20, 5));
        var atTheGate = Battle(Enemy(1, 6, 11), Foe(10, 20, 11)).WithCastleOwner(Fort, Enemies);

        Assert.Equal(5, Distance(LastWait(inTheWay).Destination, new Tile(2, 5)));
        Assert.Equal(5, Distance(LastWait(atTheGate).Destination, new Tile(6, 11)));

        static WaitOrder LastWait(BattleState state)
        {
            var ai = Ai(Fight);
            Order? order = null;
            while (ai.NextUnit(state) is not null)
            {
                order = ai.Decide(state);
            }

            return Assert.IsType<WaitOrder>(order);
        }
    }

    [Fact]
    public void GoesAroundWhoBlocksTheWay()
    {
        // The wall has a gap that a foe blocks, too tough to attack, and another a bit farther.
        var walls = Enumerable.Range(0, Height).Where(y => y is not (5 or 7)).Select(y => (new Tile(10, y), Wall)).ToArray();
        var state = Battle([Enemy(1, 8, 5), Foe(10, 10, 5) with { PersonalStats = Defense(50) }], walls);

        var wait = Assert.IsType<WaitOrder>(Decide(state, [new AttackCastle(Home, Mode: 2)]));

        Assert.True(wait.Destination.X > 10);
    }

    [Fact]
    public void StaysIfThereIsNoWay()
    {
        var walls = Enumerable.Range(0, Height).Select(y => (new Tile(10, y), Wall)).ToArray();

        Assert.Null(Decide(Battle([Enemy(1, 5, 5), Foe(10, 15, 5)], walls), Fight));
    }

    [Fact]
    public void GroupThatHoldsMovesOnlyWhenItCanFight()
    {
        PlanStep[] plan = [new AttackOrHold()];

        Assert.Null(Decide(Battle(Enemy(1, 2, 5), Foe(10, 12, 5)), plan));
        Assert.IsType<AttackOrder>(Decide(Battle(Enemy(1, 2, 5), Foe(10, 9, 5)), plan));
    }

    [Fact]
    public void WhoCanFightGoesFirstInAGroupThatHolds()
    {
        var state = Battle(Enemy(1, 2, 5), Enemy(2, 6, 5), Enemy(3, 2, 8), Foe(10, 12, 5));

        Assert.Equal([2, 3, 1], OrderOfTurns(state, [new AttackOrHold()]));
    }

    // Castles and villages.

    [Fact]
    public void TakesACastleWithoutAGuard()
    {
        var order = Decide(Battle(Enemy(1, 10, 11), Foe(10, 20, 11)), [new AttackCastle(Fort, Mode: 1)]);

        Assert.Equal(new SeizeOrder(1, new Tile(12, 11)), order);
    }

    [Fact]
    public void AssaultsTheGuardOfACastle()
    {
        var guard = Foe(10, 12, 9);

        var order = Attack(Battle(Enemy(1, 10, 11), guard), [new AttackCastle(Fort, Mode: 1)]);

        Assert.Equal(new AttackOrder(1, new Tile(12, 11), 0, guard.Id, IsAssault: true), order);
    }

    [Fact]
    public void GoesToTheNextCastleWhenTheFirstIsNotOfAFoe()
    {
        var state = Battle(Enemy(1, 15, 7), Foe(10, 2, 2)).WithCastleOwner(Fort, Enemies);

        var order = Decide(state, [new AttackCastle(Fort, Mode: 1), new AttackCastle(Home, Mode: 1)]);

        var wait = Assert.IsType<WaitOrder>(order);
        Assert.True(Distance(wait.Destination, new Tile(21, 5)) < Distance(new Tile(15, 7), new Tile(21, 5)));
    }

    [Fact]
    public void GuardAttacksWhoIsAtTheGateAndNobodyElse()
    {
        PlanStep[] plan = [new DefendCastle(Fort, Mode: 5)];
        var guard = Enemy(1, 12, 9);
        BattleState With(BattleUnit foe) => Battle(guard, foe).WithCastleOwner(Fort, Enemies);

        Assert.Equal(new AttackOrder(1, new Tile(12, 9), 0, 10, IsAssault: true), Decide(With(Foe(10, 12, 11)), plan));
        Assert.Null(Decide(With(Foe(10, 14, 9)), plan));
    }

    [Fact]
    public void RaidsTheNearestVillage()
    {
        PlanStep[] plan = [new RaidVillages(), new AttackFoes()];
        var state = Battle(Enemy(1, 5, 10), Foe(10, 20, 2));

        Assert.Equal(new RaidOrder(1, new Tile(6, 12)), Decide(state, plan));

        var wait = Assert.IsType<WaitOrder>(Decide(state.WithDestroyed(NearVillage), plan));
        Assert.Equal(6, Distance(wait.Destination, new Tile(5, 10)));
        Assert.Equal(9, Distance(wait.Destination, new Tile(18, 12)));
    }

    [Fact]
    public void AttacksWhenThereAreNoVillagesLeft()
    {
        var state = Battle(Enemy(1, 5, 5), Foe(10, 8, 5)).WithDestroyed(NearVillage).WithDestroyed(FarVillage);

        Assert.IsType<AttackOrder>(Decide(state, [new RaidVillages(), new AttackFoes()]));
    }

    [Fact]
    public void LeaderGoesToTalk()
    {
        var other = Foe(10, 9, 5) with { Character = TestData.Character(id: 30) };
        PlanStep[] plan = [new SetMode(7), new TalkTo(30)];

        Assert.Equal(new TalkOrder(1, new Tile(9, 4), 10), Decide(Battle(Enemy(1, 5, 5) with { IsLeader = true }, other), plan));
        Assert.IsNotType<TalkOrder>(Decide(Battle(Enemy(1, 5, 5), other), plan));
    }

    // Plans.

    [Fact]
    public void GroupsActInOrderAndTheLastUnitsGoFirst()
    {
        var state = Battle(
            Enemy(1, 2, 2) with { Ai = 2 }, Enemy(2, 2, 4), Enemy(3, 2, 6) with { Ai = 2 }, Enemy(4, 2, 8), Foe(10, 20, 11));

        Assert.Equal([4, 2, 3, 1], OrderOfTurns(state, Fight));
    }

    [Fact]
    public void WhoCannotActHasNoTurn()
    {
        var state = Battle(
            Enemy(1, 2, 2) with { Status = UnitStatus.Sleep },
            Enemy(2, 2, 4) with { HasActed = true },
            Enemy(3, 2, 6),
            Foe(10, 20, 11));

        Assert.Equal([3], OrderOfTurns(state, Fight));
    }

    [Fact]
    public void PlanCanWaitForATurnOrAnEvent()
    {
        var state = Battle(Enemy(1, 2, 5), Foe(10, 20, 5));
        PlanStep[] turn = [new IfTurnReached(3, Fight)];
        PlanStep[] happened = [new IfEventHappened(6, Fight)];

        Assert.Null(FirstUnit(state.WithPhase(2, Enemies), turn));
        Assert.Equal(1, FirstUnit(state.WithPhase(3, Enemies), turn));
        Assert.Null(FirstUnit(state, happened));
        Assert.Equal(1, FirstUnit(state.WithPastEvent(6), happened));
    }

    [Fact]
    public void GroupWithoutALeaderForgetsItsPlan()
    {
        var state = Battle(Enemy(1, 2, 5), Foe(10, 20, 5));
        PlanStep[] plan = [new IfTurnReached(9, Fight)];

        Assert.Null(FirstUnit(state, plan));
        Assert.Equal(1, FirstUnit(state.WithLeaderlessGroup(Enemies, 1), plan));
    }

    [Fact]
    public void ArmyWithoutPlansDoesNothing()
    {
        var ai = new ArmyAi(new PlanData([Plan(), Plan(), Plan()]), TestData.Combat, TestData.Terrain, TestData.HolyBlood, new FixedNumbers());

        Assert.Null(ai.NextUnit(Battle(Enemy(1, 5, 5), Foe(10, 8, 5))));
    }

    [Fact]
    public void OnlyDecidesInThePhasesOfTheOthers()
    {
        var state = Battle(Enemy(1, 5, 5), Foe(10, 8, 5));

        Assert.Throws<InvalidOperationException>(() => Ai(Fight).NextUnit(state.WithPhase(1, Player)));
        Assert.Throws<InvalidOperationException>(() => Ai(Fight).Decide(state));
    }

    public static TheoryData<string, BattleUnit, PlanStep[]> Unsupported => new()
    {
        { "berserk", Enemy(1, 5, 5) with { Status = UnitStatus.Berserk }, Fight },
        { "long range", Enemy(1, 5, 5, items: Sword(minRange: 3, maxRange: 10)), Fight },
        { "long range", Enemy(1, 5, 5, items: Sword(minRange: 3, maxRange: 10)), [new AttackOrHold()] },
        { "staff", Enemy(1, 5, 5, items: Weapon(WeaponType.Staff, might: 0)), Fight },
        { "the mode 3", Enemy(1, 5, 5), [new SetMode(3), new AttackFoes()] },
        { "how to follow DefendCastle", Enemy(1, 5, 5), [new DefendCastle(Fort, Mode: 2)] },
    };

    [Theory]
    [MemberData(nameof(Unsupported), DisableDiscoveryEnumeration = true)]
    public void FailsWithWhatItDoesNotKnow(string problem, BattleUnit enemy, PlanStep[] plan)
    {
        var state = Battle(enemy, Foe(10, 8, 5)).WithCastleOwner(Fort, Enemies);

        var error = Assert.Throws<NotSupportedException>(() => Decide(state, plan));

        Assert.Contains(problem, error.Message);
    }

    [Fact]
    public void FailsWithAUnitWhoseGroupHasNoPlan()
    {
        var error = Assert.Throws<InvalidOperationException>(
            () => FirstUnit(Battle(Enemy(1, 5, 5) with { Ai = 5 }, Foe(10, 8, 5)), Fight));

        Assert.Contains("group 5 of army 1", error.Message);
    }

    private static ClassData Immobile => TestData.Class((WeaponType.Sword, WeaponRank.A)) with { Movement = 0 };

    private static BattleUnit Enemy(int id, int x, int y, params ItemData[] items) =>
        Unit(id, x, y, items) with { Army = Enemies, Ai = 1 };

    private static BattleUnit Foe(int id, int x, int y) => Unit(id, x, y);

    private static BattleUnit Unit(int id, int x, int y, params ItemData[] items) =>
        TestData.Unit(id, items.Length == 0 ? [Sword()] : items) with
        {
            Position = new Tile(x, y),
            Hp = 40,
            EquippedSlot = 0,
            PersonalStats = Defense(1),
        };

    private static Stats Defense(int value) => TestData.All(1) with { Defense = value };

    private static ItemData Sword(int might = 5, int id = 1, int minRange = 1, int maxRange = 1) =>
        Weapon(WeaponType.Sword, might, id, minRange, maxRange);

    /// <summary>A weapon that almost never misses.</summary>
    private static ItemData Weapon(WeaponType type, int might, int id = 1, int minRange = 1, int maxRange = 1)
    {
        var item = TestData.Weapon(id, type, minRange: minRange, maxRange: maxRange);
        return item with { Weapon = item.Weapon! with { Might = might, Accuracy = 200 } };
    }

    private static BattleState Battle(params BattleUnit[] units) => Battle(units, changes: []);

    private static BattleState Battle(BattleUnit[] units, params (Tile Tile, int Terrain)[] changes)
    {
        var terrain = Enumerable.Range(0, Height).Select(_ => Enumerable.Repeat(Plains, Width).ToArray()).ToArray();
        foreach (var castle in Locations.Where(place => place.Kind == LocationKind.Castle))
        {
            (terrain[castle.Y][castle.X], terrain[castle.Y + 2][castle.X]) = (CastleTerrain, GateTerrain);
        }

        foreach (var (tile, kind) in changes)
        {
            terrain[tile.Y][tile.X] = kind;
        }

        return new BattleState(new BattleMap(terrain), Armies, units, Locations).WithCastleOwner(Fort, Player).WithPhase(1, Enemies);
    }

    private static Dictionary<int, PlanStep[]> Plan(params PlanStep[] steps) =>
        steps.Length == 0 ? [] : new() { [1] = steps, [2] = steps };

    private static ArmyAi Ai(PlanStep[] plan, params int[] luck) => new(
        new PlanData([Plan(), Plan(plan), Plan()]),
        TestData.Combat,
        Terrain,
        TestData.HolyBlood,
        luck.Length == 0 ? new SameNumber(BadLuckNeverDecides) : new FixedNumbers(luck));

    /// <summary>The same terrains, but the gates of the castles cost as much as the plains and the woods protect.</summary>
    private static TerrainData Terrain
    {
        get
        {
            var costs = TestData.Terrain.MoveCostIndexes.Select(row => row.ToArray()).ToArray();
            foreach (var row in costs)
            {
                row[GateTerrain] = row[Plains];
            }

            var avoid = TestData.Terrain.Avoid.Select(row => row.ToArray()).ToArray();
            foreach (var row in avoid)
            {
                row[Woods] = 180;
            }

            return TestData.Terrain with { MoveCostIndexes = costs, Avoid = avoid };
        }
    }

    private static int? FirstUnit(BattleState state, PlanStep[] plan) => Ai(plan).NextUnit(state);

    private static Order? Decide(BattleState state, PlanStep[] plan, params int[] luck)
    {
        var ai = Ai(plan, luck);
        return ai.NextUnit(state) is null ? null : ai.Decide(state);
    }

    private static AttackOrder Attack(BattleState state, params int[] luck) => Attack(state, Fight, luck);

    private static AttackOrder Attack(BattleState state, PlanStep[] plan, params int[] luck) =>
        Assert.IsType<AttackOrder>(Decide(state, plan, luck));

    private static List<int> OrderOfTurns(BattleState state, PlanStep[] plan)
    {
        var ai = Ai(plan);
        var order = new List<int>();
        while (ai.NextUnit(state) is { } id)
        {
            order.Add(id);
            ai.Decide(state);
            state = state.With(state.Unit(id) with { HasActed = true });
        }

        return order;
    }

    private static int Distance(Tile one, Tile other) => Math.Abs(one.X - other.X) + Math.Abs(one.Y - other.Y);

    private sealed class SameNumber(int number) : IRandomNumbers
    {
        public int Next() => number;
    }
}
