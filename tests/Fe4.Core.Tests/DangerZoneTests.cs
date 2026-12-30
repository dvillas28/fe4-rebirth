using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;

namespace Fe4.Core.Tests;

/// <summary>
/// Where the enemies can attack. Each battlefield is drawn with 'p' for a unit of the player, 'a' and 'n' for an allied and a neutral
/// one, and a digit for each enemy; '.' plains (cost 10), '=' road (7), 'f' forest (20) and '#' a wall. The zone is drawn with 'x'.
/// Neither drawing has the edge of the map, which nobody can enter.
/// </summary>
public sealed class DangerZoneTests
{
    private const int Wall = 8;
    private const int Foes = 1;
    private const int Home = 0;
    private const int FoesCastle = 1;

    private static readonly ArmyData[] Armies =
    [
        new("味方", Home, [Allegiance.Own, Allegiance.Enemy, Allegiance.Allied, Allegiance.Neutral]),
        new("敵", FoesCastle, [Allegiance.Enemy, Allegiance.Own, Allegiance.Enemy, Allegiance.Enemy]),
        new("友", null, [Allegiance.Allied, Allegiance.Enemy, Allegiance.Own, Allegiance.Neutral]),
        new("他", null, [Allegiance.Neutral, Allegiance.Enemy, Allegiance.Neutral, Allegiance.Own]),
    ];

    private static readonly ItemData Sword = TestData.Weapon(id: 1);
    private static readonly ItemData Bow = TestData.Weapon(id: 2, minRange: 2, maxRange: 2);
    private static readonly ItemData Javelin = TestData.Weapon(id: 3, maxRange: 2);
    private static readonly ItemData Tome = TestData.Weapon(id: 4, type: WeaponType.Fire, maxRange: 2);
    private static readonly ItemData LongTome = TestData.Weapon(id: 5, type: WeaponType.Fire, maxRange: 10);
    private static readonly ItemData Ballista = TestData.Weapon(id: 6, minRange: 3, maxRange: 10);
    private static readonly ItemData Staff = TestData.Weapon(id: 7, type: WeaponType.Staff);

    [Fact]
    public void HasWhatAnEnemyCanEnterToo() => AssertZone(
        [Foe(1, Sword)],
        [
            ".......",
            "...0...",
            ".......",
            ".......",
        ],
        [
            "  xxx  ",
            " xxxxx ",
            "  xxx  ",
            "   x   ",
        ]);

    [Fact]
    public void LeavesOutWhatIsTooNear() => AssertZone(
        [Foe(0, Bow)],
        [
            ".....",
            ".....",
            "..0..",
            ".....",
            ".....",
        ],
        [
            "  x  ",
            " x x ",
            "x   x",
            " x x ",
            "  x  ",
        ]);

    [Fact]
    public void JoinsThoseOfEveryEnemyAndNobodyElse() => AssertZone(
        [Foe(0, Sword), Foe(0, Javelin)],
        [
            "...........",
            ".0..a..n.p.",
            "...........",
            "......1....",
            "...........",
        ],
        [
            " x         ",
            "x x   x    ",
            " x   xxx   ",
            "    xx xx  ",
            "     xxx   ",
        ]);

    [Fact]
    public void StopsAtTerrainAndUnitsInTheWay()
    {
        string[] open = ["#.#########", "0..=f......", "#.#########"];
        // It gets to the forest with nothing left, and hits one tile farther.
        AssertZone([Foe(5, Sword)], open, ["xxxxx      ", "xxxxxx     ", "xxxxx      "]);
        string[] closed = ["#.#########", "0..p.......", "#.#########"];
        AssertZone([Foe(5, Sword)], closed, ["xxx        ", "xxxx       ", "xxx        "]);
    }

    [Fact]
    public void ChangesWhenAUnitOpensOrClosesTheWay()
    {
        var before = Draw([Foe(6, Sword)], "0.p....", "#######");
        var after = before.With(before.Units.Single(unit => unit.Army == ChapterData.PlayerArmy) with { Position = new Tile(6, 1) });

        Assert.DoesNotContain(new Tile(5, 1), ZoneOf(before));
        Assert.Contains(new Tile(5, 1), ZoneOf(after));
    }

    [Fact]
    public void SomeoneWithALongRangeWeaponStays()
    {
        AssertZone([Foe(6, Ballista)], ["0............."], ["   xxxxxxxx   "]);
        AssertZone([Foe(6, LongTome)], ["0............."], [" xxxxxxxxxx   "]);
    }

    [Fact]
    public void WhoCannotAttackDoesNotCount()
    {
        BattleUnit[] harmless =
        [
            Foe(3),
            Foe(3, Staff),
            Foe(3, TestData.Ring(6)),
            Foe(3, Tome with { Durability = 0 }),
            Foe(3, TestData.Weapon(id: 8, type: WeaponType.Bow)),
            Foe(3, Tome) with { Status = UnitStatus.Silence, StatusTurnsLeft = 2 },
            Foe(3, Sword) with { Status = UnitStatus.Sleep, StatusTurnsLeft = 2 },
            Foe(3, Sword) with { Status = UnitStatus.Sleep, StatusTurnsLeft = 1 },
            Foe(3, Sword) with { Status = UnitStatus.Captive },
            Foe(3, Sword) with { Status = UnitStatus.Cured, StatusTurnsLeft = 2 },
            Foe(3, Sword) with { Status = UnitStatus.Freelancer, StatusTurnsLeft = 2 },
        ];
        Assert.All(harmless, foe => Assert.Empty(ZoneOf(Draw([foe], ".....", "..0..", "....."))));

        // The silenced one still has a sword.
        AssertZone(
            [Foe(0, Tome, Sword) with { Status = UnitStatus.Silence, StatusTurnsLeft = 2 }], [".....", "..0..", "....."], ["  x  ", " x x ", "  x  "]);
    }

    /// <summary>These end as the phase of the unit begins, so it can act in it.</summary>
    [Theory]
    [InlineData(UnitStatus.Cured)]
    [InlineData(UnitStatus.Freelancer)]
    public void WhoIsBackInItsPhaseCounts(UnitStatus status)
    {
        var state = Draw([Foe(3, Sword) with { Status = status, StatusTurnsLeft = 1 }], ".....", "..0..", ".....");
        var runner = new BattleRunner(TestData.Combat, TestData.Terrain, TestData.HolyBlood, [Sword], new Misses());

        Assert.NotEmpty(ZoneOf(state));
        Assert.Equal(UnitStatus.Healthy, runner.Execute(state.WithPhase(1, ChapterData.PlayerArmy), new EndPhaseOrder()).State.Units.Single().Status);
    }

    [Fact]
    public void WhetherTheyActedDoesNotMatter()
    {
        var foe = Foe(2, Sword);

        Assert.Equal(
            ZoneOf(Draw([foe], ".....", "..0..", ".....")).Order(Comparer),
            ZoneOf(Draw([foe with { HasActed = true }], ".....", "..0..", ".....")).Order(Comparer));
    }

    /// <summary>
    /// On each tile, someone of the player stands in its turn. The rules accept some attack on them just when the tile is in the zone,
    /// which is also what the enemies have one by one.
    /// </summary>
    [Fact]
    public void IsWhereTheRulesLetSomeEnemyAttack()
    {
        var state = Draw(
            [Foe(3, Sword), Foe(2, Bow), Foe(4, Javelin), Foe(1, Tome, Sword), Foe(3, Sword, Bow), Foe(6, Ballista), Foe(3, Staff)],
            "..f=====..#...",
            ".#0=.a.f=.#.1.",
            "f.==p.#f=..#..",
            ".f.n.2..=.3#..",
            "..=====f..#...",
            "4#..6....p....",
            "..#...........");
        var (inside, outside) = (0, 0);
        foreach (var tile in Inner(state).Where(tile => state.UnitAt(tile) is null))
        {
            var target = TestData.Unit(state.NextUnitId, Sword) with { Position = tile, Hp = 80 };
            var there = state.WithArrival(target).WithPhase(1, Foes);
            var foes = there.Units.Where(unit => unit.Army == Foes).ToArray();
            var zone = ZoneOf(there);

            var hitters = foes.Where(foe => CanHit(there, foe, target.Id)).Select(foe => foe.Id).ToArray();

            Assert.True(zone.Contains(tile) == hitters.Length > 0, $"{tile}: {string.Join(", ", hitters)}");
            Assert.Equal(hitters, foes.Where(foe => DangerZone.Of(there, foe.Id, TestData.Terrain, TestData.HolyBlood).Contains(tile)).Select(foe => foe.Id));
            Assert.Equal(
                zone.Order(Comparer),
                foes.SelectMany(foe => DangerZone.Of(there, foe.Id, TestData.Terrain, TestData.HolyBlood)).Distinct().Order(Comparer));
            (inside, outside) = hitters.Length > 0 ? (inside + 1, outside) : (inside, outside + 1);
        }

        Assert.True(inside > 20 && outside > 5, $"{inside} inside, {outside} outside");
    }

    /// <summary>What <see cref="MovementRange"/> marks to attack is always in it, and all the rest is where the enemy can go.</summary>
    [Fact]
    public void HasAllThatTheRangeOfOneUnitMarks()
    {
        var state = Draw([Foe(4, Sword, Bow)], "..f=....", ".#.=.#..", "...0.f..", ".p..#...", "........");
        var id = state.Units.Single(unit => unit.Army == Foes).Id;
        var range = MovementRange.Of(state, id, TestData.Terrain, TestData.HolyBlood);
        var zone = ZoneOf(state);

        Assert.All(Inner(state), tile => Assert.Equal(range.CanAttack(tile), zone.Contains(tile) && range.MovementLeftAt(tile) is null));
        Assert.Contains(Inner(state), tile => range.CanAttack(tile));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WhoGuardsACastleStaysAndReachesItsGate(bool hasSword)
    {
        var state = Castles(Foe(6, hasSword ? Sword : Bow) with { Position = new Tile(9, 3) });
        var zone = ZoneOf(state);

        Assert.Contains(new Tile(9, 5), zone);
        Assert.Equal(hasSword, zone.Contains(new Tile(9, 4)));
        Assert.Equal(hasSword ? 5 : 8, zone.Count);
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(1, false)] // It does not get to the gate
    public void WhoGetsToTheGateReachesWhoGuardsTheCastle(int movement, bool expected)
    {
        var foe = Foe(movement, Sword) with { Position = new Tile(6, 5) };
        // Also if nobody is there yet.
        foreach (var guard in new[] { [TestData.Unit(9, Sword) with { Position = new Tile(3, 3) }], Array.Empty<BattleUnit>() })
        {
            Assert.Equal(expected, ZoneOf(Castles([foe, .. guard])).Contains(new Tile(3, 3)));
        }

        // Someone at the gate closes the way.
        Assert.DoesNotContain(new Tile(3, 3), ZoneOf(Castles(foe, TestData.Unit(9, Sword) with { Position = new Tile(3, 5) })));
        // Nor is it theirs to attack once it is their own.
        Assert.DoesNotContain(new Tile(3, 3), ZoneOf(Castles(foe).WithCastleOwner(Home, Foes)));
    }

    private static bool CanHit(BattleState state, BattleUnit foe, int targetId)
    {
        var runner = new BattleRunner(TestData.Combat, TestData.Terrain, TestData.HolyBlood, [Sword, Bow, Javelin, Tome, LongTome, Ballista, Staff], new Misses());
        foreach (var tile in Inner(state))
        {
            if (state.UnitAt(tile) is { } other && other.Id != foe.Id)
            {
                continue;
            }

            for (var slot = 0; slot < foe.Inventory.Length; slot++)
            {
                try
                {
                    runner.Execute(state, new AttackOrder(foe.Id, tile, slot, targetId));
                    return true;
                }
                catch (InvalidOrderException)
                {
                }
            }
        }

        return false;
    }

    /// <summary>How the attacks end does not matter here.</summary>
    private sealed class Misses : IRandomNumbers
    {
        public int Next() => 99;
    }

    private static void AssertZone(BattleUnit[] foes, string[] battlefield, string[] expected)
    {
        var state = Draw(foes, battlefield);
        var zone = ZoneOf(state);
        Assert.All(zone, tile => Assert.Contains(tile, Inner(state)));
        Assert.Equal(expected, Inner(state).GroupBy(tile => tile.Y, tile => zone.Contains(tile) ? 'x' : ' ').Select(row => string.Concat(row)));
    }

    private static IReadOnlySet<Tile> ZoneOf(BattleState state) => DangerZone.Of(state, TestData.Terrain, TestData.HolyBlood);

    private static Comparer<Tile> Comparer => Comparer<Tile>.Create((one, other) => (one.Y, one.X).CompareTo((other.Y, other.X)));

    private static IEnumerable<Tile> Inner(BattleState state) =>
        from y in Enumerable.Range(1, state.Map.Height - 2)
        from x in Enumerable.Range(1, state.Map.Width - 2)
        select new Tile(x, y);

    private static BattleUnit Foe(int movement, params ItemData[] items)
    {
        var unit = TestData.Unit(0, items);
        return unit with
        {
            Army = Foes,
            Hp = 80,
            Class = TestData.Class((WeaponType.Sword, WeaponRank.A), (WeaponType.Fire, WeaponRank.A), (WeaponType.Staff, WeaponRank.A)) with
            {
                Movement = movement,
            },
        };
    }

    private static BattleState Draw(BattleUnit[] foes, params string[] rows)
    {
        var terrain = Enumerable.Range(0, rows.Length + 2).Select(_ => Enumerable.Repeat(1, rows[0].Length + 2).ToArray()).ToArray();
        var units = new List<BattleUnit>();
        for (var y = 0; y < rows.Length; y++)
        {
            for (var x = 0; x < rows[y].Length; x++)
            {
                var (tile, drawn) = (new Tile(x + 1, y + 1), rows[y][x]);
                terrain[tile.Y][tile.X] = drawn switch { '=' => 0, 'f' => 2, '#' => Wall, _ => 1 };
                BattleUnit? unit = char.IsDigit(drawn) ? foes[drawn - '0']
                    : drawn switch { 'p' => TestData.Unit(), 'a' => TestData.Unit(0, Sword) with { Army = 2 }, 'n' => TestData.Unit(0, Sword) with { Army = 3 }, _ => null };
                if (unit is not null)
                {
                    units.Add(unit with { Id = units.Count, Position = tile });
                }
            }
        }

        return new BattleState(new BattleMap(terrain), Armies, units);
    }

    /// <summary>The castle of the player at (3, 3) and that of the enemies at (9, 3), with walls between each one and its gate.</summary>
    private static BattleState Castles(params BattleUnit[] units)
    {
        string[] rows = ["#############", "#############", "#############", "###.#####.###", "#############", "#...........#", "#############"];
        return new BattleState(
            new BattleMap([.. rows.Select(row => row.Select(drawn => drawn == '#' ? Wall : 1).ToArray())]),
            Armies,
            units.Select((unit, id) => unit with { Id = id }),
            [new(Home, LocationKind.Castle, "城", 3, 3), new(FoesCastle, LocationKind.Castle, "城", 9, 3)]);
    }
}
