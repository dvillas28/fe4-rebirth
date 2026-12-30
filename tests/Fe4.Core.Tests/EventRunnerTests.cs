using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;

namespace Fe4.Core.Tests;

/// <summary>Runs events written by hand, through the orders of a battle.</summary>
public sealed class EventRunnerTests
{
    private const int Player = 0;
    private const int Foes = 1;
    private const int Friends = 2;

    // Characters. Each unit of these tests has the same number as its character unless it arrives.
    private const int Hero = 1;
    private const int Knight = 2;
    private const int Lady = 3;
    private const int Brigand = 4;
    private const int Guest = 5;

    private const int HomeCastle = 0;
    private const int FoesCastle = 1;
    private const int Outpost = 2;
    private const int Ring = 50;

    private const int Plain = 1;
    private const int Bridge = 2;
    private const int Wall = 20;

    private static readonly Tile HeroTile = new(2, 5);
    private static readonly Tile FoeTile = new(3, 5);

    private static readonly ArmyData[] Armies =
    [
        new("味方", HomeCastle, [Allegiance.Own, Allegiance.Enemy, Allegiance.Allied]),
        new("敵", FoesCastle, [Allegiance.Enemy, Allegiance.Own, Allegiance.Enemy]),
        new("友", null, [Allegiance.Allied, Allegiance.Enemy, Allegiance.Own]),
    ];

    private static readonly LocationData[] Locations =
    [
        new(HomeCastle, LocationKind.Castle, "城", 2, 1),
        new(FoesCastle, LocationKind.Castle, "城", 6, 1),
        new(Outpost, LocationKind.Castle, "城", 10, 1),
    ];

    private static readonly Stats Sturdy = TestData.All(1) with { Hp = 20 };
    private static readonly WeaponData Blade = TestData.Weapon().Weapon! with { Might = 5, Accuracy = 90 };
    private static readonly ItemData Sword = TestData.Weapon(id: 0) with { Weapon = Blade };
    private static readonly ItemData RingItem = TestData.Ring(statBonusId: 0, id: Ring);

    private static readonly GameData Data = new(
        [
            TestData.Character(Hero) with { PersonalStats = Sturdy, GenerationId = 1, ItemIds = [0] },
            TestData.Character(Knight) with { PersonalStats = Sturdy, DestinedLoverId = Lady, ItemIds = [0] },
            TestData.Character(Lady) with { PersonalStats = Sturdy, DestinedLoverId = Knight },
            TestData.Character(Brigand, CharacterKind.Enemy) with { ItemIds = [0] },
            TestData.Character(Guest) with { PersonalStats = Sturdy, ItemIds = [0] },
        ],
        [TestData.Class((WeaponType.Sword, WeaponRank.A))],
        [Sword, RingItem]);

    private static readonly BattleSetup Setup = new(Data, TestData.HolyBlood);

    /// <summary>A strike that hits, without a critical one.</summary>
    private static readonly int[] Hit = [0, 99];

    [Fact]
    public void ChapterOpensBeforeTheFirstTurn()
    {
        var script = Script() with { Opening = [new RememberForever(9), new PlaceCamera(1, 2), new Speak(3)] };

        var result = Runner(script).Begin(Battle(Units()));

        Assert.Equal(
            [
                .. Event(new SceneShown(new PlaceCamera(1, 2)), new SceneShown(new Speak(3))),
                new TurnStarted(1), new PhaseStarted(Player, true),
            ],
            result.Events);
        Assert.Equal([9], result.State.LastingEvents);
    }

    [Fact]
    public void PhaseSetsOffItsEventsBeforeAnyoneIsHealed()
    {
        var hurt = Unit(Guest, Foes, new Tile(6, 1)) with { Hp = 1 };
        var script = Script(On(new PhaseBegan(1, Foes), new Pause(7), new Leave(Brigand)));

        var result = EndPhase(Runner(script), Started([.. Units(), hurt]));

        Assert.Equal(
            [
                typeof(PhaseStarted), typeof(ChapterEventStarted), typeof(SceneShown), typeof(UnitLeft), typeof(ChapterEventEnded),
                typeof(UnitHealed),
            ],
            result.Events.Select(happened => happened.GetType()));
        Assert.Null(result.State.UnitAt(FoeTile));
    }

    [Fact]
    public void PhaseOfAnArmyWithoutUnitsAlsoSetsOffItsEvents()
    {
        var runner = Runner(Script(On(new PhaseBegan(null, Friends), new Remember(3))));

        var foes = EndPhase(runner, Started(Units())).State;
        Assert.Empty(foes.PastEvents);

        Assert.Equal([3], EndPhase(runner, foes).State.PastEvents);
    }

    [Fact]
    public void TurnIsPartOfTheCondition()
    {
        var runner = Runner(Script(On(new PhaseBegan(2, Foes), new Remember(3))));

        var first = EndPhase(runner, Started(Units())).State;
        var second = EndPhase(runner, Started(Units()).WithPhase(2, Player)).State;

        Assert.Empty(first.PastEvents);
        Assert.Equal([3], second.PastEvents);
    }

    [Fact]
    public void EventThatHappensOnceDoesNotComeBack()
    {
        var script = Script(On(new PhaseBegan(null, Foes), new Pause(1)) with { Once = 9 });

        var first = EndPhase(Runner(script), Started(Units()));
        var second = EndPhase(Runner(script), first.State.WithPhase(2, Player));

        Assert.Single(first.Events.OfType<SceneShown>());
        Assert.Contains(9, first.State.PastEvents);
        Assert.Empty(second.Events.OfType<SceneShown>());
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(true, true, true)]
    [InlineData(false, true, false)]
    public void EveryConditionMustHold(bool first, bool second, bool runs)
    {
        EventCheck[] checks = [new(1, Happened: true), new(2, Happened: false)];
        var state = Started(Units());
        state = first ? state.WithPastEvent(1) : state;
        state = second ? state : state.WithPastEvent(2);

        var result = EndPhase(Runner(Script(On(new PhaseBegan(null, Foes), new Pause(1)) with { If = checks })), state);

        Assert.Equal(runs, result.Events.OfType<SceneShown>().Any());
    }

    [Fact]
    public void OnlyTheFirstRuleOfAnActionRuns()
    {
        var script = Script(
            On(new CharactersFought(Player, Hero, null, Brigand), new Remember(1)),
            On(new CharactersFought(Player, null, null, Brigand), new Remember(2)),
            new EventRule(null, null, [new EventCheck(1, true), new EventCheck(3, false)], [new Remember(3)]));

        var state = Attack(script, Units(), Hit, foeHp: 30).State;

        Assert.Equal([1, 3], state.PastEvents.Order());
    }

    [Fact]
    public void SeveralRulesOfAPhaseRun()
    {
        var script = Script(On(new PhaseBegan(1, Foes), new Remember(1)), On(new PhaseBegan(null, Foes), new Remember(2)));

        Assert.Equal([1, 2], EndPhase(Runner(script), Started(Units())).State.PastEvents.Order());
    }

    [Fact]
    public void WordsOfAFightGoWithIt()
    {
        var script = Script(
            On(new CharactersFought(Player, null, null, Brigand), new Speak(1, FightMoment.Start)),
            On(new CharacterFell(Brigand, null), new Speak(2, FightMoment.Death)),
            On(new CharacterLost(Brigand, Foes), new Speak(3)));

        var events = Attack(script, Units(), Hit, foeHp: 1).Events;

        Assert.Equal(
            [
                .. Event(new SceneShown(new Speak(1, FightMoment.Start))),
                null,
                .. Event(new SceneShown(new Speak(2, FightMoment.Death))),
                new UnitDefeated(Brigand, Hero, Defeat.Died),
                .. Event(new SceneShown(new Speak(3))),
                new ActionEnded(Hero),
            ],
            events.Where(happened => happened is not (ExperienceGained or LevelGained or Struck))
                .Select(happened => happened is FightStarted ? null : happened));
    }

    [Fact]
    public void FallInASceneCountsAsOne()
    {
        var fight = new StageFight(Brigand, Hero, 1, 1, Dialogue: 1, DeathDialogue: 2);
        var script = Script(
            On(new PhaseBegan(1, Foes), fight), On(new CharacterFell(Hero, null), new Speak(2, FightMoment.Death)) with { Once = 20 });

        var result = EndPhase(Runner(script), Started(Units()));

        // The scene already has those words.
        Assert.Equal([new SceneShown(fight)], result.Events.OfType<SceneShown>());
        Assert.Equal([20], result.State.PastEvents);
        Assert.Equal(2, result.State.Units.Length);
    }

    [Fact]
    public void LosingSomeoneCanTakeOthersAway()
    {
        // The one who leaves is the one who fought beside, not the one who fell.
        BattleUnit[] units = [Unit(Hero, Player, new Tile(8, 5)), Unit(Knight, Player, HeroTile) with { Hp = 1 }, Unit(Lady, Player, new Tile(2, 4)), Foe];
        var script = Script(On(new CharacterLost(Knight, null), new Leave(Knight), new Leave(Lady), new RememberForever(56)));
        var attack = new AttackOrder(Brigand, FoeTile, 0, Knight);

        var result = Runner(script, Hit).Execute(Battle(units).WithPhase(1, Foes), attack);

        Assert.Equal([Hero, Brigand], result.State.Units.Select(unit => unit.Id));
        Assert.Contains(new UnitLeft(Lady), result.Events);
        Assert.DoesNotContain(new UnitLeft(Knight), result.Events);
        Assert.Equal([56], result.State.LastingEvents);
        Assert.Equal(BattleOutcome.Undecided, result.State.Outcome);
    }

    [Fact]
    public void WhoeverWonCanAlsoLeave()
    {
        var script = Script(On(new CharacterLost(Brigand, null), new Leave(Hero)));

        var result = Attack(script, Units(), Hit, foeHp: 1);

        Assert.Empty(result.State.Units);
        Assert.Equal(new UnitLeft(Hero), result.Events[^2]);
    }

    [Fact]
    public void BattleIsLostWithItsHero()
    {
        BattleUnit[] units = [Unit(Hero, Player, HeroTile) with { Hp = 1 }, Foe];
        var script = Script(On(new CharacterLost(Hero, null), new Pause(1)));

        var result = Runner(script, Hit).Execute(Battle(units).WithPhase(1, Foes), new AttackOrder(Brigand, FoeTile, 0, Hero));

        Assert.Equal(BattleOutcome.Lost, result.State.Outcome);
        Assert.Equal(new BattleEnded(BattleOutcome.Lost), result.Events[^1]);
        Assert.Empty(result.Events.OfType<SceneShown>());
    }

    [Fact]
    public void UnitsArriveOnTheirTiles()
    {
        var script = Script(On(new PhaseBegan(1, Foes), Arrival(Guest, Player, new Tile(5, 5)) with { IsLeader = true, Ai = 3 }));

        var result = EndPhase(Runner(script), Started(Units()));

        var guest = result.State.Unit(Brigand + 1);
        Assert.Equal((Guest, Player, new Tile(5, 5), true, 3), (guest.Character.Id, guest.Army, guest.Position, guest.IsLeader, guest.Ai));
        Assert.Equal((UnitStats.MaxHp(guest), 0), (guest.Hp, guest.EquippedSlot));
        Assert.Contains(new UnitArrived(guest, new ArrivalWalk(1, 6, Speed: 4, Color: 2)), result.Events);
    }

    [Fact]
    public void NobodyGetsTheNumberOfSomeoneWhoLeft()
    {
        var script = Script(On(new PhaseBegan(1, Foes), new Leave(Brigand), Arrival(Guest, Player, new Tile(5, 5))));

        var state = EndPhase(Runner(script), Started(Units())).State;

        Assert.Equal([Hero, Brigand + 1], state.Units.Select(unit => unit.Id));
    }

    [Fact]
    public void ArrivalsLookForTheNearestFreeTile()
    {
        var tile = new Tile(5, 5);
        var others = new[] { tile, tile with { Y = 4 } }.Select((position, i) => Unit(20 + i, Friends, position));
        var script = Script(On(new PhaseBegan(1, Foes), Arrival(Guest, Player, tile), Arrival(Guest, Player, tile), Arrival(Guest, Player, tile)));

        var state = EndPhase(Runner(script), Started([.. Units(), .. others])).State;

        // Up is taken, and then the original tries left, down and right.
        Assert.Equal([new(4, 5), new(5, 6), new(6, 5)], state.Units.Skip(4).Select(unit => unit.Position));
    }

    [Fact]
    public void WhoJustAppearsDoesNotLookForAnotherTile()
    {
        var script = Script(On(new PhaseBegan(1, Foes), new ArriveFromGroup(0, null)));
        var state = Started([.. Units(), Unit(20, Friends, new Tile(7, 5))]);

        Assert.Throws<InvalidOperationException>(() => EndPhase(Runner(script), state));
    }

    [Fact]
    public void ArrivalsDoNotEndUpInTheEdgeNorInWalls()
    {
        // In the corner, with walls to the right of it and below the tile above.
        var (corner, above) = (new Tile(1, 7), new Tile(1, 6));
        var script = Script(On(new PhaseBegan(1, Foes), Arrival(Guest, Player, corner)));
        var state = Battle([.. Units(), Unit(20, Friends, corner), Unit(21, Friends, above)], walls: [new(2, 7), new(2, 6)]);

        var after = EndPhase(Runner(script), state.WithPhase(1, Player)).State;

        Assert.Equal(new Tile(1, 5), after.Unit(22).Position);
    }

    [Fact]
    public void GroupKeepsItsOrderAlthoughItArrivesInAnother()
    {
        var script = Script(On(
            new PhaseBegan(1, Foes),
            new ArriveFromGroup(2, new ArrivalWalk(1, 1, 4, 4)),
            new ArriveFromGroup(0, null),
            new ArriveRestOfGroup()));

        var result = EndPhase(Runner(script), Started(Units()));

        Assert.Equal(
            [(5, new Tile(7, 5)), (6, new Tile(8, 5)), (7, new Tile(9, 5))],
            result.State.Units.Skip(2).Select(unit => (unit.Id, unit.Position)));
        Assert.Equal(
            [(7, (1, 1)), (5, null), (6, null)],
            result.Events.OfType<UnitArrived>().Select(
                arrival => (arrival.Unit.Id, arrival.Walk is { } walk ? (walk.FromX, walk.FromY) : ((int, int)?)null)));
        Assert.All(result.State.Units.Skip(2), unit => Assert.Equal(31, unit.Formation));
        Assert.Equal(8, result.State.NextUnitId);
    }

    [Fact]
    public void DestinedLoversLoveEachOtherWhenBothAreThere()
    {
        var script = Script(On(new PhaseBegan(1, Foes), Arrival(Knight, Player, new Tile(5, 5)), Arrival(Lady, Player, new Tile(6, 5))));

        var state = EndPhase(Runner(script), Started(Units())).State;

        Assert.Equal([null, null, Lady, Knight], state.Units.Select(unit => unit.LoverId));
    }

    [Fact]
    public void LoversInAnotherArmyDoNotCount()
    {
        var script = Script(On(new PhaseBegan(1, Foes), Arrival(Knight, Friends, new Tile(5, 5)), Arrival(Lady, Player, new Tile(6, 5))));

        Assert.All(EndPhase(Runner(script), Started(Units())).State.Units, unit => Assert.Null(unit.LoverId));
    }

    [Fact]
    public void MapChangesWithWhatHasHappened()
    {
        TileChange lowered = new(5, 6, [[Bridge]]), raised = new(5, 6, [[Plain]]);
        var script = Script(On(new PhaseBegan(1, Foes), new Remember(22), new ChangeMap()), On(new PhaseBegan(2, Foes), new Forget(22), new Remember(23), new ChangeMap()))
            with
        { MapChanges = [new(23, raised), new(22, lowered)] };

        var first = EndPhase(Runner(script), Started(Units()));
        Assert.Equal([new MapChanged(lowered)], first.Events.OfType<MapChanged>());
        Assert.Equal(Bridge, first.State.Map.TerrainAt(new Tile(5, 6)));

        var second = EndPhase(Runner(script), first.State.WithPhase(2, Player));
        Assert.Equal([new MapChanged(raised)], second.Events.OfType<MapChanged>());
        Assert.Equal(Plain, second.State.Map.TerrainAt(new Tile(5, 6)));
    }

    [Fact]
    public void BranchDependsOnWhatHasHappened()
    {
        var script = Script(On(new PhaseBegan(1, Foes), new IfHappened(1, [new Speak(10)], [new Speak(20)])));

        Assert.Equal([new Speak(20)], Shown(Started(Units())));
        Assert.Equal([new Speak(10)], Shown(Started(Units()).WithPastEvent(1)));

        IEnumerable<StageStep> Shown(BattleState state) =>
            EndPhase(Runner(script), state).Events.OfType<SceneShown>().Select(scene => scene.Step);
    }

    [Fact]
    public void CastleCanChangeHandsWithoutAFight()
    {
        // Nobody has it as its home, so nobody leaves.
        var script = Script(On(new PhaseBegan(1, Foes), new GiveCastle(Foes, Outpost), new GuardCastle(Brigand, Outpost)));

        var result = EndPhase(Runner(script), Started(Units()));

        Assert.Equal(Foes, result.State.CastleOwners[Outpost]);
        Assert.Equal((new Tile(10, 1), true), (result.State.Unit(Brigand).Position, result.State.Unit(Brigand).HasActed));
        Assert.Equal(
            Event(new CastleTaken(null, Outpost, Foes), new UnitPlaced(Brigand, new Tile(10, 1))), result.Events.Skip(1));
    }

    [Fact]
    public void ArmyThatLosesItsHomeLeaves()
    {
        var script = Script(On(new PhaseBegan(1, Foes), new GiveCastle(Friends, FoesCastle)));

        var result = EndPhase(Runner(script), Started(Units()));

        Assert.Equal([Hero], result.State.Units.Select(unit => unit.Id));
        Assert.Contains(new UnitLeft(Brigand), result.Events);
        Assert.Equal(BattleOutcome.Undecided, result.State.Outcome);
    }

    [Fact]
    public void TakingACastleSetsOffItsEvents()
    {
        var script = Script(On(new CastleSeized(Friends, FoesCastle), new Speak(1)) with { Once = 0 });
        var state = Battle([.. Units(), Unit(Guest, Friends, new Tile(6, 4))]).WithPhase(1, Friends);

        var result = Runner(script).Execute(state, new SeizeOrder(Guest, new Tile(6, 3)));

        Assert.Equal(
            [
                new CastleTaken(Guest, FoesCastle, Friends), new UnitLeft(Brigand), new ActionEnded(Guest),
                .. Event(new SceneShown(new Speak(1))),
            ],
            result.Events.Skip(1));
        Assert.Equal([0], result.State.PastEvents);
    }

    [Fact]
    public void ChapterEndsWithTheLastEvent()
    {
        var script = Script(On(new PhaseBegan(1, Foes), new EndChapter(), new Speak(1)));

        var result = EndPhase(Runner(script), Started(Units()));

        Assert.Equal(BattleOutcome.Won, result.State.Outcome);
        Assert.Equal([.. Event(new SceneShown(new Speak(1))), new BattleEnded(BattleOutcome.Won)], result.Events.TakeLast(4));
        var error = Assert.Throws<InvalidOrderException>(() => EndPhase(Runner(script), result.State));
        Assert.Contains("already ended", error.Message);
    }

    [Theory]
    [InlineData(0, 100)]
    [InlineData(1, 100)]
    [InlineData(2, 1100)]
    [InlineData(3, 2100)]
    public void CastlesPayFromTheThirdOn(int others, int gold)
    {
        // The home is one more. The friends' castles also count.
        var script = Script(On(new PhaseBegan(1, Foes), new PayForCastles()));
        LocationData[] places = [.. Locations, new(3, LocationKind.Castle, "城", 13, 1)];
        var state = new BattleState(
            Battle(Units()).Map, Armies, [Units()[0] with { Gold = 100 }, Units()[1] with { Gold = 7 }], places);
        for (var i = 1; i <= others; i++)
        {
            state = state.WithCastleOwner(i, i % 2 == 0 ? Friends : Player);
        }

        var after = EndPhase(Runner(script), state.WithPhase(1, Player)).State;

        Assert.Equal((gold, 7), (after.Unit(Hero).Gold, after.Unit(Brigand).Gold));
    }

    [Fact]
    public void NobodyCarriesMoreGoldThanTheLimit()
    {
        var script = Script(On(new PhaseBegan(1, Foes), new PayForCastles()));
        var state = Started([Units()[0] with { Gold = 49500 }, Foe])
            .WithCastleOwner(FoesCastle, Player).WithCastleOwner(Outpost, Player);

        Assert.Equal(50000, EndPhase(Runner(script), state).State.Unit(Hero).Gold);
    }

    [Fact]
    public void GiftsGoToWhoTheEventSays()
    {
        var script = Script(
            On(new PhaseBegan(1, Foes), new GiveItem(Hero, 0, 7), new GiveItem(null, Ring, 7), new GiveItem(Guest, Ring, 7)));
        var unarmed = Unit(Hero, Player, HeroTile) with { Inventory = [], EquippedSlot = null };

        var result = EndPhase(Runner(script), Started([unarmed, Foe]));

        // Nobody set it off, and the guest is not there.
        Assert.Equal([new ItemObtained(Hero, Sword)], result.Events.OfType<ItemObtained>());
        var hero = result.State.Unit(Hero);
        Assert.Equal((new InventoryItem(Sword, 50, Number: 7), 0), (Assert.Single(hero.Inventory), hero.EquippedSlot));
    }

    [Fact]
    public void GiftsGoToWhoSetTheEventOff()
    {
        var script = Script(
            On(new CharacterLost(Brigand, null), new GiveItem(null, Ring, 7)),
            On(new CharactersTalked(null, Guest), new GiveItem(null, Ring, 7)));
        var talkers = Started([.. Units(), Unit(Guest, Player, new Tile(2, 6))]);
        talkers = talkers.With(talkers.Unit(Hero) with { TalkTargetId = Guest });

        var result = Runner(script).Execute(talkers, new TalkOrder(Hero, HeroTile, Guest));

        Assert.Equal([new ActionEnded(Hero), .. Event(new ItemObtained(Hero, RingItem))], result.Events);
    }

    [Fact]
    public void CharacterCanTalkOnceWithWhomItWants()
    {
        var script = Script(
            On(new PhaseBegan(1, Friends), new WantToTalk(Guest, Hero)), On(new CharactersTalked(Guest, Hero), new Speak(5)));
        var runner = Runner(script);
        BattleUnit[] units = [.. Units(), Unit(Guest, Player, new Tile(2, 6))];
        var talk = new TalkOrder(Guest, new Tile(2, 6), Hero);

        Assert.Contains(
            "nothing to say", Assert.Throws<InvalidOrderException>(() => runner.Execute(Started(units), talk)).Message);

        var willing = EndPhase(runner, Battle(units).WithPhase(1, Foes)).State.WithPhase(2, Player);
        Assert.Equal(Hero, willing.Unit(Guest).TalkTargetId);
        // Only the one who wants to can start it.
        Assert.Throws<InvalidOrderException>(() => runner.Execute(willing, new TalkOrder(Hero, HeroTile, Guest)));

        var result = runner.Execute(willing, talk);
        Assert.Equal([new ActionEnded(Guest), .. Event(new SceneShown(new Speak(5)))], result.Events);
        Assert.Equal((true, null), (result.State.Unit(Guest).HasActed, result.State.Unit(Guest).TalkTargetId));
    }

    [Fact]
    public void ChapterCanAlsoSayWhoTalks()
    {
        var script = Script(On(new CharactersTalked(Hero, Brigand), new Leave(Brigand)) with { Once = 19 })
            with
        { Talks = [new TalkPair(19, Hero, Brigand)] };
        var runner = Runner(script);

        var talked = runner.Execute(Started(Units()), new TalkOrder(Hero, HeroTile, Brigand)).State;

        Assert.Equal([Hero], talked.Units.Select(unit => unit.Id));
        Assert.Throws<InvalidOrderException>(
            () => runner.Execute(Started(Units()).WithPastEvent(19), new TalkOrder(Hero, HeroTile, Brigand)));
    }

    [Fact]
    public void OtherArmiesTalkWithoutBeingAsked()
    {
        var script = Script(On(new CharactersTalked(Brigand, Hero), new Leave(Brigand)));

        var result = Runner(script).Execute(Battle(Units()).WithPhase(1, Foes), new TalkOrder(Brigand, FoeTile, Hero));

        Assert.Equal([new ActionEnded(Brigand), .. Event(new UnitLeft(Brigand))], result.Events);
    }

    [Fact]
    public void TalkingNeedsToBeClose()
    {
        var guest = Unit(Guest, Player, new Tile(6, 6)) with { TalkTargetId = Hero };
        var guard = Unit(Hero, Player, new Tile(2, 1));
        var runner = Runner(Script());

        var error = Assert.Throws<InvalidOrderException>(
            () => runner.Execute(Started([.. Units(), guest]), new TalkOrder(Guest, new Tile(6, 6), Hero)));
        Assert.Contains("is not next to", error.Message);
        Assert.Contains(
            "no unit 99",
            Assert.Throws<InvalidOrderException>(
                () => runner.Execute(Started([.. Units(), guest]), new TalkOrder(Guest, new Tile(6, 6), 99))).Message);

        // Someone who guards a castle also hears whoever is at its gate, but here it is the player's own, where nobody stops.
        var ally = Unit(Guest, Friends, new Tile(2, 4));
        Assert.NotNull(runner.Execute(Battle([guard, ally]).WithPhase(1, Friends), new TalkOrder(Guest, new Tile(2, 3), Hero)));
    }

    [Fact]
    public void AnEventThatShowsNothingIsNotTold()
    {
        var script = Script(On(new PhaseBegan(1, Foes), new Remember(4)));

        var result = EndPhase(Runner(script), Started(Units()));

        Assert.Equal([4], result.State.PastEvents);
        Assert.DoesNotContain(result.Events, happened => happened is ChapterEventStarted or ChapterEventEnded);
    }

    [Fact]
    public void AnEventInsideAnotherIsPartOfIt()
    {
        var script = Script(
            On(new PhaseBegan(1, Foes), new StageFight(Brigand, Hero, 3, 5, 1, 2)),
            On(new CharacterFell(Hero, Brigand), new Speak(2), new Leave(Hero)));

        var events = EndPhase(Runner(script), Started([.. Units(), Unit(Knight, Player, new Tile(8, 8))])).Events;

        // The staged fight already has the words.
        Assert.Equal(
            Event(new SceneShown(new StageFight(Brigand, Hero, 3, 5, 1, 2)), new UnitLeft(Hero)),
            events.SkipWhile(happened => happened is not ChapterEventStarted).Take(4));
        Assert.Single(events.OfType<ChapterEventStarted>());
    }

    [Fact]
    public void WhoCanTalkIsWhomTheRulesLetTalk()
    {
        var script = new ChapterEvents([], [], [], [new TalkPair(19, Hero, Brigand)], []);
        var guest = Unit(Guest, Player, new Tile(2, 7)) with { TalkTargetId = Hero };
        var state = Started([.. Units(), guest]);
        var runner = Runner(script);
        var forecaster = new BattleForecaster(TestData.Combat, TestData.Terrain, TestData.HolyBlood, Data.Items);
        var offered = 0;
        foreach (var unit in state.Units.Where(unit => unit.Army == Player))
        {
            var choices = new UnitChoices(state, unit.Id, TestData.Terrain, TestData.HolyBlood, forecaster);
            for (var y = 0; y < state.Map.Height; y++)
            {
                for (var x = 0; x < state.Map.Width; x++)
                {
                    var targets = choices.TalkTargetsFrom(new Tile(x, y), EventsOf(script)).Select(target => target.Id).ToArray();
                    foreach (var other in state.Units.Where(other => other.Id != unit.Id))
                    {
                        var error = Record.Exception(() => runner.Execute(state, new TalkOrder(unit.Id, new Tile(x, y), other.Id)));
                        Assert.Equal(targets.Contains(other.Id), error is null);
                        offered += error is null ? 1 : 0;
                    }
                }
            }
        }

        Assert.True(offered > 2);
    }

    /// <summary>With each one next to every other, the rules take the conversations that are possible and no more.</summary>
    [Fact]
    public void PossibleTalksAreThoseThatTheRulesTake()
    {
        // The hero and the brigand can only start with each other from one side.
        var script = new ChapterEvents([], [], [], [new TalkPair(19, Hero, Brigand), new TalkPair(20, Knight, Hero)], []);
        BattleUnit[] units =
        [
            .. Units(), Unit(Knight, Player, new Tile(10, 7)), Unit(Lady, Friends, new Tile(12, 7)),
            Unit(Guest, Player, new Tile(6, 7)) with { TalkTargetId = Hero },
        ];
        var runner = Runner(script);
        foreach (var state in new[]
        {
            Started(units),
            Started(units).WithPastEvent(19),
            Started(units).WithPastEvent(20),
            // Who wants to talk only does it with the player's.
            Started([.. units.Select(unit => unit.Id == Guest ? unit with { TalkTargetId = Lady } : unit)]),
            Started([.. units.Select(unit => unit.Id == Guest ? unit with { Army = Foes } : unit)]),
            Started([.. units.Where(unit => unit.Id != Hero)]),
        })
        {
            var expected =
                from talker in state.Units
                where talker.Army == Player
                from listener in state.Units
                where listener.Id != talker.Id
                let near = Around(listener.Position).First(tile => state.UnitAt(tile) is null)
                let error = Record.Exception(() => runner.Execute(
                    state.With(talker with { Position = near }), new TalkOrder(talker.Id, near, listener.Id)))
                where error is null
                select (talker.Id, listener.Id);

            Assert.Equal(expected, PossibleTalks.Of(state, EventsOf(script)).Select(talk => (talk.TalkerId, talk.ListenerId)));
        }

        Assert.Equal(
            [new(Hero, Brigand, true), new(Knight, Hero, true), new(Guest, Hero, false)],
            PossibleTalks.Of(Started(units), EventsOf(script)));

        static IEnumerable<Tile> Around(Tile tile) =>
            [tile with { Y = tile.Y + 1 }, tile with { Y = tile.Y - 1 }, tile with { X = tile.X + 1 }, tile with { X = tile.X - 1 }];
    }

    [Fact]
    public void PossibleTalkEndsWithTheConversationOrWithEither()
    {
        var script = Script(On(new CharactersTalked(Hero, Brigand), new Speak(5)) with { Once = 19 })
            with
        { Talks = [new TalkPair(19, Hero, Brigand)] };
        var guest = Unit(Guest, Player, new Tile(2, 6)) with { TalkTargetId = Hero };
        var runner = Runner(script);
        var start = Started([.. Units(), guest]);

        var talked = runner.Execute(start, new TalkOrder(Guest, guest.Position, Hero)).State;
        Assert.Equal([new(Hero, Brigand, true)], Of(talked));
        Assert.Empty(Of(runner.Execute(talked, new TalkOrder(Hero, HeroTile, Brigand)).State));

        Assert.Equal([new(Guest, Hero, false)], Of(start.WithUnits(start.Units.Where(unit => unit.Id != Brigand))));
        Assert.Empty(Of(start.WithUnits(start.Units.Where(unit => unit.Id != Hero))));
        Assert.Empty(Of(start.WithOutcome(BattleOutcome.Won)));

        IEnumerable<PossibleTalk> Of(BattleState state) => PossibleTalks.Of(state, EventsOf(script));
    }

    /// <summary>What passes by itself does not end it. Being locked up does, until someone frees who is.</summary>
    [Fact]
    public void PossibleTalkWaitsForWhoCannotHaveItNow()
    {
        var guest = Unit(Guest, Player, new Tile(6, 7)) with { TalkTargetId = Hero };
        var hero = Unit(Hero, Player, HeroTile);
        foreach (var change in new Func<BattleUnit, BattleUnit>[]
        {
            unit => unit with { HasActed = true },
            unit => unit with { Status = UnitStatus.Sleep, StatusTurnsLeft = 2 },
            unit => unit with { InsideCastle = HomeCastle, Position = new Tile(2, 3) },
        })
        {
            Assert.Single(Of([hero, change(guest)]));
            Assert.Single(Of([change(hero), guest]));
        }

        foreach (var status in new[] { UnitStatus.Captive, UnitStatus.Healthy })
        {
            Assert.Empty(Of([hero, LockUp(guest, status)]));
            Assert.Empty(Of([LockUp(hero, status), guest]));
        }

        static BattleUnit LockUp(BattleUnit unit, UnitStatus status) =>
            unit with { InsideCastle = FoesCastle, Position = new Tile(6, 3), Status = status };

        static IEnumerable<PossibleTalk> Of(BattleUnit[] units) => PossibleTalks.Of(Started(units), EventsOf(Script()));
    }

    /// <summary>What an event of the chapter shows, with where it starts and ends.</summary>
    private static BattleEvent[] Event(params BattleEvent[] shown) => [new ChapterEventStarted(), .. shown, new ChapterEventEnded()];

    private static BattleUnit Foe => Unit(Brigand, Foes, FoeTile);

    private static BattleUnit[] Units() => [Unit(Hero, Player, HeroTile), Foe];

    private static EventRule On(Occurrence when, params EventStep[] steps) => new(when, Once: null, If: [], steps);

    private static Arrive Arrival(int character, int army, Tile tile) =>
        new(character, army, FromX: 1, FromY: 6, tile.X, tile.Y, Speed: 4, Color: 2, IsLeader: false, Ai: null);

    private static ChapterEvents Script(params EventRule[] rules) => new([], rules, [], [], []);

    private static BattleRunner Runner(ChapterEvents script, params int[] luck) => new(
        TestData.Combat, TestData.Terrain, TestData.HolyBlood, Data.Items, new FixedNumbers(luck), EventsOf(script));

    private static EventRunner EventsOf(ChapterEvents script)
    {
        var chapter = new ChapterData(
            15,
            9,
            Armies,
            Locations,
            [new(Hero, HeroTile.X, HeroTile.Y, Player, false, null, null)],
            [.. Enumerable.Range(7, 3).Select(x => new UnitPlacement(Brigand, x, 5, Foes, false, 1, null))]);
        script.Validate(chapter);
        return new EventRunner(script, chapter, Setup, TestData.Terrain, TestData.HolyBlood, Data.Items);
    }

    private static OrderResult EndPhase(BattleRunner runner, BattleState state) => runner.Execute(state, new EndPhaseOrder());

    private static OrderResult Attack(ChapterEvents script, BattleUnit[] units, int[] luck, int foeHp) => Runner(script, luck).Execute(
        Started([.. units.Select(unit => unit.Id == Brigand ? unit with { Hp = foeHp } : unit)]),
        new AttackOrder(Hero, HeroTile, 0, Brigand));

    private static BattleUnit Unit(int character, int army, Tile tile) =>
        Setup.Create(character, new UnitPlacement(Data.Characters.Any(row => row.Id == character) ? character : Guest, tile.X, tile.Y, army, false, null, null));

    private static BattleState Started(BattleUnit[] units) => Battle(units).WithPhase(turn: 1, army: Player);

    /// <summary>All plains, but for some walls. Each tile number has its own terrain.</summary>
    private static BattleState Battle(BattleUnit[] units, params Tile[] walls)
    {
        var tiles = Enumerable.Range(0, 9).Select(_ => Enumerable.Repeat(Plain, 15).ToArray()).ToArray();
        foreach (var wall in walls)
        {
            tiles[wall.Y][wall.X] = Wall;
        }

        int[] terrains = [.. Enumerable.Range(0, MapData.TileCount).Select(tile => tile % TerrainData.TerrainCount)];
        var areas = Enumerable.Range(0, 9).Select(_ => new int[15]).ToArray();
        var map = BattleMap.From(new MapData(15, 9, tiles, areas, terrains, new TileAnimation(1, 1, [])));
        return new BattleState(map, Armies, units, Locations);
    }
}
