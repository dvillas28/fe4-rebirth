using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;

namespace Fe4.Core.Tests;

/// <summary>
/// Each battlefield is drawn with '@' for the unit, 'o', 'a', 'e' and 'n' for others of its own army, an allied, an
/// enemy and a neutral one, all on plains, and '.' plains (cost 10), '=' road (7), 'f' forest (20) and '#' a wall.
/// The expected range is drawn with '+' where it can stop, '-' where it can only pass and 'x' where it attacks.
/// Neither drawing has the edge of the map, which nobody can enter.
/// </summary>
public sealed class MovementRangeTests
{
    private const int Wall = 8;
    private const int LegRing = 6;

    private static readonly ArmyData[] Armies =
    [
        Army(Allegiance.Own, Allegiance.Allied, Allegiance.Enemy, Allegiance.Neutral),
        Army(Allegiance.Allied, Allegiance.Own, Allegiance.Enemy, Allegiance.Enemy),
        Army(Allegiance.Enemy, Allegiance.Enemy, Allegiance.Own, Allegiance.Enemy),
        Army(Allegiance.Neutral, Allegiance.Enemy, Allegiance.Enemy, Allegiance.Own),
    ];

    private static readonly ItemData Sword = TestData.Weapon(id: 1);
    private static readonly ItemData Bow = TestData.Weapon(id: 2, minRange: 2, maxRange: 2);
    private static readonly ItemData Javelin = TestData.Weapon(id: 3, maxRange: 2);
    private static readonly ItemData Tome = TestData.Weapon(id: 4, maxRange: 10);
    private static readonly ItemData Ballista = TestData.Weapon(id: 5, minRange: 3, maxRange: 10);

    [Fact]
    public void ReachesWhatItsMovementPaysFor() => AssertRange(
        movement: 2,
        [
            ".......",
            ".......",
            "...@...",
            ".......",
            ".......",
        ],
        [
            "   +   ",
            "  +++  ",
            " +++++ ",
            "  +++  ",
            "   +   ",
        ]);

    [Theory]
    [InlineData(20, "+++ ")]
    [InlineData(19, "++  ")]
    [InlineData(10, "++  ")]
    [InlineData(9, "+   ")]
    public void SpendsUpToTheLastTenth(int movementLeft, string expected)
    {
        var state = Draw(TestData.Unit(), "@...");

        Assert.Equal([expected], Render(state, MovementRange.OfCanto(state, 0, TestData.Terrain, movementLeft)));
    }

    [Fact]
    public void TerrainSetsTheCostOfEachTile()
    {
        var state = Draw(Unit(movement: 4), "@=f.#.");

        var range = Range(state);

        Assert.Equal(
            [40, 33, 13, 3, null, null],
            Enumerable.Range(1, 6).Select(x => range.MovementLeftAt(new Tile(x, 1))));
    }

    [Fact]
    public void UnitCanStartWhereItCannotEnter()
    {
        var terrain = new[] { new[] { 1, 1, 1, 1 }, [1, Wall, 1, 1], [1, 1, 1, 1] };
        var state = new BattleState(new BattleMap(terrain), Armies, [Unit(movement: 1) with { Position = new Tile(1, 1) }]);

        Assert.Equal(["++"], Render(state, Range(state)));
    }

    [Fact]
    public void PassesThroughFriendsAndIsBlockedByTheRest() => AssertRange(
        movement: 3,
        [
            "#a.##",
            "#.###",
            "o@e..",
            "#.###",
            "#n.##",
        ],
        [
            " -+  ",
            " +   ",
            "-+   ",
            " +   ",
            "     ",
        ]);

    [Theory]
    [InlineData(0, 0, "+---+")] // Closed, but it can go through
    [InlineData(0, 1, "++--+")]
    [InlineData(0, 2, "+-+-+")]
    [InlineData(0, 3, "+++++")]
    [InlineData(1, 0, "+++++")] // Areas are only for the player
    public void PlayerCannotStopInAClosedArea(int army, int openAreas, string expected)
    {
        var terrain = Enumerable.Repeat(Enumerable.Repeat(1, 7).ToArray(), 3).ToArray();
        int[][] areas = [new int[7], [0, 0, 1, 2, 3, 0, 0], new int[7]];
        var unit = Unit(movement: 4) with { Army = army, Position = new Tile(1, 1) };
        var state = new BattleState(new BattleMap(terrain, areas), Armies, [unit], openAreas: openAreas);

        Assert.Equal([expected], Render(state, Range(state)));
        Assert.Equal(expected[1] == '+', Range(state).CanMove);
    }

    [Fact]
    public void LegRingAddsThreePoints()
    {
        var state = Draw(Unit(movement: 1, TestData.Ring(LegRing)), "@.....");

        Assert.Equal(["+++++ "], Render(state, Range(state)));
    }

    [Theory]
    [InlineData("#", false)]
    [InlineData("e", false)]
    [InlineData("n", false)]
    [InlineData("a", true)] // It cannot stop anywhere, but the original counts it
    [InlineData(".", true)]
    public void MovesOnlyIfItCanEnterATileNextToIt(string neighbor, bool expected)
    {
        var state = Draw(Unit(movement: 1), $"@{neighbor}");

        Assert.Equal(expected, Range(state).CanMove);
    }

    [Fact]
    public void AttacksOneTileAway() => AssertAttack(
        [
            "  x  ",
            " x+x ",
            "  x  ",
        ],
        Sword);

    [Fact]
    public void AttacksOnlyTwoTilesAway() => AssertAttack(
        [
            " x x ",
            "x + x",
            " x x ",
        ],
        Bow);

    [Fact]
    public void AttacksOneAndTwoTilesAway() => AssertAttack(
        [
            " xxx ",
            "xx+xx",
            " xxx ",
        ],
        Javelin);

    [Fact]
    public void EveryUsableWeaponCounts() => AssertAttack(
        [
            " xxx ",
            "xx+xx",
            " xxx ",
        ],
        Sword,
        Bow);

    [Fact]
    public void WeaponsItCannotUseAndStavesDoNotCount() => AssertAttack(
        [
            "     ",
            "  +  ",
            "     ",
        ],
        TestData.Weapon(id: 6, type: WeaponType.Fire, maxRange: 10),
        TestData.Weapon(id: 7, type: WeaponType.Staff, maxRange: 10));

    [Fact]
    public void AttacksFromWhereItCanStopAndMarksOnlyWhatItCannotEnter() => AssertRange(
        movement: 1,
        [
            "###a##",
            "##.@e.",
            "###.##",
            "######",
        ],
        [
            "  x-  ",
            " x++x ",
            "  x+x ",
            "   x  ",
        ],
        Sword);

    [Fact]
    public void LongRangeWeaponTakesAwayTheMoveAndIgnoresEverythingInTheWay()
    {
        AssertRange(6, ["@..#a.e....."], ["+  xxxxxxxx "], Ballista);
        AssertRange(6, ["@..#a.e....."], ["+x xxxxxxxx "], Tome);
        AssertRange(6, ["@..#a.e....."], ["+xxxxxxxxxx "], Ballista, Javelin);

        var state = Draw(Unit(6, Ballista), "@....");
        Assert.False(Range(state).CanMove);
        Assert.Empty(Range(state).PathTo(new Tile(1, 1)));
    }

    [Fact]
    public void LongRangeWeaponDrawsADiamond()
    {
        var row = new string('.', 21);
        var rows = Enumerable.Repeat(row, 21).ToArray();
        rows[10] = $"{row[..10]}@{row[..10]}";
        var state = Draw(Unit(6, Ballista), rows);
        var range = Range(state);

        for (var y = 1; y <= 21; y++)
        {
            for (var x = 1; x <= 21; x++)
            {
                Assert.Equal(Math.Abs(x - 11) + Math.Abs(y - 11) is >= 3 and <= 10, range.CanAttack(new Tile(x, y)));
            }
        }
    }

    [Fact]
    public void CantoSpendsWhatWasLeftAndDoesNotAttack()
    {
        var unit = Unit(movement: 4, Sword);
        var before = Draw(unit, "@......");
        var stop = new Tile(3, 1);

        var after = before.With(before.Unit(0) with { Position = stop });
        var canto = MovementRange.OfCanto(after, 0, TestData.Terrain, Range(before).MovementLeftAt(stop)!.Value);

        Assert.Equal(["+++++  "], Render(after, canto));

        var withTome = after.With(after.Unit(0) with { Inventory = [new InventoryItem(Tome, 50)] });
        Assert.Equal(["+++++  "], Render(withTome, MovementRange.OfCanto(withTome, 0, TestData.Terrain, 20)));
    }

    [Fact]
    public void PathTakesTheCheapestWay()
    {
        // The road is longer, but costs less than the forest.
        var state = Draw(
            Unit(movement: 4),
            "@ff.",
            "====");

        Assert.Equal(
            [new(1, 2), new(2, 2), new(3, 2), new(4, 2), new(4, 1)],
            Range(state).PathTo(new Tile(4, 1)));
    }

    [Fact]
    public void PathGoesThroughAFriend()
    {
        var state = Draw(Unit(movement: 2), "@a.");

        Assert.Equal([new(2, 1), new(3, 1)], Range(state).PathTo(new Tile(3, 1)));
    }

    [Fact]
    public void TiedPathsEndWithAVerticalStep()
    {
        var state = Draw(
            Unit(movement: 2),
            "...",
            ".@.",
            "...");

        Assert.Equal([new(3, 2), new(3, 3)], Range(state).PathTo(new Tile(3, 3)));
        Assert.Equal([new(1, 2), new(1, 1)], Range(state).PathTo(new Tile(1, 1)));
    }

    [Theory]
    [InlineData(2)] // An ally
    [InlineData(4)] // Too far
    [InlineData(5)] // The edge
    public void PathToWhereItCannotStopIsRejected(int x)
    {
        var state = Draw(Unit(movement: 2), "@a..");

        var error = Assert.Throws<ArgumentException>(() => Range(state).PathTo(new Tile(x, 1)));

        Assert.Contains($"Unit 0 cannot stop at ({x}, 1)", error.Message);
    }

    [Fact]
    public void EveryPathIsConnectedAndCostsWhatWasSpent()
    {
        var state = Draw(
            Unit(movement: 6),
            "..f=====..",
            ".#f=.a.f=.",
            "f.==@.#f=.",
            ".f.o.e..=.",
            "..=====f..");
        var range = Range(state);
        var start = state.Unit(0).Position;
        var stops = Tiles(state).Where(range.CanStopAt).ToArray();

        Assert.True(stops.Length > 20);
        Assert.All(stops, stop =>
        {
            var path = range.PathTo(stop);
            var previous = start;
            foreach (var tile in path)
            {
                Assert.Equal(1, Math.Abs(tile.X - previous.X) + Math.Abs(tile.Y - previous.Y));
                previous = tile;
            }

            Assert.Equal(stop, previous);
            Assert.Equal(
                60 - range.MovementLeftAt(stop),
                path.Sum(tile => TestData.Terrain.MoveCostOf(state.Map.TerrainAt(tile), default)));
        });
    }

    private static void AssertAttack(string[] expected, params ItemData[] items) =>
        AssertRange(0, [".....", "..@..", "....."], expected, items);

    private static void AssertRange(int movement, string[] battlefield, string[] expected, params ItemData[] items)
    {
        var state = Draw(Unit(movement, items), battlefield);

        Assert.Equal(expected, Render(state, Range(state)));
    }

    private static MovementRange Range(BattleState state) =>
        MovementRange.Of(state, 0, TestData.Terrain, TestData.HolyBlood);

    private static BattleUnit Unit(int movement, params ItemData[] items)
    {
        var unit = TestData.Unit(0, items);
        return unit with { Class = unit.Class with { Movement = movement } };
    }

    private static BattleState Draw(BattleUnit unit, params string[] rows)
    {
        var terrain = Enumerable.Range(0, rows.Length + 2)
            .Select(_ => Enumerable.Repeat(1, rows[0].Length + 2).ToArray())
            .ToArray();
        var units = new List<BattleUnit>();
        for (var y = 0; y < rows.Length; y++)
        {
            for (var x = 0; x < rows[y].Length; x++)
            {
                var tile = new Tile(x + 1, y + 1);
                var drawn = rows[y][x];
                terrain[tile.Y][tile.X] = drawn switch { '=' => 0, 'f' => 2, '#' => Wall, _ => 1 };
                if (drawn == '@')
                {
                    units.Add(unit with { Position = tile });
                }
                else if ("oaen".IndexOf(drawn) is >= 0 and var army)
                {
                    units.Add(TestData.Unit(units.Count + 1) with { Army = army, Position = tile });
                }
            }
        }

        return new BattleState(new BattleMap(terrain), Armies, units);
    }

    private static string[] Render(BattleState state, MovementRange range)
    {
        Assert.DoesNotContain(
            Tiles(state),
            tile => IsEdge(state.Map, tile) && (range.MovementLeftAt(tile) is not null || range.CanAttack(tile)));
        return
        [
            .. Tiles(state)
                .Where(tile => !IsEdge(state.Map, tile))
                .GroupBy(tile => tile.Y, tile => range.CanStopAt(tile) ? '+'
                    : range.MovementLeftAt(tile) is not null ? '-'
                    : range.CanAttack(tile) ? 'x'
                    : ' ')
                .Select(row => string.Concat(row)),
        ];
    }

    private static IEnumerable<Tile> Tiles(BattleState state) =>
        from y in Enumerable.Range(0, state.Map.Height)
        from x in Enumerable.Range(0, state.Map.Width)
        select new Tile(x, y);

    private static bool IsEdge(BattleMap map, Tile tile) =>
        tile.X == 0 || tile.Y == 0 || tile.X == map.Width - 1 || tile.Y == map.Height - 1;

    private static ArmyData Army(params Allegiance[] relations) => new("軍", null, relations);
}
