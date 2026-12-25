using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;

namespace Fe4.Core.Tests;

public sealed class BattleRunnerTests
{
    private const int Player = 0;
    private const int Foes = 1;
    private const int Nameless = 2;

    private const int Plains = 1;
    private const int CastleTerrain = 9;
    private const int ChurchTerrain = 22;

    private static readonly Tile Church = new(3, 1);
    private static readonly Tile Castle = new(5, 1);
    private static readonly Tile Gate = new(5, 3);
    private static readonly Tile Field = new(1, 1);
    private static readonly LocationData Village = new(1, LocationKind.Village, null, 1, 3, 5000);

    private static readonly ArmyData[] Armies =
    [
        new("味方", 0, [Allegiance.Own, Allegiance.Enemy, Allegiance.Allied]),
        new("敵", null, [Allegiance.Enemy, Allegiance.Own, Allegiance.Enemy]),
        new(null, null, [Allegiance.Allied, Allegiance.Enemy, Allegiance.Own]),
    ];

    [Fact]
    public void BeginsWithThePlayersPhase()
    {
        var result = Runner().Begin(Battle(Unit()));

        Assert.Equal((1, Player), (result.State.Turn, result.State.ActiveArmy));
        Assert.Equal([new TurnStarted(1), new PhaseStarted(Player, IsAnnounced: true)], result.Events);
        Assert.Throws<InvalidOperationException>(() => Runner().Begin(result.State));
    }

    [Fact]
    public void EveryArmyHasItsPhaseAndThenTheTurnEnds()
    {
        var runner = Runner();
        var state = runner.Begin(Battle(Unit(), Unit(1, Foes, new Tile(1, 3)), Unit(2, Nameless, new Tile(3, 3)))).State;
        var events = new List<BattleEvent>();
        for (var i = 0; i < 3; i++)
        {
            var result = runner.Execute(state, new EndPhaseOrder());
            events.AddRange(result.Events);
            state = result.State;
        }

        Assert.Equal(
            [
                new PhaseStarted(Foes, IsAnnounced: true),
                new PhaseStarted(Nameless, IsAnnounced: false),
                new TurnStarted(2),
                new PhaseStarted(Player, IsAnnounced: true),
            ],
            events);
        Assert.Equal((2, Player), (state.Turn, state.ActiveArmy));
    }

    [Fact]
    public void ArmyWithoutUnitsHasAPhaseThatIsNotAnnounced()
    {
        var result = Runner().Execute(Started(Unit()), new EndPhaseOrder());

        Assert.Equal([new PhaseStarted(Foes, IsAnnounced: false)], result.Events);
    }

    [Fact]
    public void TurnsStopAt999()
    {
        var state = Battle(Unit()).WithPhase(turn: 999, army: Nameless);

        Assert.Equal(999, Runner().Execute(state, new EndPhaseOrder()).State.Turn);
    }

    [Fact]
    public void UnitMovesAndEndsItsAction()
    {
        var before = Started(Unit());

        var result = Runner().Execute(before, new WaitOrder(0, new Tile(2, 2)));

        var unit = result.State.Unit(0);
        Assert.Equal((new Tile(2, 2), true), (unit.Position, unit.HasActed));
        Assert.Equal(2, result.Events.Length);
        Assert.Equal([new(2, 1), new(2, 2)], Assert.IsType<UnitMoved>(result.Events[0]).Path);
        Assert.Equal(new ActionEnded(0), result.Events[1]);
        Assert.Equal((Field, false), (before.Unit(0).Position, before.Unit(0).HasActed));
    }

    [Fact]
    public void UnitCanWaitWhereItIs()
    {
        var result = Runner().Execute(Started(Unit()), new WaitOrder(0, Field));

        Assert.Equal([new ActionEnded(0)], result.Events);
        Assert.True(result.State.Unit(0).HasActed);
    }

    [Fact]
    public void UnitsCanActAgainWhenTheirOwnPhaseEnds()
    {
        var foe = Unit(1, Foes, new Tile(1, 3)) with { HasActed = true };
        var state = Started(Unit() with { HasActed = true }, foe);

        var next = Runner().Execute(state, new EndPhaseOrder()).State;

        Assert.False(next.Unit(0).HasActed);
        Assert.True(next.Unit(1).HasActed);
    }

    public static TheoryData<string, BattleState, Order> InvalidOrders => new()
    {
        { "has not begun", Battle(Unit()), new WaitOrder(0, Field) },
        { "has not begun", Battle(Unit()), new EndPhaseOrder() },
        { "no unit 7", Started(Unit()), new WaitOrder(7, Field) },
        { "belongs to army 1", Started(Unit(), Unit(1, Foes, Church)), new WaitOrder(1, Church) },
        { "already acted", Started(Unit() with { HasActed = true }), new WaitOrder(0, Field) },
        { "is asleep", Started(Unit() with { Status = UnitStatus.Sleep }), new WaitOrder(0, Field) },
        { "cannot stop at (0, 0)", Started(Unit()), new WaitOrder(0, new Tile(0, 0)) },
        { "cannot stop at (3, 1)", Started(Unit(), Unit(1, Player, Church)), new WaitOrder(0, Church) },
        { "cannot end at (5, 3), the gate", Started(Unit()), new WaitOrder(0, Gate) },
        { "cannot end at (5, 3), the gate", Started(Unit(0, Player, Gate)), new WaitOrder(0, Gate) },
    };

    [Theory]
    [MemberData(nameof(InvalidOrders), DisableDiscoveryEnumeration = true)]
    public void InvalidOrderIsRejected(string problem, BattleState state, Order order)
    {
        var error = Assert.Throws<InvalidOrderException>(() => Runner().Execute(state, order));

        Assert.Contains(problem, error.Message);
    }

    [Fact]
    public void AnotherArmyCanWaitAtTheGate()
    {
        var state = Battle(Unit(0, Foes, Gate)).WithPhase(turn: 1, army: Foes);

        Assert.True(Runner().Execute(state, new WaitOrder(0, Gate)).State.Unit(0).HasActed);
    }

    [Fact]
    public void SameOrdersAlwaysEndTheSame()
    {
        Order[] orders =
        [
            new WaitOrder(0, new Tile(2, 2)), new EndPhaseOrder(), new WaitOrder(1, new Tile(2, 3)),
            new EndPhaseOrder(), new EndPhaseOrder(), new WaitOrder(0, new Tile(3, 2)),
        ];

        var (first, second) = (Play(), Play());

        Assert.Contains(first.Events, happened => happened is UnitHealed { Source: HealingSource.Renewal });
        Assert.Equal(first.Events.Select(Describe), second.Events.Select(Describe));
        Assert.Equal(first.State.Units.AsEnumerable(), second.State.Units.AsEnumerable());

        (BattleState State, List<BattleEvent> Events) Play()
        {
            var runner = Runner(luck: [10, 90, 50]);
            var foe = WithSkill(Unit(1, Foes, new Tile(1, 3)), Skill.Renewal) with { Hp = 10 };
            // Its units are the same objects each time, so equal records mean equal contents.
            var begun = runner.Begin(Battle(SharedUnit, foe with { Character = SharedCharacter, Class = SharedUnit.Class }));
            var state = begun.State;
            var events = begun.Events.ToList();
            foreach (var order in orders)
            {
                var result = runner.Execute(state, order);
                state = result.State;
                events.AddRange(result.Events);
            }

            return (state, events);
        }

        static string Describe(BattleEvent happened) =>
            happened is UnitMoved moved ? $"{moved.UnitId}: {string.Join(' ', moved.Path)}" : happened.ToString();
    }

    [Fact]
    public void HealthyUnitWithAllItsHpIsLeftAlone()
    {
        var result = Runner().Begin(Battle(Unit(0, Player, Church) with { Gold = 100 }));

        Assert.Equal(2, result.Events.Length);
        Assert.Equal((40, 100), (result.State.Unit(0).Hp, result.State.Unit(0).Gold));
    }

    [Theory]
    [InlineData(10, 1000, 40, 850)]
    [InlineData(10, 150, 40, 0)] // Just enough
    [InlineData(10, 149, 39, 4)] // It buys what it can
    [InlineData(10, 5, 11, 0)]
    [InlineData(10, 4, 10, 4)] // Not even one
    public void ChurchHealsForGold(int hp, int gold, int hpAfter, int goldAfter)
    {
        var after = AfterPhase(Unit(0, Player, Church) with { Hp = hp, Gold = gold });

        Assert.Equal((hpAfter, goldAfter), (after.Hp, after.Gold));
    }

    [Theory]
    [InlineData(10, 1000, 17, 965)] // 40 / 5 is 8, but the original rounds twice
    [InlineData(38, 1000, 40, 965)] // It pays for more than it needs
    [InlineData(10, 12, 12, 2)]
    [InlineData(10, 4, 10, 4)]
    public void GuardingACastleHealsAFifth(int hp, int gold, int hpAfter, int goldAfter)
    {
        var after = AfterPhase(Unit(0, Player, Castle) with { Hp = hp, Gold = gold });

        Assert.Equal((hpAfter, goldAfter), (after.Hp, after.Gold));
    }

    [Fact]
    public void OtherArmiesHealForFree()
    {
        // The castle is the player's, their ally.
        var state = Battle(Unit(0, Nameless, Church) with { Hp = 10 }, Unit(1, Nameless, Castle) with { Hp = 10 });

        var result = Runner().Execute(state.WithPhase(turn: 1, army: Foes), new EndPhaseOrder());

        Assert.Equal(
            [
                new PhaseStarted(Nameless, IsAnnounced: false),
                new UnitHealed(0, 10, 40, HealingSource.Church, GoldPaid: 0),
                new UnitHealed(1, 10, 17, HealingSource.GuardedCastle, GoldPaid: 0),
            ],
            result.Events);
    }

    [Theory]
    [InlineData(Allegiance.Enemy, 10)]
    [InlineData(Allegiance.Neutral, 10)]
    [InlineData(Allegiance.Allied, 17)]
    public void OnlyACastleOfItsSideHeals(Allegiance relation, int hpAfter)
    {
        ArmyData[] armies = [new("味方", null, [Allegiance.Own, relation]), new("城主", 0, [relation, Allegiance.Own])];
        var battle = Battle(Unit(0, Player, Castle) with { Hp = 10, Gold = 1000 });
        var state = new BattleState(battle.Map, armies, battle.Units, battle.Locations);

        Assert.Equal(hpAfter, Runner().Begin(state).State.Unit(0).Hp);
    }

    [Fact]
    public void CastleHealsTheSideThatTookIt()
    {
        var state = Battle(Unit(0, Foes, Castle) with { Hp = 10 }).WithPhase(turn: 1, army: Player);

        Assert.Equal(10, Runner().Execute(state, new EndPhaseOrder()).State.Unit(0).Hp);

        var taken = Runner().Execute(state.WithCastleOwner(castle: 0, Foes), new EndPhaseOrder()).State;

        Assert.Equal(17, taken.Unit(0).Hp);
        Assert.Equal(Foes, taken.CastleOwners[0]);
    }

    [Fact]
    public void CastleWithoutAnOwnerDoesNotHeal()
    {
        var battle = Battle(Unit(0, Player, Castle) with { Hp = 10, Gold = 1000 });
        var state = new BattleState(
            battle.Map, [new("味方", null, [Allegiance.Own])], battle.Units, battle.Locations);

        Assert.Equal(10, Runner().Begin(state).State.Unit(0).Hp);
    }

    [Fact]
    public void StatusesEndFromTheLastArmyToTheFirst()
    {
        var state = Battle(
            Asleep(0, Player, Field), Asleep(1, Foes, new Tile(1, 3)), Asleep(2, Player, new Tile(3, 3)),
            Asleep(3, Nameless, new Tile(2, 2)), Asleep(4, Foes, new Tile(4, 2)));

        var result = Runner().Begin(state);

        Assert.Equal([3, 1, 4, 0, 2], result.Events.OfType<StatusEnded>().Select(ended => ended.UnitId));
        Assert.Equal([0, 1, 2, 3, 4], result.State.Units.Select(unit => unit.Id));

        static BattleUnit Asleep(int id, int army, Tile tile) =>
            Unit(id, army, tile) with { Status = UnitStatus.Sleep, StatusTurnsLeft = 1 };
    }

    [Fact]
    public void NoHealingIsAbove80()
    {
        var unit = Unit(0, Foes, Church);
        var strong = unit with
        {
            PersonalStats = null,
            Class = unit.Class with { BaseStats = TestData.All(120), Growths = TestData.Zero },
            Hp = 10,
        };

        var after = Runner().Execute(Battle(strong).WithPhase(turn: 1, army: Player), new EndPhaseOrder()).State.Unit(0);

        Assert.Equal(90, after.Hp);
    }

    [Fact]
    public void FirstSourceItCanPayIsTheOnlyOne()
    {
        var both = WithSkill(WithSkill(Unit() with { Hp = 10, Gold = 1000 }, Skill.Recover), Skill.Renewal);
        var renewal = WithSkill(Unit() with { Hp = 10, Gold = 1000 }, Skill.Renewal);

        Assert.Equal(HealingSource.Church, SourceOf(both with { Position = Church }));
        Assert.Equal(HealingSource.Recover, SourceOf(both with { Position = Church, Gold = 4 }));
        Assert.Equal(HealingSource.Recover, SourceOf(both with { Position = Castle }));
        Assert.Equal(HealingSource.GuardedCastle, SourceOf(renewal with { Position = Castle }));
        Assert.Equal(HealingSource.Renewal, SourceOf(renewal with { Position = Castle, Gold = 4 }));

        static HealingSource SourceOf(BattleUnit unit) =>
            Assert.Single(Runner(luck: [0]).Begin(Battle(unit)).Events.OfType<UnitHealed>()).Source;
    }

    [Theory]
    [InlineData(0, 15)]
    [InlineData(16, 15)]
    [InlineData(17, 16)]
    [InlineData(83, 19)]
    [InlineData(84, 20)]
    [InlineData(99, 20)]
    public void RenewalHealsFrom5To10(int luck, int hpAfter)
    {
        var unit = WithSkill(Unit() with { Hp = 10 }, Skill.Renewal);

        Assert.Equal(hpAfter, Runner(luck: [luck]).Begin(Battle(unit)).State.Unit(0).Hp);
    }

    [Fact]
    public void SkillsAlsoComeFromWhatItCarries()
    {
        var hurt = Unit() with { Hp = 10 };
        var ring = TestData.Ring(statBonusId: 0) with { Skills = [Skill.Recover] };
        var sword = TestData.Weapon() with { Skills = [Skill.Recover] };
        var armed = hurt with { Inventory = [new InventoryItem(TestData.Weapon(), 1), new InventoryItem(sword, 1)] };

        Assert.Equal(40, AfterPhase(hurt with { Inventory = [new InventoryItem(ring, null)] }).Hp);
        Assert.Equal(40, AfterPhase(armed with { EquippedSlot = 1 }).Hp);
        Assert.Equal(10, AfterPhase(armed with { EquippedSlot = 0 }).Hp);
        Assert.Equal(10, AfterPhase(armed).Hp);
    }

    [Fact]
    public void SkillsAlsoComeFromTheClass()
    {
        var unit = Unit();

        Assert.False(UnitSkills.Has(unit, Skill.Canto));
        Assert.True(UnitSkills.Has(unit with { Class = unit.Class with { Skills = [Skill.Canto] } }, Skill.Canto));
    }

    [Theory]
    [InlineData(UnitStatus.Silence)]
    [InlineData(UnitStatus.Sleep)]
    [InlineData(UnitStatus.Berserk)]
    public void StatusEndsAtTheStartOfATurnAndDoesNotStopHealing(UnitStatus status)
    {
        var unit = Unit(0, Player, Castle) with { Hp = 10, Gold = 1000, Status = status, StatusTurnsLeft = 2 };
        var runner = Runner();

        var first = runner.Begin(Battle(unit));

        Assert.Equal((status, 1, 17), Condition(first.State.Unit(0)));

        var second = NextTurn(runner, first.State);

        Assert.Equal((UnitStatus.Healthy, 0, 24), Condition(second.State.Unit(0)));
        Assert.Equal(new StatusEnded(0, status, GoldEarned: 0), second.Events[1]);
    }

    [Fact]
    public void StatusWithoutTurnsDoesNotEnd()
    {
        var unit = Unit() with { Status = UnitStatus.Sleep };

        Assert.Equal((UnitStatus.Sleep, 0, 40), Condition(AfterPhase(unit)));
    }

    [Theory]
    [InlineData(1, 10, UnitStatus.Healthy)] // It ends with the turn, without the reward
    [InlineData(2, 40, UnitStatus.Healthy)] // It ends with the phase
    [InlineData(3, 10, UnitStatus.Cured)]
    public void CuredCountsDownTwiceAndRecoversOnlyInItsPhase(int turnsLeft, int hpAfter, UnitStatus statusAfter)
    {
        var after = AfterPhase(Unit() with { Hp = 10, Status = UnitStatus.Cured, StatusTurnsLeft = turnsLeft });

        Assert.Equal((hpAfter, statusAfter), (after.Hp, after.Status));
    }

    [Theory]
    [InlineData(1, 500, 500)]
    [InlineData(2, 500, 3500)]
    [InlineData(2, 48000, 50000)]
    [InlineData(3, 500, 500)]
    public void FreelancerIsPaidOnlyInItsPhase(int turnsLeft, int gold, int goldAfter)
    {
        var after = AfterPhase(
            Unit(0, Player, Church) with { Gold = gold, Status = UnitStatus.Freelancer, StatusTurnsLeft = turnsLeft });

        Assert.Equal(goldAfter, after.Gold);
    }

    [Fact]
    public void MiracleEndsWithTheTurn()
    {
        var runner = Runner();
        var state = Started(Unit() with { IsMiracleReady = true });

        Assert.True(runner.Execute(state, new EndPhaseOrder()).State.Unit(0).IsMiracleReady);
        Assert.False(NextTurn(runner, state).State.Unit(0).IsMiracleReady);
    }

    [Fact]
    public void CaptiveDoesNotHeal() => Assert.Equal(
        10, AfterPhase(Unit(0, Player, Church) with { Hp = 10, Gold = 1000, Status = UnitStatus.Captive }).Hp);

    private static readonly CharacterData SharedCharacter = TestData.Character() with { Skills = [Skill.Renewal] };
    private static readonly BattleUnit SharedUnit = Unit();

    private static (UnitStatus Status, int TurnsLeft, int Hp) Condition(BattleUnit unit) =>
        (unit.Status, unit.StatusTurnsLeft, unit.Hp);

    private static BattleUnit AfterPhase(BattleUnit unit) => Runner().Begin(Battle(unit)).State.Unit(0);

    private static OrderResult NextTurn(BattleRunner runner, BattleState state)
    {
        for (var i = 1; i < Armies.Length; i++)
        {
            state = runner.Execute(state, new EndPhaseOrder()).State;
        }

        return runner.Execute(state, new EndPhaseOrder());
    }

    private static BattleRunner Runner(params int[] luck) =>
        new(TestData.Combat, TestData.Terrain, TestData.HolyBlood, [], new FixedNumbers(luck));

    private static BattleUnit Unit(int id = 0, int army = Player, Tile? position = null) => TestData.Unit(id) with
    {
        Army = army,
        Position = position ?? Field,
        PersonalStats = TestData.All(1) with { Hp = 40 },
        Hp = 40,
    };

    private static BattleUnit WithSkill(BattleUnit unit, Skill skill) =>
        unit with { Character = unit.Character with { Skills = [.. unit.Character.Skills, skill] } };

    [Fact]
    public void RaidTakesGoldUntilTheVillageIsDestroyed()
    {
        var state = Battle(Unit(1, Foes, Field)).WithPhase(turn: 1, army: Foes).WithGoldLeft(Village.Id, 700);
        var raid = new RaidOrder(1, new Tile(Village.X, Village.Y));

        var first = Runner().Execute(state, raid);

        Assert.Equal([new VillageRaided(1, Village.Id, GoldLost: 500, GoldLeft: 200), new ActionEnded(1)], first.Events.Skip(1));
        Assert.Empty(first.State.DestroyedLocations);

        var second = Runner().Execute(first.State.With(first.State.Unit(1) with { HasActed = false }), raid);

        Assert.Equal(
            [new VillageRaided(1, Village.Id, GoldLost: 200, GoldLeft: 0), new LocationDestroyed(Village.Id), new ActionEnded(1)],
            second.Events);
        Assert.Equal([Village.Id], second.State.DestroyedLocations);
        var third = second.State.With(second.State.Unit(1) with { HasActed = false });
        Assert.Contains("no village", Assert.Throws<InvalidOrderException>(() => Runner().Execute(third, raid)).Message);
    }

    [Fact]
    public void EachRaidAndTheLossOfACastleChangeTheMap()
    {
        const int Ruins = 19;
        // The tile 1 is plains and the tile 2, ruins.
        var terrains = new int[MapData.TileCount];
        (terrains[1], terrains[2]) = (Plains, Ruins);
        var tiles = Enumerable.Range(0, 5).Select(_ => Enumerable.Repeat(1, 7).ToArray()).ToArray();
        var map = BattleMap.From(new MapData(7, 5, tiles, tiles, terrains, new TileAnimation(1, 1, [])));
        TileChange first = new(0, 2, [[2, null]]), last = new(0, 2, [[2, 2]]), castle = new(4, 0, [[2]]);
        var state = new BattleState(
            map,
            [Armies[0] with { HomeCastle = null }, .. Armies[1..]],
            [Unit(1, Foes, new Tile(4, 3))],
            [
                Village with { Gold = 1000, Damage = [first, last] },
                new LocationData(0, LocationKind.Castle, "城", Castle.X, Castle.Y, Damage: [castle]),
            ]).WithCastleOwner(0, Player).WithPhase(1, Foes);
        var raid = new RaidOrder(1, new Tile(Village.X, Village.Y));

        var result = Runner().Execute(state, raid);
        Assert.Contains(new MapChanged(first), result.Events);
        Assert.Equal((Ruins, Plains), TerrainsOf(result.State));

        result = Runner().Execute(Rested(result.State), raid);
        Assert.Contains(new MapChanged(last), result.Events);
        Assert.Equal((Ruins, Ruins), TerrainsOf(result.State));

        result = Runner().Execute(Rested(result.State), new SeizeOrder(1, Gate));
        Assert.Contains(new MapChanged(castle), result.Events);
        Assert.Equal(Ruins, result.State.Map.TerrainAt(new Tile(4, 0)));

        static BattleState Rested(BattleState state) => state.With(state.Unit(1) with { HasActed = false });
        static (int, int) TerrainsOf(BattleState state) =>
            (state.Map.TerrainAt(new Tile(0, 2)), state.Map.TerrainAt(new Tile(1, 2)));
    }

    [Fact]
    public void PlayersUnitsDoNotRaid()
    {
        var error = Assert.Throws<InvalidOrderException>(
            () => Runner().Execute(Started(Unit()), new RaidOrder(0, new Tile(Village.X, Village.Y))));

        Assert.Contains("do not raid", error.Message);
    }

    [Fact]
    public void ArmyTakesAnEmptyCastle()
    {
        var foe = Unit(1, Foes, new Tile(5, 2)) with { Position = new Tile(4, 3) };

        var result = Runner().Execute(Battle(foe).WithPhase(turn: 1, army: Foes), new SeizeOrder(1, Gate));

        Assert.Equal([new CastleTaken(1, 0, Foes), new ActionEnded(1), new BattleEnded(BattleOutcome.Lost)], result.Events.Skip(1));
        Assert.Equal((Foes, Gate), (result.State.CastleOwners[0], result.State.Unit(1).Position));
        // It is the player's home, whose loss ends the game.
        Assert.Empty(result.State.DestroyedLocations);
        Assert.Equal(BattleOutcome.Lost, result.State.Outcome);
        var error = Assert.Throws<InvalidOrderException>(() => Runner().Execute(result.State, new EndPhaseOrder()));
        Assert.Contains("already ended", error.Message);
    }

    [Fact]
    public void PlayersOtherCastlesAreDestroyedWhenTheyAreTaken()
    {
        ArmyData[] armies = [Armies[0] with { HomeCastle = null }, .. Armies[1..]];
        var state = new BattleState(
            Battle().Map, armies, [Unit(1, Foes, new Tile(4, 3))], Battle().Locations).WithCastleOwner(0, Player).WithPhase(1, Foes);

        var result = Runner().Execute(state, new SeizeOrder(1, Gate));

        Assert.Contains(new LocationDestroyed(0), result.Events);
        Assert.Equal([0], result.State.DestroyedLocations);
    }

    [Fact]
    public void CastleWithAGuardCannotBeTaken()
    {
        var state = Battle(Unit(0, Player, Castle), Unit(1, Foes, new Tile(4, 3))).WithPhase(turn: 1, army: Foes);

        var error = Assert.Throws<InvalidOrderException>(() => Runner().Execute(state, new SeizeOrder(1, Gate)));

        Assert.Contains("without a guard", error.Message);
    }

    [Fact]
    public void PlayerCannotTakeCastlesYet() => Assert.Contains(
        "DAN-69",
        Assert.Throws<NotSupportedException>(
            () => Runner().Execute(Started(Unit()), new SeizeOrder(0, new Tile(2, 1)))).Message);

    private static BattleState Started(params BattleUnit[] units) => Battle(units).WithPhase(turn: 1, army: Player);

    /// <summary>All plains, but for a church and the castle of the player's army.</summary>
    private static BattleState Battle(params BattleUnit[] units)
    {
        var terrain = Enumerable.Range(0, 5).Select(_ => Enumerable.Repeat(Plains, 7).ToArray()).ToArray();
        terrain[Church.Y][Church.X] = ChurchTerrain;
        terrain[Castle.Y][Castle.X] = CastleTerrain;
        return new BattleState(
            new BattleMap(terrain),
            Armies,
            units,
            [new LocationData(0, LocationKind.Castle, "城", Castle.X, Castle.Y), Village]);
    }
}
