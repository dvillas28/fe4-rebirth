using Fe4.Core;
using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;
using Fe4.Core.Rules.Ai;

namespace Fe4.Extractor.Tests;

/// <summary>
/// Plays the first turns of the prologue as the original did in Mesen when the player only ended its phases. The number of
/// a unit is its place among those that start, and those that arrive have one of their own.
/// </summary>
public sealed class PrologueAiTests(ExtractedDataFixture fixture) : IClassFixture<ExtractedDataFixture>
{
    private const int Enemies = 1;

    // By their places among the units that start.
    private const int DiMaggio = 23;
    private const int Gandolf = 27;
    private const int Midir = 29;

    private const int Yngvi = 1;

    // By their numbers as characters.
    private const int Finn = 5;
    private const int Quan = 6;
    private const int Azel = 10;
    private const int Lex = 14;
    private const int Ethlyn = 17;

    /// <summary>What each enemy did, in order, and then how many random numbers had been used since the beginning and the HP of the player's units.</summary>
    private static readonly (string Orders, int NumbersUsed, string Hp)[] Turns =
    [
        (
            "6 to 45,17; 5 to 48,14; 4 to 58,13; 3 to 51,13; 34 raids 49,7; 33 to 39,2; 32 to 19,8; 31 to 17,13; 30 to 37,26",
            0,
            "0:35 1:33 2:32 28:36"),
        (
            "6 to 50,14; 5 to 55,13; 4 hits 2 from 61,13; 3 hits 1 from 58,12; 34 raids 49,7; 33 raids 40,2; 32 to 20,3; "
                + "31 to 22,14; 30 to 30,27",
            15,
            "0:35 1:33 2:32 28:36 40:30 41:33"),
        (
            "6 to 57,13; 5 hits 43 from 60,15; 4 hits 44 from 62,14; 3 hits 44 from 61,15; 20 to 39,20; 9 to 49,21; "
                + "8 to 46,15; 7 to 46,10; 34 raids 49,7; 33 raids 40,2; 32 raids 20,2; 31 raids 22,15; 30 raids 28,30",
            39,
            "0:35 1:33 2:32 28:36 40:30 41:33 42:34 43:20 44:28"),
        (
            "6 hits 43 from 58,14; 5 hits 43 from 60,15; 4 hits 44 from 62,14; 3 hits 44 from 62,14; 20 to 45,18; 9 to 53,17; "
                + "8 to 52,13; 7 to 51,12; 34 raids 49,7; 33 raids 40,2; 32 raids 20,2; 31 raids 22,15; 30 raids 28,30",
            90,
            "0:35 1:33 2:32 28:36 40:30 41:33 42:34 44:28"),
        (
            "6 hits 44 from 61,16; 5 hits 44 from 61,15; 3 hits 44 from 62,14; 20 to 49,14; 9 hits 42 from 58,14; "
                + "8 hits 42 from 59,13; 7 hits 42 from 58,13; 12 to 33,3; 11 to 40,3; 10 to 36,4; 34 raids 49,7; "
                + "33 raids 40,2; 32 raids 20,2; 31 raids 22,15; 30 raids 28,30",
            153,
            "0:35 1:33 2:32 28:36 40:30 41:33 42:25 44:28"),
        (
            "6 hits 44 from 60,15; 20 to 56,13; 9 hits 44 from 62,14; 8 hits 44 from 60,14; 7 hits 44 from 62,15; 12 to 39,3; "
                + "11 hits 40 from 45,3; 10 to 40,3; 34 raids 49,7; 33 raids 40,2; 32 raids 20,2; 31 raids 22,15; 30 raids 28,30",
            212,
            "0:35 1:33 2:32 28:36 40:13 41:33 42:25 44:28"),
    ];

    /// <summary>As the game is without the chapter's events. The enemies end up at the player's castle.</summary>
    [Fact]
    public void EnemiesAlwaysHaveAnOrderThatTheRulesAccept()
    {
        var luck = RandomNumbers.AtPowerOn();
        var runner = new BattleRunner(fixture.Combat, fixture.Terrain, fixture.HolyBlood, fixture.Data.Items, luck);
        var ai = new ArmyAi(fixture.ProloguePlans, fixture.Combat, fixture.Terrain, fixture.HolyBlood, luck);
        var map = BattleMap.From(fixture.Maps.Extract(chapter: 0).Data);
        var state = runner.Begin(new BattleSetup(fixture.Data, fixture.HolyBlood).Start(fixture.Prologue, map)).State;

        while (state.Turn <= 40)
        {
            var order = state.ActiveArmy != ChapterData.PlayerArmy && ai.NextUnit(state) is not null
                ? ai.Decide(state)
                : new EndPhaseOrder();
            state = order is null ? state : runner.Execute(state, order).State;
        }

        Assert.Equal(5, state.DestroyedLocations.Count);
        Assert.Equal(Enemies, state.CastleOwners[Yngvi]);
        // Only Arden is left, in the castle that nobody could take from him.
        var last = Assert.Single(state.Units, unit => unit.Army == ChapterData.PlayerArmy);
        Assert.Equal(new Tile(60, 10), last.Position);
    }

    [Fact]
    public void EnemiesDoWhatTheOriginalsDo()
    {
        var luck = new CountedNumbers(RandomNumbers.AtPowerOn());
        var runner = new BattleRunner(fixture.Combat, fixture.Terrain, fixture.HolyBlood, fixture.Data.Items, luck);
        var ai = new ArmyAi(fixture.ProloguePlans, fixture.Combat, fixture.Terrain, fixture.HolyBlood, luck);
        var setup = new BattleSetup(fixture.Data, fixture.HolyBlood);
        var state = runner.Begin(setup.Start(fixture.Prologue, BattleMap.From(fixture.Maps.Extract(chapter: 0).Data))).State;

        foreach (var (orders, numbersUsed, hp) in Turns)
        {
            var turn = state.Turn;
            state = AfterEvents(runner.Execute(state, new EndPhaseOrder()).State, setup);
            var done = new List<string>();
            while (state.ActiveArmy != ChapterData.PlayerArmy)
            {
                while (ai.NextUnit(state) is not null)
                {
                    if (ai.Decide(state) is { } order)
                    {
                        Assert.Equal(Enemies, state.ActiveArmy);
                        done.Add(Describe(order));
                        state = runner.Execute(state, order).State;
                    }
                }

                state = runner.Execute(state, new EndPhaseOrder()).State;
            }

            Assert.Equal((turn, orders), (turn, string.Join("; ", done)));
            Assert.Equal((turn, numbersUsed), (turn, luck.Used));
            Assert.Equal((turn, hp), (turn, string.Join(' ', state.Units
                .Where(unit => unit.Army == ChapterData.PlayerArmy)
                .OrderBy(unit => unit.Id)
                .Select(unit => $"{unit.Id}:{unit.Hp}"))));
        }
    }

    /// <summary>Changes what the chapter's own events, which the game does not have yet, change before the enemies act.</summary>
    private static BattleState AfterEvents(BattleState state, BattleSetup setup)
    {
        return state.Turn switch
        {
            1 => state.WithUnits(state.Units.Where(unit => unit.Id is not (Gandolf or Midir)).Select(
                    unit => unit.Id == DiMaggio ? unit with { Position = new Tile(33, 23) } : unit))
                .WithCastleOwner(Yngvi, Enemies),
            2 => state.WithUnits([.. state.Units, Arrival(40, Azel, 44, 3), Arrival(41, Lex, 43, 3)]),
            3 => state.WithUnits(
            [
                .. state.Units,
                Arrival(42, Quan, 59, 14) with { LoverId = Ethlyn },
                Arrival(43, Finn, 60, 14),
                Arrival(44, Ethlyn, 61, 14) with { LoverId = Quan },
            ]),
            _ => state,
        };

        BattleUnit Arrival(int id, int character, int x, int y) =>
            setup.Create(id, new UnitPlacement(character, x, y, ChapterData.PlayerArmy, IsLeader: false, Ai: null, Formation: null));
    }

    private static string Describe(Order order) => order switch
    {
        WaitOrder wait => $"{wait.UnitId} to {At(wait.Destination)}",
        RaidOrder raid => $"{raid.UnitId} raids {At(raid.Destination)}",
        AttackOrder { IsAssault: false } attack => $"{attack.UnitId} hits {attack.TargetId} from {At(attack.Destination)}",
        _ => order.ToString()!,
    };

    private static string At(Tile tile) => $"{tile.X},{tile.Y}";

    private sealed class CountedNumbers(IRandomNumbers numbers) : IRandomNumbers
    {
        public int Used { get; private set; }

        public int Next()
        {
            Used++;
            return numbers.Next();
        }
    }
}
