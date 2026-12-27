using Fe4.Core;
using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;
using Fe4.Core.Rules.Ai;

namespace Fe4.Extractor.Tests;

/// <summary>
/// Plays the first turns of the prologue as the original did in Mesen when the player only ended its phases. The number of
/// a unit is its place among those that start, and those that arrive go on from there.
/// </summary>
public sealed class PrologueAiTests(ExtractedDataFixture fixture) : IClassFixture<ExtractedDataFixture>
{
    [Fact]
    public void UnspecifiedGroupSlotsReachTheNextFormationPattern()
    {
        const int slot = 31;
        const int offset = 0x87DCF6 + 2 * slot;
        Assert.Equal(0, fixture.Original.Byte(offset));
        Assert.Equal(-3, unchecked((sbyte)fixture.Original.Byte(offset + 1)));
        var units = fixture.PrologueStart.Units.Where(unit => unit.Formation == slot);
        Assert.Equal([new Tile(5, 13), new Tile(24, 21)], units.Select(unit => unit.Position));
    }

    private const int Enemies = 1;

    private const int Yngvi = 1;
    private const int Sigurd = 1;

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
            "0:35 1:33 2:32 28:36 37:30 38:33"),
        (
            "6 to 57,13; 5 hits 40 from 60,15; 4 hits 41 from 62,14; 3 hits 41 from 61,15; 20 to 39,20; 9 to 49,21; "
                + "8 to 46,15; 7 to 46,10; 34 raids 49,7; 33 raids 40,2; 32 raids 20,2; 31 raids 22,15; 30 raids 28,30",
            39,
            "0:35 1:33 2:32 28:36 37:30 38:33 39:34 40:20 41:28"),
        (
            "6 hits 40 from 58,14; 5 hits 40 from 60,15; 4 hits 41 from 62,14; 3 hits 41 from 62,14; 20 to 45,18; 9 to 53,17; "
                + "8 to 52,13; 7 to 51,12; 34 raids 49,7; 33 raids 40,2; 32 raids 20,2; 31 raids 22,15; 30 raids 28,30",
            90,
            "0:35 1:33 2:32 28:36 37:30 38:33 39:34 41:28"),
        (
            "6 hits 41 from 61,16; 5 hits 41 from 61,15; 3 hits 41 from 62,14; 20 to 49,14; 9 hits 39 from 58,14; "
                + "8 hits 39 from 59,13; 7 hits 39 from 58,13; 12 to 33,3; 11 to 40,3; 10 to 36,4; 34 raids 49,7; "
                + "33 raids 40,2; 32 raids 20,2; 31 raids 22,15; 30 raids 28,30",
            153,
            "0:35 1:33 2:32 28:36 37:30 38:33 39:25 41:28"),
        (
            "6 hits 41 from 60,15; 20 to 56,13; 9 hits 41 from 62,14; 8 hits 41 from 60,14; 7 hits 41 from 62,15; 12 to 39,3; "
                + "11 hits 37 from 45,3; 10 to 40,3; 34 raids 49,7; 33 raids 40,2; 32 raids 20,2; 31 raids 22,15; 30 raids 28,30",
            212,
            "0:35 1:33 2:32 28:36 37:13 38:33 39:25 41:28"),
    ];

    /// <summary>The player does nothing, so they get to Sigurd.</summary>
    [Fact]
    public void EnemiesAlwaysHaveAnOrderThatTheRulesAccept()
    {
        var luck = RandomNumbers.AtPowerOn();
        var runner = fixture.PrologueRunner(luck);
        var ai = new ArmyAi(fixture.ProloguePlans, fixture.Combat, fixture.Terrain, fixture.HolyBlood, luck);
        var state = runner.Begin(fixture.PrologueStart).State;

        while (state.Turn <= 40 && state.Outcome == BattleOutcome.Undecided)
        {
            var order = state.ActiveArmy != ChapterData.PlayerArmy && ai.NextUnit(state) is not null
                ? ai.Decide(state)
                : new EndPhaseOrder();
            state = order is null ? state : runner.Execute(state, order).State;
        }

        Assert.Equal(BattleOutcome.Lost, state.Outcome);
        Assert.DoesNotContain(state.Units, unit => unit.Character.Id == Sigurd);
        Assert.Equal(5, state.DestroyedLocations.Count);
        Assert.Equal(Enemies, state.CastleOwners[Yngvi]);
    }

    [Fact]
    public void EnemiesDoWhatTheOriginalsDo()
    {
        var luck = new CountedNumbers(RandomNumbers.AtPowerOn());
        var runner = fixture.PrologueRunner(luck);
        var ai = new ArmyAi(fixture.ProloguePlans, fixture.Combat, fixture.Terrain, fixture.HolyBlood, luck);
        var state = runner.Begin(fixture.PrologueStart).State;

        foreach (var (orders, numbersUsed, hp) in Turns)
        {
            var turn = state.Turn;
            state = runner.Execute(state, new EndPhaseOrder()).State;
            var done = new List<string>();
            HashSet<int> present = [];
            while (state.ActiveArmy != ChapterData.PlayerArmy)
            {
                present = [.. state.Units.Select(unit => unit.Id)];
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
            // Without those who arrive when the next turn begins.
            Assert.Equal((turn, hp), (turn, string.Join(' ', state.Units
                .Where(unit => unit.Army == ChapterData.PlayerArmy && present.Contains(unit.Id))
                .OrderBy(unit => unit.Id)
                .Select(unit => $"{unit.Id}:{unit.Hp}"))));
        }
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
