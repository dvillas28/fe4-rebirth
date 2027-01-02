using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;

namespace Fe4.Core.Tests;

/// <summary>
/// The enemies that the player follows. The battlefield is one row of plains, with the player at (1, 1), enemies at 4, 8 and 12, an
/// ally at 15 and a neutral one at 17. Nobody moves, so each zone is only what its weapon reaches.
/// </summary>
public sealed class EnemyMarksTests
{
    private const int Player = 0;
    private const int First = 1;
    private const int Second = 2;
    private const int Third = 3;
    private const int Ally = 4;
    private const int Neutral = 5;
    private const int Foes = 1;

    private static readonly ItemData Sword = TestData.Weapon(id: 1);

    private static readonly ArmyData[] Armies =
    [
        new("味方", null, [Allegiance.Own, Allegiance.Enemy, Allegiance.Allied, Allegiance.Neutral]),
        new("敵", null, [Allegiance.Enemy, Allegiance.Own, Allegiance.Enemy, Allegiance.Enemy]),
        new("友", null, [Allegiance.Allied, Allegiance.Enemy, Allegiance.Own, Allegiance.Neutral]),
        new("他", null, [Allegiance.Neutral, Allegiance.Enemy, Allegiance.Neutral, Allegiance.Own]),
    ];

    private static readonly BattleState Start = new(
        new BattleMap([.. Enumerable.Range(0, 3).Select(_ => Enumerable.Repeat(1, 20).ToArray())]),
        Armies,
        [
            UnitAt(Player, 1, ChapterData.PlayerArmy),
            UnitAt(First, 4, Foes),
            UnitAt(Second, 8, Foes),
            UnitAt(Third, 12, Foes),
            UnitAt(Ally, 15, 2),
            UnitAt(Neutral, 17, 3),
        ]);

    [Fact]
    public void ItsZoneIsThatOfTheMarkedOnesOnly()
    {
        var one = EnemyMarks.None.Switch(Start, First);
        var two = one.Switch(Start, Third);

        Assert.Equal([3, 5], ColumnsOf(one, Start));
        Assert.Equal([3, 5, 11, 13], ColumnsOf(two, Start));
        Assert.Equal([3, 5, 7, 9, 11, 13], ColumnsOf(two.Switch(Start, Second), Start));
        Assert.True(two.Switch(Start, Second).ZoneIn(Start, TestData.Terrain, TestData.HolyBlood)
            .SetEquals(DangerZone.Of(Start, TestData.Terrain, TestData.HolyBlood)));
    }

    [Fact]
    public void WithTheRestItIsTheZoneOfAll()
    {
        var all = DangerZone.Of(Start, TestData.Terrain, TestData.HolyBlood);
        EnemyMarks[] some = [EnemyMarks.None, EnemyMarks.None.Switch(Start, Second), EnemyMarks.None.Switch(Start, First).Switch(Start, Second).Switch(Start, Third)];
        Assert.All(some, marks =>
        {
            var own = marks.ZoneIn(Start, TestData.Terrain, TestData.HolyBlood);
            Assert.True(marks.WholeZoneIn(Start, own, TestData.Terrain, TestData.HolyBlood).SetEquals(all));
        });
    }

    [Fact]
    public void MarkingAgainTakesTheMarkAway()
    {
        var marks = EnemyMarks.None.Switch(Start, First).Switch(Start, Second).Switch(Start, First);

        Assert.Equal([Second], marks.UnitIds);
        Assert.True(marks.Switch(Start, Second).IsEmpty);
        Assert.Empty(ColumnsOf(EnemyMarks.None, Start));
    }

    [Theory]
    [InlineData(Player)]
    [InlineData(Ally)]
    [InlineData(Neutral)]
    public void OnlyEnemiesCanBeMarked(int unitId)
    {
        Assert.False(EnemyMarks.CanMark(Start, Start.Unit(unitId)));
        Assert.Throws<InvalidOperationException>(() => EnemyMarks.None.Switch(Start, unitId));
    }

    [Fact]
    public void WhoCannotAttackKeepsItsMarkWithoutAZone()
    {
        var asleep = Start.With(Start.Unit(First) with { Status = UnitStatus.Sleep, StatusTurnsLeft = 2 });
        var unarmed = Start.With(Start.Unit(First) with { Inventory = [] });
        foreach (var state in new[] { asleep, unarmed })
        {
            Assert.True(EnemyMarks.CanMark(state, state.Unit(First)));
            var marks = EnemyMarks.None.Switch(Start, First).In(state);
            Assert.Equal([First], marks.UnitIds);
            Assert.Empty(ColumnsOf(marks, state));
            Assert.Equal([3, 5], ColumnsOf(marks.In(Start), Start));
        }
    }

    [Fact]
    public void WhoGoesIntoACastleKeepsItsMarkButCannotGetOneThere()
    {
        var inside = Start.With(Start.Unit(First) with { InsideCastle = 0 });
        var marks = EnemyMarks.None.Switch(Start, First).In(inside);

        Assert.Equal([First], marks.UnitIds);
        Assert.Empty(ColumnsOf(marks, inside));
        Assert.Equal([3, 5], ColumnsOf(marks.In(Start), Start));
        Assert.False(EnemyMarks.CanMark(inside, inside.Unit(First)));
        Assert.Throws<InvalidOperationException>(() => EnemyMarks.None.Switch(inside, First));
    }

    [Fact]
    public void WhoIsNoLongerAnEnemyLosesItsMarkForGood()
    {
        var marks = EnemyMarks.None.Switch(Start, First).Switch(Start, Second);
        BattleState[] changed =
        [
            // It fell or left.
            Start.WithAllUnits(Start.AllUnits.Where(unit => unit.Id != First)),
            Start.With(Start.Unit(First) with { Army = ChapterData.PlayerArmy }),
            Start.With(Start.Unit(First) with { Army = 2 }),
            Start.With(Start.Unit(First) with { Status = UnitStatus.Captive }),
        ];
        Assert.All(changed, state =>
        {
            var kept = marks.In(state);
            Assert.Equal([Second], kept.UnitIds);
            Assert.Equal([7, 9], ColumnsOf(kept, state));
            Assert.Equal([Second], kept.In(Start).UnitIds);
        });
        Assert.Same(marks, marks.In(Start));
    }

    [Fact]
    public void ItFollowsWhatIsSeen()
    {
        var marks = EnemyMarks.None.Switch(Start, First).Switch(Start, Second);
        var moved = BattleOnMap.After(Start, new UnitMoved(First, [new Tile(5, 1), new Tile(6, 1)]));
        var fallen = BattleOnMap.After(moved, new UnitDefeated(Second, Player, Defeat.Died));

        Assert.Equal([5, 7, 9], ColumnsOf(marks.In(moved), moved));
        Assert.Equal([5, 7], ColumnsOf(marks.In(fallen), fallen));
        Assert.Equal([First], marks.In(fallen).UnitIds);
    }

    /// <summary>Returns the columns of the zone in the row of the units.</summary>
    private static IEnumerable<int> ColumnsOf(EnemyMarks marks, BattleState state) =>
        marks.ZoneIn(state, TestData.Terrain, TestData.HolyBlood).Where(tile => tile.Y == 1).Select(tile => tile.X).Order();

    private static BattleUnit UnitAt(int id, int x, int army) => TestData.Unit(id, Sword) with
    {
        Army = army,
        Position = new Tile(x, 1),
        Class = TestData.Class((WeaponType.Sword, WeaponRank.A)) with { Movement = 0 },
    };
}
