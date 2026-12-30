using Fe4.Core;
using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;

namespace Fe4.Extractor.Tests;

/// <summary>
/// Plays the prologue with its events. To get there soon, the player's units appear next to where they have to go.
/// </summary>
public sealed class PrologueEventsTests(ExtractedDataFixture fixture) : IClassFixture<ExtractedDataFixture>
{
    private const int Player = 0;
    private const int Enemies = 1;
    private const int ArvisArmy = 3;

    private const int Yngvi = 1;
    private const int Evans = 2;

    // By their numbers as characters.
    private const int Sigurd = 1;
    private const int Finn = 5;
    private const int Quan = 6;
    private const int Midir = 7;
    private const int Azel = 10;
    private const int Lex = 14;
    private const int Ethlyn = 17;
    private const int DiMaggio = 65;
    private const int Gandolf = 77;
    private const int Arvis = 260;

    // The terrains of the bridge.
    private const int Lowered = 15;
    private const int Raised = 6;

    private static readonly Tile Bridge = new(12, 15);
    private static readonly Tile YngviGate = new(33, 25);
    private static readonly Tile EvansGate = new(5, 15);

    private BattleRunner Runner => fixture.PrologueRunner(RandomNumbers.AtPowerOn());

    [Fact]
    public void AbductionLeavesYngviToTheEnemies()
    {
        var state = At(turn: 1, Enemies);

        Assert.Equal(Enemies, state.CastleOwners[Yngvi]);
        Assert.Null(Find(state, Midir));
        Assert.Null(Find(state, Gandolf));
        Assert.Equal(35, state.Units.Length);
        Assert.Equal((new Tile(33, 23), true), (Find(state, DiMaggio)!.Position, Find(state, DiMaggio)!.HasActed));
        Assert.Equal((Lowered, Raised), (fixture.PrologueStart.Map.TerrainAt(Bridge), state.Map.TerrainAt(Bridge)));
        // As the original has them after the scene: it happened, Midir fell, and the bridge is up.
        Assert.Equal([2, 20, 23], state.PastEvents.Order());
    }

    [Theory]
    [InlineData(1, "")]
    [InlineData(2, "10 at 44,3; 14 at 43,3")]
    [InlineData(3, "6 at 59,14; 5 at 60,14; 17 at 61,14")]
    [InlineData(4, "")]
    public void FriendsArriveOnTheirTurn(int turn, string arrivals)
    {
        var events = turn == 1
            ? Runner.Begin(fixture.PrologueStart).Events
            : Runner.Execute(At(turn - 1, ArvisArmy), new EndPhaseOrder()).Events;

        Assert.Equal(arrivals, string.Join("; ", events.OfType<UnitArrived>()
            .Select(arrival => $"{arrival.Unit.Character.Id} at {arrival.Unit.Position.X},{arrival.Unit.Position.Y}")));
    }

    /// <summary>The tiles through which the R button took the cursor in the original, in Mesen, from where it starts.</summary>
    [Fact]
    public void CursorGoesThroughTheUnitsInTheOriginalsOrder()
    {
        var state = At(turn: 3, Player);

        Assert.Equal("60,13 > 59,12 > 61,12 > 60,10 > 44,3 > 43,3 > 59,14 > 60,14 > 61,14 > 60,13", Stops(state, 10));

        // Quan and Ethlyn inside the castle.
        foreach (var id in new[] { Quan, Ethlyn })
        {
            state = state.With(Find(state, id)! with { InsideCastle = 0, Position = new Tile(60, 12) });
        }

        Assert.Equal("60,13 > 59,12 > 61,12 > 60,10 > 44,3 > 43,3 > 60,14 > 60,12 > 60,13", Stops(state, 9));

        // Right after both went in, Quan the last one.
        foreach (var unit in state.UnitsInside.Where(unit => unit.Character.Id is Quan or Ethlyn))
        {
            state = state.With(unit with { HasActed = true });
        }

        var quan = state.UnitsInside.Single(unit => unit.Character.Id == Quan).Id;
        Assert.Equal(
            "60,12 > 60,14 > 60,13 > 59,12 > 61,12 > 60,10 > 44,3 > 43,3 > 60,14 > 60,13",
            Stops(state, 10, new ReadyStop(quan, new Tile(60, 12))));

        // At the start of a turn, the original has the cursor on Sigurd.
        static string Stops(BattleState state, int count, ReadyStop? first = null)
        {
            List<ReadyStop> stops = [first ?? new(0, new Tile(60, 13))];
            while (stops.Count < count)
            {
                stops.Add(ReadyStops.NextTo(state, stops[^1].Tile, stops[^1].Id, 1)!.Value);
            }

            return string.Join(" > ", stops.Select(stop => $"{stop.Tile.X},{stop.Tile.Y}"));
        }
    }

    [Fact]
    public void FriendsComeToTalkToSigurd()
    {
        var state = At(turn: 3, Player);

        Assert.Equal(
            [(Azel, Sigurd), (Lex, Sigurd), (Quan, Sigurd), (Finn, null), (Ethlyn, Sigurd)],
            state.Units.Where(unit => unit.Id >= 37).Select(unit => (unit.Character.Id, unit.TalkTargetId)));
        Assert.Equal((Ethlyn, Quan), (Find(state, Quan)!.LoverId, Find(state, Ethlyn)!.LoverId));
        Assert.Null(Find(state, Sigurd)!.LoverId);
    }

    /// <summary>All the conversations of the prologue that the player can start, from when they can be had until they cannot.</summary>
    [Fact]
    public void ConversationsComeAndGo()
    {
        Assert.Empty(Talks(At(turn: 1, Player)));
        Assert.Equal([(Azel, Sigurd, false), (Lex, Sigurd, false)], Talks(At(turn: 2, Player)));
        var all = new[] { (Azel, Sigurd, false), (Lex, Sigurd, false), (Quan, Sigurd, false), (Ethlyn, Sigurd, false) };
        var state = At(turn: 3, Player);
        Assert.Equal(all, Talks(state));

        // Next to Sigurd, one talks.
        var quan = Find(state, Quan)! with { Position = new Tile(60, 14) };
        state = state.WithUnits(state.Units.Where(unit => unit.Position != quan.Position && unit.Id != quan.Id).Append(quan));
        var talked = Runner.Execute(state, new TalkOrder(quan.Id, quan.Position, Find(state, Sigurd)!.Id)).State;
        Assert.Equal(all.Where(talk => talk.Item1 != Quan), Talks(talked));

        // Arvis comes to Sigurd, who can also start.
        state = At(turn: 4, ArvisArmy, yngviTaken: true);
        Assert.Equal([(Sigurd, Arvis, true), .. all], Talks(state));
        var sigurd = Find(state, Sigurd)! with { Position = new Tile(32, 4) };
        state = Runner.Execute(state.With(sigurd), new TalkOrder(Find(state, Arvis)!.Id, new Tile(32, 3), sigurd.Id)).State;
        Assert.Equal(all, Talks(state));

        (int, int, bool)[] Talks(BattleState state) =>
        [
            .. PossibleTalks.Of(state, fixture.PrologueEventRunner)
                .Select(talk => (state.Unit(talk.TalkerId).Character.Id, state.Unit(talk.ListenerId).Character.Id, talk.IsOfChapter)),
        ];
    }

    [Fact]
    public void QuanTakesEthlynWithHim()
    {
        var state = At(turn: 3, Player);

        var after = Tell(state, new CharacterLost(Quan, Player));

        Assert.Null(Find(after, Ethlyn));
        Assert.NotNull(Find(after, Finn));
        // The first one is from the opening.
        Assert.Equal([0], state.LastingEvents);
        Assert.Equal([0, 1], after.LastingEvents.Order());
    }

    /// <summary>
    /// One of those who come from Evans just appears there. The original would put it on top of someone else, and here it would
    /// fail, but nobody can cross the river while the bridge is up.
    /// </summary>
    [Fact]
    public void NobodyGetsNextToTheBridgeWhileItIsUp()
    {
        var (state, appears) = (At(turn: 2, Player), fixture.Prologue.ArrivingUnits[14]);
        var costs = state.Units.Select(unit => fixture.Terrain.MoveCostIndexes[(int)unit.Class.MovementType]).Distinct().ToArray();
        var reached = state.Units.Select(unit => unit.Position).Where(tile => tile != new Tile(5, 13)).ToHashSet();
        var pending = new Queue<Tile>(reached);
        while (pending.TryDequeue(out var tile))
        {
            Tile[] around = [tile with { X = tile.X - 1 }, tile with { X = tile.X + 1 }, tile with { Y = tile.Y - 1 }, tile with { Y = tile.Y + 1 }];
            foreach (var next in around.Where(state.Map.Contains))
            {
                if (costs.Any(cost => cost[state.Map.TerrainAt(next)] is not null) && reached.Add(next))
                {
                    pending.Enqueue(next);
                }
            }
        }

        // Gerrard is the only one on the other side, and he does not move until they come.
        Assert.DoesNotContain(new Tile(appears.X, appears.Y), reached);
        Assert.Contains(YngviGate, reached);
    }

    [Fact]
    public void MidirComesBackNextToWhoTakesYngvi()
    {
        var state = At(turn: 3, Player);
        state = state.WithUnits(state.Units.Where(unit => unit.Army == Player));
        var sigurd = Find(state, Sigurd)! with { Position = new Tile(33, 26) };

        var result = Runner.Execute(state.With(sigurd), new SeizeOrder(sigurd.Id, YngviGate));
        var (after, events) = (result.State, result.Events);

        // The same tile as in the original.
        var midir = Find(after, Midir)!;
        Assert.Equal((Player, new Tile(32, 25)), (midir.Army, midir.Position));
        Assert.Equal((UnitStats.MaxHp(midir), false), (midir.Hp, midir.HasActed));
        Assert.Equal((YngviGate, Player), (Find(after, Sigurd)!.Position, after.CastleOwners[Yngvi]));
        Assert.Contains(events, happened => happened is UnitArrived { Walk: { FromX: 33, FromY: 25 } });
        // Only once.
        Assert.Equal(after.Units.Length, Tell(after, new CastleSeized(Player, Yngvi)).Units.Length);
    }

    [Fact]
    public void EvansSendsItsTroopsOnceYngviIsTaken()
    {
        Assert.DoesNotContain(6, At(turn: 4, Enemies).PastEvents);

        var state = At(turn: 4, Enemies, yngviTaken: true);

        var troops = state.Units.Where(unit => unit.Id >= state.NextUnitId - 15).ToArray();
        Assert.Equal(
            fixture.Prologue.ArrivingUnits.Select(unit => (unit.CharacterId, new Tile(unit.X, unit.Y), unit.Ai, unit.IsLeader)),
            troops.Select(unit => (unit.Character.Id, unit.Position, unit.Ai, unit.IsLeader)));
        // What makes the seventh group of the enemies move.
        Assert.Contains(6, state.PastEvents);
        // The bridge is down, and can be crossed.
        Assert.DoesNotContain(23, state.PastEvents);
        Assert.Equal(Lowered, state.Map.TerrainAt(Bridge));
    }

    [Fact]
    public void ArvisComesTalksAndLeaves()
    {
        var state = At(turn: 4, ArvisArmy, yngviTaken: true);
        var arvis = Find(state, Arvis)!;
        Assert.Equal((new Tile(32, 3), ArvisArmy, true), (arvis.Position, arvis.Army, arvis.IsLeader));

        var sigurd = Find(state, Sigurd)! with { Position = new Tile(32, 4) };
        var result = Runner.Execute(state.With(sigurd), new TalkOrder(arvis.Id, arvis.Position, sigurd.Id));

        Assert.Null(Find(result.State, Arvis));
        Assert.Equal(2, Find(result.State, Sigurd)!.Inventory[^1].Item.Id);
        Assert.Contains(result.Events, happened => happened is ItemObtained { Item.Id: 2 } gift && gift.UnitId == sigurd.Id);
    }

    [Fact]
    public void TakingEvansEndsTheChapter()
    {
        var state = Runner.Execute(At(turn: 4, ArvisArmy, yngviTaken: true), new EndPhaseOrder()).State;
        // The units that would be in the way, and who guards the castle.
        state = state.WithUnits(state.Units.Where(unit => unit.Army != Enemies || unit.Position.DistanceTo(EvansGate) > 3));
        var sigurd = Find(state, Sigurd)! with { Position = new Tile(5, 16) };
        state = state.With(sigurd);
        var gold = GoldOfPlayer(state);
        Assert.True(gold.Count > 1);

        var result = Runner.Execute(state, new SeizeOrder(sigurd.Id, EvansGate));
        var after = result.State;

        Assert.Equal(BattleOutcome.Won, after.Outcome);
        Assert.Equal(new BattleEnded(BattleOutcome.Won), result.Events[^1]);
        Assert.DoesNotContain(after.Units, unit => unit.Army == Enemies);
        Assert.Null(Find(after, Arvis));
        // Three castles pay for one.
        Assert.Equal(gold.ToDictionary(unit => unit.Key, unit => unit.Value + 1000), GoldOfPlayer(after));

        static Dictionary<int, int> GoldOfPlayer(BattleState state) =>
            state.AllUnits.Where(unit => unit.Army == Player).ToDictionary(unit => unit.Id, unit => unit.Gold);
    }

    [Fact]
    public void SpeedRingGoesToWhoVisitsItsVillage()
    {
        var state = At(turn: 3, Player);
        var village = fixture.Prologue.Locations.Single(place => place.Id == 7);
        var tile = new Tile(village.X, village.Y);
        var finn = Find(state, Finn)! with { Position = tile };

        var result = Runner.Execute(
            state.WithUnits(state.Units.Where(unit => unit.Position != tile)).With(finn), new VisitVillageOrder(finn.Id, tile));

        Assert.Equal([115], result.Events.OfType<ItemObtained>().Select(gift => gift.Item.Id));
        var after = Find(result.State, Finn)!;
        Assert.Equal((115, finn.Gold + 5000), (after.Inventory[^1].Item.Id, after.Gold));
        // Its door is shut, but it can still be walked on.
        Assert.Contains(result.Events, happened => happened is MapChanged);
        Assert.Equal(state.Map.TerrainAt(tile), result.State.Map.TerrainAt(tile));
    }

    [Fact]
    public void SigurdReturnsToChalphy()
    {
        var state = At(turn: 3, Player);
        var sigurd = Find(state, Sigurd)! with { Position = new Tile(60, 13) };
        state = state.WithUnits(state.Units.Where(unit => unit.Position != sigurd.Position || unit.Id == sigurd.Id)).With(sigurd);

        var result = Runner.Execute(state, new EnterCastleOrder(sigurd.Id, new Tile(60, 12)));

        Assert.Equal((0, true), (result.State.Unit(sigurd.Id).InsideCastle, result.State.Unit(sigurd.Id).HasActed));
        Assert.Contains(result.Events, happened => happened is SceneShown { Step: Speak });
    }

    [Fact]
    public void VisitingYngviLeavesTheMovementThatTheOriginalLeaves()
    {
        var state = At(turn: 2, Player).WithCastleOwner(Yngvi, Player);
        var chalphy = fixture.Prologue.Locations.Single(place => place.Id == 0);
        var guard = state.Units.Single(unit => unit.Position == new Tile(chalphy.X, chalphy.Y)) with { Position = new Tile(33, 27) };
        state = state.WithUnits(state.Units.Where(unit => unit.Army == Player)).With(guard);

        var result = Runner.Execute(state, new VisitCastleOrder(guard.Id, YngviGate));

        // The original keeps 34: it counts one more from the start, and does not let it get to 0.
        Assert.Equal((Yngvi, 33), (result.State.Unit(guard.Id).VisitedCastle, result.State.Unit(guard.Id).CantoMovement));
    }

    [Fact]
    public void EthlynGivesQuanWhatHeCanCarry()
    {
        var state = At(turn: 3, Player);
        var quan = Find(state, Quan)! with { Position = new Tile(50, 20), Gold = 48000 };
        var ethlyn = Find(state, Ethlyn)! with { Position = new Tile(51, 20), Gold = 3000 };

        var result = Runner.Execute(state.With(quan).With(ethlyn), new GiveGoldOrder(ethlyn.Id, ethlyn.Position, quan.Id));

        Assert.Equal((50000, 1000), (Find(result.State, Quan)!.Gold, Find(result.State, Ethlyn)!.Gold));
        Assert.Equal((false, true), (Find(result.State, Quan)!.HasActed, Find(result.State, Ethlyn)!.HasActed));
    }

    /// <summary>As in the original, with Quan's HP raised so that it does not limit it.</summary>
    [Theory]
    [InlineData(50, false, 23, 49)]
    [InlineData(1, false, 41, 0)]
    [InlineData(50, true, 23, 49)]
    [InlineData(1, true, 41, 0)]
    public void EthlynHealsQuan(int uses, bool isInside, int hp, int usesLeft)
    {
        var (state, quan, ethlyn) = WithQuanHurt();
        ethlyn = ethlyn with { Inventory = ethlyn.Inventory.SetItem(1, ethlyn.Inventory[1] with { UsesLeft = uses }) };
        var target = new Tile(51, 20);
        if (isInside)
        {
            target = new Tile(60, 12);
            (quan, ethlyn) = (quan with { InsideCastle = 0, Position = target }, ethlyn with { InsideCastle = 0, Position = target });
        }

        var result = Runner.Execute(state.With(quan).With(ethlyn), new HealOrder(ethlyn.Id, target, 1, quan.Id));

        var (healed, healer) = (result.State.Unit(quan.Id), result.State.Unit(ethlyn.Id));
        Assert.Equal((hp, 15, usesLeft), (healed.Hp, healer.Experience, healer.Inventory[1].UsesLeft));
        // The original keeps 61, because it counts one more from the start.
        Assert.Equal((isInside, isInside ? null : 60), (healer.HasActed, healer.CantoMovement));
    }

    /// <summary>With the random numbers that the original had. The level took eight.</summary>
    [Fact]
    public void EthlynGainsALevelByHealing()
    {
        var (state, quan, ethlyn) = WithQuanHurt();
        int[] table =
        [
            64, 17, 15, 33, 15, 83, 41, 70, 98, 50, 90, 17, 85, 94, 36, 73, 41, 89, 82, 37, 44, 52, 80, 66, 19, 61, 86, 55,
            21, 49, 53, 53, 55, 80, 26, 95, 25, 40, 74, 32, 85, 50, 96, 75, 81, 75, 61, 13, 14, 18, 74, 93, 13, 7, 84,
        ];
        var luck = new RandomNumbers(new RandomState(table, 15));

        var result = fixture.PrologueRunner(luck).Execute(
            state.With(quan).With(ethlyn with { Experience = 90 }), new HealOrder(ethlyn.Id, new Tile(51, 20), 1, quan.Id));

        var healer = result.State.Unit(ethlyn.Id);
        Assert.Equal((2, 5, 29, 5), (healer.Level, healer.Experience, healer.PersonalStats!.Hp, healer.PersonalStats.Magic));
        Assert.Equal((23, 23), (result.State.Unit(quan.Id).Hp, luck.State.Position));
    }

    [Fact]
    public void SilencedEthlynCannotHeal()
    {
        var (state, quan, ethlyn) = WithQuanHurt();
        state = state.With(quan).With(ethlyn with { Status = UnitStatus.Silence });

        Assert.Throws<InvalidOrderException>(
            () => Runner.Execute(state, new HealOrder(ethlyn.Id, new Tile(51, 20), 1, quan.Id)));
    }

    private (BattleState State, BattleUnit Quan, BattleUnit Ethlyn) WithQuanHurt()
    {
        var state = At(turn: 3, Player);
        var quan = Find(state, Quan)!;
        return (
            state,
            quan with { Position = new Tile(50, 20), Hp = 5, PersonalStats = quan.PersonalStats! with { Hp = 80 } },
            Find(state, Ethlyn)! with { Position = new Tile(52, 21) });
    }

    private BattleState Tell(BattleState state, Occurrence happened) =>
        fixture.PrologueEventRunner.Tell(state, happened, []);

    private static BattleUnit? Find(BattleState state, int character) =>
        state.Units.FirstOrDefault(unit => unit.Character.Id == character);

    /// <summary>Lets the phases pass until one begins, without orders from anyone.</summary>
    /// <param name="yngviTaken">Whether the player takes Yngvi just before the last phase.</param>
    /// <summary>The conversation of the only couple of the prologue, whoever arrives. Then never again.</summary>
    [Theory]
    [InlineData(Quan, Ethlyn)]
    [InlineData(Ethlyn, Quan)]
    public void QuanAndEthlynMeetAtHome(int arriving, int waiting)
    {
        var state = At(turn: 3, Player);
        var gate = state.HomeGateOf(Player)!.Value;

        var alone = Runner.Execute(state, new EnterCastleOrder(Find(state, waiting)!.Id, gate));
        var together = Runner.Execute(alone.State, new EnterCastleOrder(Find(state, arriving)!.Id, gate));

        Assert.Empty(alone.Events.OfType<SceneShown>());
        var talk = Assert.IsType<SpeakAtHome>(Assert.Single(together.Events.OfType<SceneShown>()).Step);
        Assert.Equal((arriving, waiting), (talk.ArrivingId, talk.WaitingId));
        Assert.Equal([5], together.State.LastingEvents.Except(state.LastingEvents));
        Assert.Equal(alone.State.PastEvents, together.State.PastEvents);
    }

    private BattleState At(int turn, int army, bool yngviTaken = false)
    {
        var runner = Runner;
        var state = runner.Begin(fixture.PrologueStart).State;
        while ((state.Turn, state.ActiveArmy) != (turn, army))
        {
            var isLastOfPlayer = yngviTaken && state.Turn == turn && state.ActiveArmy == Player;
            state = isLastOfPlayer
                ? Tell(state.WithCastleOwner(Yngvi, Player), new CastleSeized(Player, Yngvi))
                : state;
            state = runner.Execute(state, new EndPhaseOrder()).State;
        }

        return state;
    }
}
