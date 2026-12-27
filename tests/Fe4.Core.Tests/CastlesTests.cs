using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;
using Fe4.Core.Rules.Ai;

namespace Fe4.Core.Tests;

/// <summary>Units that take castles, go into them, guard them and visit villages.</summary>
public sealed class CastlesTests
{
    private const int Player = 0;
    private const int Foes = 1;
    private const int Friends = 2;

    private const int Home = 0;
    private const int FriendsCastle = 1;
    private const int FoesCastle = 2;
    private const int VillageId = 3;

    private const int KnightLord = 6;
    private const int JuniorLord = 44;

    private const int Plain = 1;
    private const int CastleTerrain = 9;
    private const int Wall = 20;

    private static readonly Tile HomeCastle = new(3, 1);
    private static readonly Tile HomeGate = new(3, 3);
    private static readonly Tile FriendsGate = new(7, 3);
    private static readonly Tile FoesGate = new(11, 3);
    private static readonly Tile Village = new(3, 6);
    private static readonly Tile NearHome = new(4, 4);
    private static readonly Tile NearFoes = new(10, 4);

    private static readonly TileChange Closed = new(2, 5, [[null, null], [null, 7]]);

    private static readonly ArmyData[] Armies =
    [
        new("味方", Home, [Allegiance.Own, Allegiance.Enemy, Allegiance.Allied]),
        new("敵", FoesCastle, [Allegiance.Enemy, Allegiance.Own, Allegiance.Enemy]),
        new("友", FriendsCastle, [Allegiance.Allied, Allegiance.Enemy, Allegiance.Own]),
    ];

    private static readonly LocationData[] Locations =
    [
        new(Home, LocationKind.Castle, "城", HomeCastle.X, HomeCastle.Y),
        new(FriendsCastle, LocationKind.Castle, "城", FriendsGate.X, 1),
        new(VillageId, LocationKind.Village, null, Village.X, Village.Y, 5000, Closed: Closed),
        new(FoesCastle, LocationKind.Castle, "城", FoesGate.X, 1),
    ];

    private static readonly ItemData Sword = TestData.Weapon(id: 0) with
    {
        Weapon = TestData.Weapon().Weapon! with { Might = 5, Accuracy = 90 },
    };

    private static readonly int[] Hit = [0, 99];

    [Theory]
    [InlineData(KnightLord)]
    [InlineData(JuniorLord)]
    public void LordTakesACastle(int lordClass)
    {
        var state = Started(Lord(0, NearFoes, lordClass), Unit(1, Foes, new Tile(8, 7)), Inside(Unit(2, Foes, FoesGate), FoesCastle));

        var result = Execute(state, new SeizeOrder(0, FoesGate));

        Assert.Equal(
            [new CastleTaken(0, FoesCastle, Player), new UnitLeft(1), new UnitLeft(2), new ActionEnded(0)],
            result.Events.Skip(1));
        Assert.Equal(Player, result.State.CastleOwners[FoesCastle]);
        // The gate of a castle that is not its home is like any other tile.
        Assert.Equal((FoesGate, true, false), Where(result.State.Unit(0)));
        Assert.Empty(result.State.UnitsInside);
    }

    [Fact]
    public void OnlyWhoCanTakesACastle()
    {
        AssertRejected("not a lord", Started(Unit(0, Player, NearFoes)), new SeizeOrder(0, FoesGate));
        AssertRejected("no enemy castle", Started(Lord(0, NearFoes)), new SeizeOrder(0, NearFoes));
        AssertRejected("no enemy castle", Started(Lord(0, new Tile(6, 4))), new SeizeOrder(0, FriendsGate));
        AssertRejected(
            "without a guard",
            Started(Lord(0, NearFoes), Unit(1, Foes, new Tile(FoesGate.X, 1))),
            new SeizeOrder(0, FoesGate));
    }

    [Fact]
    public void PrisonersOfATakenCastleGoHomeHealed()
    {
        var prisoner = Inside(Unit(1, Player, FoesGate), FoesCastle) with
        {
            Hp = 0,
            Status = UnitStatus.Captive,
        };
        var state = Started(Lord(0, NearFoes), prisoner, prisoner with { Id = 2, InsideCastle = FriendsCastle, Position = FriendsGate });
        AssertRejected("locked up", state, new WaitOrder(1, FoesGate));
        state = state.With(state.Unit(1) with { HasActed = true });

        var result = Execute(state, new SeizeOrder(0, FoesGate));

        Assert.Equal([1], result.Events.OfType<CaptiveFreed>().Select(freed => freed.UnitId));
        var free = result.State.Unit(1);
        Assert.Equal((Home, HomeGate, 40, UnitStatus.Healthy), (free.InsideCastle, free.Position, free.Hp, free.Status));
        Assert.Equal(UnitStatus.Captive, result.State.Unit(2).Status);
        // It can already go out.
        Assert.Equal((NearHome, true, false), Where(Execute(result.State, new WaitOrder(1, NearHome)).State.Unit(1)));
    }

    [Fact]
    public void WhoeverIsCapturedGoesToTheLastCastle()
    {
        var weak = Weak(Skill.PrisonerOfWar);
        var state = Battle(Unit(0, Foes, new Tile(5, 5)), weak, Unit(2, Player, new Tile(9, 7))).WithPhase(1, Foes);

        var result = Execute(state, new AttackOrder(0, new Tile(5, 5), 0, 1), Hit);

        Assert.Equal([0, 2], result.State.Units.Select(unit => unit.Id));
        var prisoner = Assert.Single(result.State.UnitsInside);
        Assert.Equal((FoesCastle, UnitStatus.Captive, 0, 0), (prisoner.InsideCastle, prisoner.Status, prisoner.StatusTurnsLeft, prisoner.Hp));
        // It does not heal there.
        var later = NextTurn(result.State);
        Assert.Equal((0, UnitStatus.Captive), (later.Unit(1).Hp, later.Unit(1).Status));
    }

    /// <summary>As in the original, the turns of the status that it had go on, and then it is not a prisoner to free.</summary>
    [Fact]
    public void PrisonerWhoseOldStatusEndsIsNotFreed()
    {
        var weak = Weak(Skill.PrisonerOfWar) with { Status = UnitStatus.Silence, StatusTurnsLeft = 2 };
        var state = Battle(Unit(0, Foes, new Tile(5, 5)), weak, Lord(2, NearFoes)).WithPhase(1, Foes);

        state = Execute(state, new AttackOrder(0, new Tile(5, 5), 0, 1), Hit).State;
        Assert.Equal((UnitStatus.Captive, 2), (state.Unit(1).Status, state.Unit(1).StatusTurnsLeft));
        state = NextTurn(state);
        Assert.Equal((UnitStatus.Captive, 1), (state.Unit(1).Status, state.Unit(1).StatusTurnsLeft));
        state = NextTurn(state);
        Assert.Equal((FoesCastle, UnitStatus.Healthy), (state.Unit(1).InsideCastle, state.Unit(1).Status));
        AssertRejected("locked up", state, new WaitOrder(1, FoesGate));
        Assert.False(UnitChoices.CanAct(state, state.Unit(1)));

        var result = Execute(state, new SeizeOrder(2, FoesGate));

        Assert.DoesNotContain(result.Events, happened => happened is CaptiveFreed);
        Assert.Equal(FoesCastle, result.State.Unit(1).InsideCastle);
    }

    [Fact]
    public void EventsKnowOfEachPrisonerBeforeTheCastle()
    {
        var prisoner = Inside(Unit(1, Player, FoesGate), FoesCastle) with { Hp = 0, Status = UnitStatus.Captive };
        var state = Started(Lord(0, NearFoes), prisoner);
        var script = new ChapterEvents(
            [],
            [
                new EventRule(new CastleSeized(Player, FoesCastle), null, [], [new Speak(1)]),
                new EventRule(new CaptiveReturned(prisoner.Character.Id), null, [], [new Speak(2)]),
                new EventRule(new CaptiveReturned(prisoner.Character.Id + 1000), null, [], [new Speak(3)]),
            ],
            [],
            [],
            []);

        var result = Runner(script).Execute(state, new SeizeOrder(0, FoesGate));

        Assert.Equal([new SceneShown(new Speak(2)), new SceneShown(new Speak(1))], result.Events.OfType<SceneShown>());
    }

    [Fact]
    public void EventsKnowOfAPrisonerBeforeTheNextIsFree()
    {
        var state = Started([Lord(0, NearFoes), .. Enumerable.Range(1, 3).Select(
            id => Inside(Unit(id, Player, FoesGate), FoesCastle) with { Hp = 0, Status = UnitStatus.Captive })]);
        var script = new ChapterEvents(
            [],
            [
                new EventRule(new CaptiveReturned(state.Unit(1).Character.Id), null, [], [new Leave(state.Unit(2).Character.Id)]),
                new EventRule(new CaptiveReturned(state.Unit(3).Character.Id), null, [], [new Speak(3)]),
            ],
            [],
            [],
            []);

        var result = Runner(script).Execute(state, new SeizeOrder(0, FoesGate));

        Assert.Equal(
            [new CaptiveFreed(1), new UnitLeft(2), new CaptiveFreed(3), new SceneShown(new Speak(3))],
            result.Events.Where(happened => happened is CaptiveFreed or UnitLeft or SceneShown));
    }

    [Fact]
    public void EventTakesAGuardOutOfTheCastle()
    {
        var inside = Inside(Unit(1, Player, HomeGate), Home);
        var state = Started(Lord(0, NearFoes), inside);
        var script = new ChapterEvents(
            [],
            [new EventRule(new CastleSeized(null, null), null, [], [new GuardCastle(inside.Character.Id, Home)])],
            [],
            [],
            []);

        var result = Runner(script).Execute(state, new SeizeOrder(0, FoesGate));

        var guard = result.State.Unit(1);
        Assert.Contains(new WentOutOfCastle(1, guard.Position), result.Events);
        Assert.DoesNotContain(result.Events, happened => happened is UnitPlaced);
        Assert.Null(guard.InsideCastle);
        Assert.True(result.State.IsGuarding(guard));
    }

    [Fact]
    public void ChoicesOfWhoIsInsideStartAtTheGate()
    {
        var inside = Inside(Unit(1, Player, HomeGate), Home);
        var foe = Unit(3, Foes, new Tile(NearHome.X + 1, NearHome.Y));
        var state = Started(inside, foe);

        Assert.True(UnitChoices.CanAct(state, inside));
        var attack = Assert.Single(Choices(state, 1).AttacksFrom(NearHome));
        Assert.Equal(foe.Id, attack.TargetId);
        Execute(state, new AttackOrder(1, NearHome, attack.Slot, foe.Id), Hit);
        Assert.False(UnitChoices.CanAct(Started(inside, Unit(2, Player, HomeGate)), inside));
        Assert.False(UnitChoices.CanAct(state, inside with { InsideCastle = FoesCastle, Status = UnitStatus.Captive }));
    }

    /// <summary>Tries every order about a place on every tile, and compares what the rules accept with the choices.</summary>
    [Fact]
    public void PlaceActionsAreTheOrdersThatTheRulesAccept()
    {
        var between = new Tile(7, 5);
        BattleState[] cases =
        [
            Started(Lord(0, between)),
            Started(Unit(0, Player, between)),
            Started(Lord(0, between) with { CantoMovement = 60 }),
            Started(Lord(0, between), Unit(1, Player, HomeCastle), Unit(2, Foes, new Tile(FoesGate.X, 1))),
            Started(Lord(0, between), Unit(1, Friends, FriendsGate)),
            Started(Lord(0, between)).WithDestroyed(VillageId).WithCastleOwner(Home, Foes),
            Started(Lord(0, HomeCastle)),
            Started(Lord(0, HomeCastle) with { CantoMovement = 60 }),
            Started(Lord(0, HomeCastle), Unit(1, Player, HomeGate)),
            Started(Lord(0, HomeGate) with { CantoMovement = 0, MustLeaveGate = true }),
            Started(Lord(0, HomeGate) with { CantoMovement = 0, MustLeaveGate = true }, Unit(1, Player, HomeCastle)),
            Started(Inside(Lord(0, HomeGate), Home)),
            Battle(Unit(0, Foes, between)).WithPhase(1, Foes),
        ];
        var found = new HashSet<PlaceAction>();
        foreach (var state in cases)
        {
            var unit = state.Unit(0);
            List<UnitChoices> choices = [Choices(state)];
            if (UnitChoices.CanLeavePost(state, unit))
            {
                choices.Add(Choices(state, goesOut: true));
            }

            for (var y = 0; y < 10; y++)
            {
                for (var x = 0; x < 15; x++)
                {
                    var tile = new Tile(x, y);
                    var accepted = Enum.GetValues<PlaceAction>().Where(action => IsAccepted(state, OrderOf(action, tile))).ToHashSet();
                    if (unit.InsideCastle is not null && tile == HomeCastle)
                    {
                        // From inside, it goes to its place to guard without going out.
                        Assert.Equal([PlaceAction.Guard], accepted);
                        continue;
                    }

                    Assert.Equal(accepted, choices.SelectMany(choice => choice.PlaceActionsAt(tile)).ToHashSet());
                    Assert.Equal(IsAccepted(state, new WaitOrder(0, tile)), choices.Any(choice => choice.CanWaitAt(tile)));
                    found.UnionWith(accepted);
                }
            }
        }

        Assert.Equal(Enum.GetValues<PlaceAction>().Length, found.Count);

        static Order OrderOf(PlaceAction action, Tile tile) => action switch
        {
            PlaceAction.Enter => new EnterCastleOrder(0, tile),
            PlaceAction.VisitCastle => new VisitCastleOrder(0, tile),
            PlaceAction.Seize => new SeizeOrder(0, tile),
            PlaceAction.Visit => new VisitVillageOrder(0, tile),
            PlaceAction.Guard => new GuardCastleOrder(0, tile),
            _ => throw new ArgumentOutOfRangeException(nameof(action)),
        };
    }

    [Fact]
    public void HomeCastleTakesTwelveTiles()
    {
        var state = Started(Unit(0, Player, NearHome));
        var tiles = from y in Enumerable.Range(0, 10)
                    from x in Enumerable.Range(0, 15)
                    where Castles.IsAtHome(state, new Tile(x, y), Player)
                    select (x, y);

        // Around the castle at (3, 1), and down to its gate at (3, 3).
        Assert.Equal(from y in Enumerable.Range(0, 4) from x in Enumerable.Range(2, 3) select (x, y), tiles);
        Assert.False(Castles.IsAtHome(state.WithCastleOwner(Home, Foes), HomeGate, Player));
    }

    [Fact]
    public void OnlyWhoIsAwakeAndFreeActsInside()
    {
        var unit = Inside(Unit(0, Player, HomeGate), Home);

        AssertCanAct(true, unit);
        // It can still guard.
        AssertCanAct(true, unit, Unit(1, Player, HomeGate));
        AssertCanAct(false, unit with { InsideCastle = null });
        AssertCanAct(false, unit with { HasActed = true });
        AssertCanAct(false, unit with { Status = UnitStatus.Sleep });
        AssertCanAct(false, unit with { Status = UnitStatus.Captive });
        AssertCanAct(false, unit with { Army = Foes });
        AssertCanAct(false, unit, Unit(1, Player, NearHome) with { CantoMovement = 10 });

        static void AssertCanAct(bool expected, params BattleUnit[] units)
        {
            var state = Started(units);
            Assert.Equal(expected, Castles.CanActInside(state, units[0]));
            if (units[0].InsideCastle is not null)
            {
                Assert.Equal(expected, IsAccepted(state, new GuardCastleOrder(0, HomeCastle)));
            }
        }
    }

    [Theory]
    [InlineData(true, Skill.PrisonerOfWar)]
    [InlineData(false, Skill.Escape)]
    [InlineData(false)]
    public void PrisonerIsNotLost(bool isPrisoner, params Skill[] skills)
    {
        var script = new ChapterEvents([], [new EventRule(new CharacterLost(null, null), null, [], [new Speak(1)])], [], [], []);
        var state = Battle(Unit(0, Foes, new Tile(5, 5)), Weak(skills)).WithPhase(1, Foes);

        var result = Runner(script, Hit).Execute(state, new AttackOrder(0, new Tile(5, 5), 0, 1));

        Assert.Equal(!isPrisoner, result.Events.Contains(new SceneShown(new Speak(1))));
    }

    /// <summary>As in the original, whoever a status weapon captures cannot be freed.</summary>
    [Fact]
    public void PrisonerWithAnotherStatusIsNeverFound()
    {
        var sleepSword = Sword with
        {
            Weapon = Sword.Weapon! with { Trait = WeaponTrait.StatusSword, AdditionalInfo = (int)UnitStatus.Sleep },
        };
        var foe = Unit(0, Foes, new Tile(5, 5)) with { Inventory = [new InventoryItem(sleepSword, null)] };
        var state = Battle(foe, Weak(Skill.PrisonerOfWar)).WithPhase(1, Foes);

        var result = Execute(state, new AttackOrder(0, new Tile(5, 5), 0, 1), 0, 0, 0);

        Assert.Contains(new UnitDefeated(1, 0, Defeat.Captured), result.Events);
        Assert.Equal([0], result.State.AllUnits.Select(unit => unit.Id));
    }

    [Fact]
    public void WhoeverVisitsAVillageGetsItsGoldAndClosesIt()
    {
        var state = Started(Unit(0, Player, NearHome) with { Gold = 200 }, Unit(1, Player, new Tile(5, 6))).WithGoldLeft(VillageId, 4500);

        var result = Execute(state, new VisitVillageOrder(0, Village));

        Assert.Equal(
            [new VillageClosed(0, VillageId, 4500), new MapChanged(Closed), new ActionEnded(0)],
            result.Events.Skip(1));
        Assert.Equal((4700, true), (result.State.Unit(0).Gold, result.State.Unit(0).HasActed));
        var next = result.State.With(result.State.Unit(0) with { Position = NearHome });
        AssertRejected("no open village", next, new VisitVillageOrder(1, Village));
        var foe = next.With(next.Unit(1) with { Army = Foes }).WithPhase(1, Foes);
        AssertRejected("no open village", foe, new RaidOrder(1, Village));
    }

    [Fact]
    public void VisitorKeepsGoldUpToTheLimit() => Assert.Equal(
        50000,
        Execute(Started(Unit(0, Player, NearHome) with { Gold = 48000 }), new VisitVillageOrder(0, Village)).State.Unit(0).Gold);

    [Fact]
    public void VillagesThatCannotBeVisited()
    {
        var state = Started(Unit(0, Player, NearHome));

        AssertRejected("no open village", state, new VisitVillageOrder(0, NearHome));
        AssertRejected("no open village", state.WithDestroyed(VillageId), new VisitVillageOrder(0, Village));
        AssertRejected(
            "only the player's units", Battle(Unit(0, Foes, NearHome)).WithPhase(1, Foes), new VisitVillageOrder(0, Village));
    }

    [Fact]
    public void UnitGoesIntoItsHomeAndOut()
    {
        var inside = Execute(Started(Unit(0, Player, NearHome), Unit(1, Player, new Tile(5, 4))), new EnterCastleOrder(0, HomeGate));

        Assert.Equal([new WentIntoCastle(0, Home), new ActionEnded(0)], inside.Events.Skip(1));
        Assert.Equal((HomeGate, true, true), Where(inside.State.Unit(0)));
        Assert.Null(inside.State.UnitAt(HomeGate));
        AssertRejected("already acted", inside.State, new WaitOrder(0, NearHome));

        // Another one can go in too, and the next turn they go out with all their movement.
        var both = Execute(inside.State, new EnterCastleOrder(1, HomeGate)).State;
        Assert.Equal([0, 1], both.UnitsInside.Select(unit => unit.Id));
        var next = NextTurn(both);

        var outside = Execute(next, new WaitOrder(0, new Tile(3, 7)));

        Assert.Equal(new WentOutOfCastle(0, HomeGate), outside.Events[0]);
        Assert.Equal(4, Assert.IsType<UnitMoved>(outside.Events[1]).Path.Length);
        Assert.Equal((new Tile(3, 7), true, false), Where(outside.State.Unit(0)));
        Assert.Equal([0], outside.State.Units.Select(unit => unit.Id));
    }

    [Fact]
    public void NobodyGoesOutThroughAnother()
    {
        var state = Started(Inside(Unit(0, Player, HomeGate), Home), Unit(1, Friends, HomeGate));

        AssertRejected("someone at the gate", state, new WaitOrder(0, NearHome));
        // Its place to guard is inside.
        var guard = Execute(state, new GuardCastleOrder(0, HomeCastle));

        Assert.Equal([new WentOutOfCastle(0, HomeCastle), new ActionEnded(0)], guard.Events);
        Assert.Equal((HomeCastle, true, false), Where(guard.State.Unit(0)));
        Assert.True(guard.State.IsGuarding(guard.State.Unit(0)));
    }

    [Fact]
    public void OnlyItsHomeCanBeEntered()
    {
        AssertRejected("not its army's home", Started(Unit(0, Player, new Tile(6, 4))), new EnterCastleOrder(0, FriendsGate));
        AssertRejected("not its army's home", Started(Unit(0, Player, NearHome)), new EnterCastleOrder(0, NearHome));
        AssertRejected(
            "not its army's home", Started(Unit(0, Player, NearHome)).WithCastleOwner(Home, Foes), new EnterCastleOrder(0, HomeGate));
    }

    [Fact]
    public void UnitGuardsACastleOfItsSide()
    {
        var home = Execute(Started(Unit(0, Player, NearHome)), new GuardCastleOrder(0, HomeGate));
        Assert.Equal([new UnitPlaced(0, HomeCastle), new ActionEnded(0)], home.Events.Skip(1));
        Assert.Equal((HomeCastle, true, false), Where(home.State.Unit(0)));

        var friends = Execute(Started(Unit(0, Player, new Tile(6, 4))), new GuardCastleOrder(0, FriendsGate));
        Assert.Equal(new Tile(FriendsGate.X, 1), friends.State.Unit(0).Position);

        AssertRejected("no castle that unit 0 can guard", Started(Unit(0, Player, NearFoes)), new GuardCastleOrder(0, FoesGate));
        AssertRejected("no castle that unit 0 can guard", Started(Unit(0, Player, NearHome)), new GuardCastleOrder(0, NearHome));
        AssertRejected(
            "Unit 1 already guards",
            Started(Unit(0, Player, NearHome), Unit(1, Player, HomeCastle)),
            new GuardCastleOrder(0, HomeGate));
    }

    [Fact]
    public void GuardGoesOutByTheGate()
    {
        var state = Started(Unit(0, Player, HomeCastle));

        var result = Execute(state, new WaitOrder(0, NearHome));

        Assert.Equal(HomeGate, Assert.IsType<UnitMoved>(result.Events[0]).Path[0]);
        Assert.Equal((NearHome, true, false), Where(result.State.Unit(0)));
        // It cannot guard another castle in the same turn.
        AssertRejected("already guards", state, new GuardCastleOrder(0, FriendsGate));
        AssertRejected(
            "someone at the gate", Started(Unit(0, Player, HomeCastle), Unit(1, Player, HomeGate)), new WaitOrder(0, NearHome));
    }

    [Fact]
    public void OnlyWhoComesFromOutsideSetsOffTheEventsOfTheCastle()
    {
        var script = new ChapterEvents(
            [], [new EventRule(new HomeCastleEntered(null, Home), null, [], [new Speak(1)])], [], [], []);
        var fromOutside = Execute(Started(Unit(0, Player, NearHome)), new EnterCastleOrder(0, HomeGate), script);
        var guard = Started(Unit(0, Player, HomeCastle));

        Assert.Equal(new SceneShown(new Speak(1)), fromOutside.Events[^2]);
        Assert.Equal([new WentIntoCastle(0, Home), new ActionEnded(0)], Execute(guard, new EnterCastleOrder(0, HomeCastle), script).Events);
        // By going around, it comes from outside.
        Assert.Equal(new SceneShown(new Speak(1)), Execute(guard, new EnterCastleOrder(0, HomeGate), script).Events[^2]);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    public void LoversTalkOnceWhenOneArrivesAndTheOtherIsInside(int arriving, int waiting)
    {
        var state = Started(Loving(arriving, waiting, NearHome), Inside(Loving(waiting, arriving, HomeGate), Home));

        var result = Execute(state, new EnterCastleOrder(arriving, HomeGate), CoupleAtHome());

        // Only the woman's lines have the number of the conversation.
        var talk = new SpeakAtHome(90 + arriving, 10 + arriving, 90 + waiting, 20 + waiting, new Backdrop(0, 3, 2));
        Assert.Equal([new ChapterEventStarted(), new SceneShown(talk), new ChapterEventEnded()], result.Events[^3..]);
        Assert.Equal([5], result.State.LastingEvents);
        // Nothing else changes.
        var alone = Execute(state, new EnterCastleOrder(arriving, HomeGate));
        Assert.Equal(alone.State.AllUnits, result.State.AllUnits);
        Assert.Equal(alone.Events.Select(happened => happened.ToString()), result.Events[..^3].Select(happened => happened.ToString()));

        Assert.Empty(Execute(state.WithLastingEvent(5), new EnterCastleOrder(arriving, HomeGate), CoupleAtHome()).Events.OfType<SceneShown>());
    }

    public static TheoryData<string, BattleState> LoversWhoDoNotMeet => new()
    {
        { "the other is outside", Started(Loving(0, 1, NearHome), Loving(1, 0, new Tile(6, 6))) },
        { "the other guards the castle", Started(Loving(0, 1, NearHome), Loving(1, 0, HomeCastle)) },
        { "the other is in another castle", Started(Loving(0, 1, NearHome), Inside(Loving(1, 0, FoesGate), FoesCastle)) },
        { "the other is dead", Started(Loving(0, 1, NearHome), Inside(Loving(2, 3, HomeGate), Home)) },
        { "the other is of another army", Started(Loving(0, 1, NearHome), Inside(Loving(1, 0, HomeGate) with { Army = Foes }, Home)) },
        { "who arrives loves nobody", Started(Unit(0, Player, NearHome), Inside(Unit(1, Player, HomeGate), Home)) },
    };

    [Theory]
    [MemberData(nameof(LoversWhoDoNotMeet), DisableDiscoveryEnumeration = true)]
    public void LoversDoNotTalkIfTheyDoNotMeet(string reason, BattleState state)
    {
        var result = Execute(state, new EnterCastleOrder(0, HomeGate), CoupleAtHome());

        Assert.True(result.Events.All(happened => happened is not SceneShown), reason);
        Assert.Empty(result.State.LastingEvents);
    }

    [Fact]
    public void WhoStopsGuardingDoesNotArriveForItsLover()
    {
        var state = Started(Loving(0, 1, HomeCastle), Inside(Loving(1, 0, HomeGate), Home));

        Assert.Empty(Execute(state, new EnterCastleOrder(0, HomeCastle), CoupleAtHome()).State.LastingEvents);
        Assert.Equal([5], Execute(state, new EnterCastleOrder(0, HomeGate), CoupleAtHome()).State.LastingEvents);
    }

    [Fact]
    public void LoversLeaveItForLaterIfTheChapterHasSomethingToShow()
    {
        var state = Started(Loving(0, 1, NearHome), Inside(Loving(1, 0, HomeGate), Home));
        var arrival = new EventRule(new HomeCastleEntered(null, Home), 3, [], [new Speak(1)]);

        var shown = Execute(state, new EnterCastleOrder(0, HomeGate), CoupleAtHome(arrival));
        Assert.Equal([new SceneShown(new Speak(1))], shown.Events.OfType<SceneShown>());
        Assert.Empty(shown.State.LastingEvents);

        // It is not the turn of those that already happened, and who only remembers something shows nothing.
        var later = Execute(state.WithPastEvent(3), new EnterCastleOrder(0, HomeGate), CoupleAtHome(arrival));
        Assert.Equal([5], later.State.LastingEvents);
        var quiet = Execute(state, new EnterCastleOrder(0, HomeGate), CoupleAtHome(arrival with { Then = [new Remember(4)] }));
        Assert.Equal([5], quiet.State.LastingEvents);
        Assert.Equal([3, 4], quiet.State.PastEvents.Order());
    }

    [Fact]
    public void WhoAttacksFromTheHomeGateHasToGoInOrGuard()
    {
        var state = Started(Unit(0, Player, NearHome), Unit(1, Foes, new Tile(3, 4)), Unit(2, Player, new Tile(6, 6)));

        var attacked = Execute(state, new AttackOrder(0, HomeGate, 0, 1), 99, 99);

        Assert.Equal(new StoppedAtHomeGate(0), attacked.Events[^1]);
        Assert.False(attacked.State.Unit(0).HasActed);
        Order[] others =
        [
            new WaitOrder(0, HomeGate), new WaitOrder(0, NearHome), new AttackOrder(0, HomeGate, 0, 1), new TalkOrder(0, HomeGate, 1),
            new EnterCastleOrder(2, HomeGate), new WaitOrder(2, new Tile(6, 6)), new EndPhaseOrder(),
        ];
        Assert.All(others, order => AssertRejected("must go in or guard", attacked.State, order));
        AssertRejected("cannot stop", attacked.State, new GuardCastleOrder(0, FriendsGate));

        var inside = Execute(attacked.State, new EnterCastleOrder(0, HomeGate)).State.Unit(0);
        Assert.Equal((HomeGate, true, true), Where(inside));
        Assert.Equal((false, null), (inside.MustLeaveGate, inside.CantoMovement));
        var guard = Execute(attacked.State, new GuardCastleOrder(0, HomeGate)).State.Unit(0);
        Assert.Equal((HomeCastle, true, false), Where(guard));
        Assert.Equal((false, null), (guard.MustLeaveGate, guard.CantoMovement));

        // Even if it fell asleep.
        var asleep = attacked.State.With(attacked.State.Unit(0) with { Status = UnitStatus.Sleep, StatusTurnsLeft = 2 });
        Assert.Equal(Home, Execute(asleep, new EnterCastleOrder(0, HomeGate)).State.Unit(0).InsideCastle);
    }

    [Fact]
    public void OtherArmiesGoInByThemselves()
    {
        var state = Battle(Unit(0, Foes, NearFoes), Unit(1, Player, new Tile(11, 4))).WithPhase(1, Foes);

        var result = Execute(state, new AttackOrder(0, FoesGate, 0, 1), 99, 99);

        Assert.Equal([new WentIntoCastle(0, FoesCastle), new ActionEnded(0)], result.Events.TakeLast(2));
        Assert.Equal((FoesGate, true, true), Where(result.State.Unit(0)));
    }

    [Fact]
    public void SecondMoveAllowsEverythingButAttacking()
    {
        var rider = Lord(0, new Tile(7, 5)) with { CantoMovement = 60 };
        var state = Started(rider, Unit(1, Foes, new Tile(6, 5)));

        AssertRejected("cannot attack", state, new AttackOrder(0, new Tile(7, 5), 0, 1));
        Assert.True(Execute(state, new VisitVillageOrder(0, Village)).State.Unit(0).HasActed);
        Assert.Equal(Home, Execute(state, new EnterCastleOrder(0, HomeGate)).State.Unit(0).InsideCastle);
        Assert.Equal(new Tile(FriendsGate.X, 1), Execute(state, new GuardCastleOrder(0, FriendsGate)).State.Unit(0).Position);
        var seized = Execute(state, new SeizeOrder(0, FoesGate)).State;
        Assert.Equal((Player, null), (seized.CastleOwners[FoesCastle], seized.Unit(0).CantoMovement));

        // A guard that attacked keeps its place.
        var guard = Started(Unit(0, Player, HomeCastle) with { CantoMovement = 60 });
        AssertRejected("keep guarding", guard, new EnterCastleOrder(0, HomeCastle));
        AssertRejected("cannot stop", guard, new WaitOrder(0, NearHome));
    }

    [Theory]
    [InlineData(1000, 17, 965)]
    [InlineData(12, 12, 2)]
    [InlineData(4, 10, 4)]
    public void PlayersUnitsPayToHealInside(int gold, int hpAfter, int goldAfter)
    {
        var state = Started(Inside(Unit(0, Player, HomeGate), Home) with { Hp = 10, Gold = gold, HasActed = true });

        var after = NextTurn(state).Unit(0);

        Assert.Equal((hpAfter, goldAfter, false), (after.Hp, after.Gold, after.HasActed));
    }

    [Fact]
    public void OthersHealCompletelyInside()
    {
        var state = Started(Unit(0, Player, NearHome), Inside(Unit(1, Friends, FriendsGate), FriendsCastle) with { Hp = 10 });

        Assert.Equal(40, NextTurn(state).Unit(1).Hp);
    }

    [Fact]
    public void RecoverGoesBeforeTheCastle()
    {
        var unit = Inside(Unit(0, Player, HomeGate), Home) with { Hp = 10, Gold = 1000 };
        unit = unit with { Character = unit.Character with { Skills = [Skill.Recover] } };

        var after = NextTurn(Started(unit)).Unit(0);

        Assert.Equal((40, 1000), (after.Hp, after.Gold));
    }

    [Fact]
    public void EventsReachThoseInside()
    {
        var script = new ChapterEvents(
            [],
            [new EventRule(new PhaseBegan(1, Foes), null, [], [new GiveItem(90, 0, 7), new PayForCastles()])],
            [],
            [],
            []);
        var state = Started(Inside(Unit(0, Player, HomeGate), Home), Unit(1, Foes, NearFoes)).WithCastleOwner(FoesCastle, Player);

        var after = Execute(state, new EndPhaseOrder(), script).State.Unit(0);

        Assert.Equal((2, 1000), (after.Inventory.Length, after.Gold));
        Assert.Equal(Home, after.InsideCastle);
    }

    [Fact]
    public void AiDoesNotKnowHowToTakeItsUnitsOut()
    {
        var state = Battle(Inside(Unit(0, Foes, FoesGate), FoesCastle)).WithPhase(1, Foes);
        var ai = new ArmyAi(
            new PlanData([null!, null!, null!]), TestData.Combat, TestData.Terrain, TestData.HolyBlood, new FixedNumbers());

        Assert.Throws<NotSupportedException>(() => ai.NextUnit(state));
        Assert.Null(ai.NextUnit(state.With(state.Unit(0) with { Status = UnitStatus.Captive })));
    }

    /// <summary>Where it is, whether it has acted and whether it is inside a castle.</summary>
    private static (Tile Tile, bool HasActed, bool IsInside) Where(BattleUnit unit) =>
        (unit.Position, unit.HasActed, unit.InsideCastle is not null);

    private static void AssertRejected(string problem, BattleState state, Order order) =>
        Assert.Contains(problem, Assert.Throws<InvalidOrderException>(() => Execute(state, order)).Message);

    private static bool IsAccepted(BattleState state, Order order)
    {
        try
        {
            Execute(state, order);
            return true;
        }
        catch (InvalidOrderException)
        {
            return false;
        }
    }

    private static UnitChoices Choices(BattleState state, int unitId = 0, bool goesOut = false) => new(
        state,
        unitId,
        TestData.Terrain,
        TestData.HolyBlood,
        new BattleForecaster(TestData.Combat, TestData.Terrain, TestData.HolyBlood, []),
        goesOut);

    private static OrderResult Execute(BattleState state, Order order, params int[] luck) =>
        Runner(null, luck).Execute(state, order);

    private static OrderResult Execute(BattleState state, Order order, ChapterEvents script) =>
        Runner(script).Execute(state, order);

    private static BattleState NextTurn(BattleState state)
    {
        var turn = state.Turn;
        while (state.Turn == turn)
        {
            state = Execute(state, new EndPhaseOrder()).State;
        }

        return state;
    }

    private static BattleRunner Runner(ChapterEvents? script, params int[] luck)
    {
        var data = new GameData([TestData.Character()], [TestData.Class()], [Sword]);
        var chapter = new ChapterData(15, 10, Armies, Locations, [], []);
        var events = script is null
            ? null
            : new EventRunner(
                script, chapter, new BattleSetup(data, TestData.HolyBlood), TestData.Terrain, TestData.HolyBlood, data.Items);
        return new BattleRunner(
            TestData.Combat, TestData.Terrain, TestData.HolyBlood, data.Items, new FixedNumbers(luck), events);
    }

    private static BattleUnit Lord(int id, Tile tile, int lordClass = KnightLord) => Unit(id, Player, tile) with
    {
        Class = TestData.Class((WeaponType.Sword, WeaponRank.A)) with { Id = lordClass },
    };

    /// <summary>One of the player's that falls with the first hit.</summary>
    private static BattleUnit Weak(params Skill[] skills)
    {
        var unit = Unit(1, Player, new Tile(6, 5)) with { Hp = 1 };
        return unit with { Character = unit.Character with { Skills = skills } };
    }

    /// <summary>One of the player's that loves another.</summary>
    private static BattleUnit Loving(int id, int lover, Tile tile) => Unit(id, Player, tile) with { LoverId = 90 + lover };

    /// <summary>Events in which the units 0 and 1 have something to say at home. The unit 1 is the woman.</summary>
    private static ChapterEvents CoupleAtHome(params EventRule[] rules) =>
        new([], rules, [], [], [new HomeLines(90, 10, 20, null), new HomeLines(91, 11, 21, 5)]);

    private static BattleUnit Inside(BattleUnit unit, int castle) => unit with { InsideCastle = castle };

    private static BattleUnit Unit(int id, int army, Tile tile) => TestData.Unit(id, Sword) with
    {
        Character = TestData.Character(90 + id),
        Army = army,
        Position = tile,
        PersonalStats = TestData.All(1) with { Hp = 40 },
        Hp = 40,
        EquippedSlot = 0,
        Ai = 1,
    };

    private static BattleState Started(params BattleUnit[] units) => Battle(units).WithPhase(1, Player);

    /// <summary>All plains, but for the castles, whose walls leave only the gate.</summary>
    private static BattleState Battle(params BattleUnit[] units)
    {
        // The tile 7 is the door of a closed village, which can still be walked on.
        var terrains = new int[MapData.TileCount];
        (terrains[1], terrains[2], terrains[3], terrains[7]) = (Plain, CastleTerrain, Wall, Plain);
        var tiles = Enumerable.Range(0, 10).Select(_ => Enumerable.Repeat(1, 15).ToArray()).ToArray();
        var areas = tiles.Select(row => new int[row.Length]).ToArray();
        foreach (var castle in Locations.Where(place => place.Kind == LocationKind.Castle))
        {
            for (var x = castle.X - 1; x <= castle.X + 1; x++)
            {
                (tiles[0][x], tiles[1][x], tiles[2][x]) = (3, 3, 3);
            }

            tiles[castle.Y][castle.X] = 2;
        }

        return new BattleState(
            BattleMap.From(new MapData(15, 10, tiles, areas, terrains, new TileAnimation(1, 1, []))), Armies, units, Locations);
    }
}
