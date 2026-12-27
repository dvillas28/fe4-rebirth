using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;

namespace Fe4.Core.Tests;

/// <summary>
/// Unit 0, of the player, attacks unit 1, an unarmed enemy. Unless a test changes something, both are at level 10, the
/// strike hits and takes 10 HP, and no stat grows.
/// </summary>
/// <remarks>Every test fails if the fight asks for more or fewer numbers than the ones it is given.</remarks>
public sealed class ExperienceTests
{
    private const int Hits = 0;
    private const int Misses = 99;

    private static readonly ItemData Sword = Weapon();
    private static readonly ItemData ParagonRing = TestData.Ring(0, id: 60) with { Skills = [Skill.Paragon] };

    private static readonly BattleUnit Player = Unit(0, 0, new Tile(5, 5), Sword);
    private static readonly BattleUnit Enemy = Unit(1, 1, new Tile(6, 5));

    [Theory]
    [InlineData(10, 10, 10)]
    [InlineData(10, 13, 13)]
    [InlineData(10, 3, 3)]
    [InlineData(20, 10, 0)]
    [InlineData(25, 10, 0)]
    public void AStrikeIsWorthTenAndTheDifferenceOfLevels(int level, int enemyLevel, int gained) => Assert.Equal(
        gained, Fight(Player with { Level = level }, Enemy with { Level = enemyLevel }, Hits).State.Unit(0).Experience);

    [Theory]
    [InlineData(10, 10, 30)]
    [InlineData(10, 13, 36)]
    [InlineData(20, 10, 10)]
    [InlineData(29, 1, 0)]
    public void ADefeatIsWorthThirtyAndTwiceTheDifference(int level, int enemyLevel, int gained) => Assert.Equal(
        gained,
        Fight(Player with { Level = level }, Enemy with { Level = enemyLevel, Hp = 10 }, Hits).State.Unit(0).Experience);

    [Fact]
    public void AMissTeachesNothing()
    {
        var result = Fight(Player, Enemy, Misses);

        Assert.Equal(0, result.State.Unit(0).Experience);
        Assert.Empty(result.Events.OfType<ExperienceGained>());
    }

    [Fact]
    public void OnlyTheLastStrikeThatHitsCounts()
    {
        var player = Player with { Inventory = [new(Weapon(WeaponTrait.Brave), 50)] };

        Assert.Equal(10, Fight(player, Enemy, Hits, Hits).State.Unit(0).Experience);
        Assert.Equal(10, Fight(player, Enemy, Hits, Misses).State.Unit(0).Experience);
        Assert.Equal(30, Fight(player, Enemy with { Hp = 20 }, Hits, Hits).State.Unit(0).Experience);
    }

    [Fact]
    public void HelTeachesNothing() => Assert.Equal(
        0,
        Fight(Player with { Inventory = [new(Weapon(WeaponTrait.Hel), 50)] }, Enemy, Hits).State.Unit(0).Experience);

    [Fact]
    public void WhoIsAttackedAlsoLearns()
    {
        var enemy = Enemy with { Inventory = Player.Inventory, EquippedSlot = 0 };

        var result = Execute(State(Player, enemy).WithPhase(1, 1), new AttackOrder(1, enemy.Position, 0, 0), Hits, Hits);

        Assert.Equal((10, 0), (result.State.Unit(0).Experience, result.State.Unit(1).Experience));
        Assert.Equal(new ExperienceGained(0, 10), Assert.Single(result.Events.OfType<ExperienceGained>()));
    }

    [Fact]
    public void AlliesAndBossesDoNotLearn()
    {
        var ally = State(Player with { Army = 2 }, Enemy).WithPhase(1, 2);
        Assert.Equal(0, Execute(ally, new AttackOrder(0, Player.Position, 0, 1), Hits).State.Unit(0).Experience);

        var boss = Player with { Character = Player.Character with { Kind = CharacterKind.Holy } };
        Assert.Equal(0, Fight(boss, Enemy, Hits).State.Unit(0).Experience);
    }

    [Fact]
    public void ParagonDoublesItUpTo100()
    {
        var gifted = Player with { Character = Player.Character with { Skills = [Skill.Paragon] } };
        Assert.Equal(20, Fight(gifted, Enemy, Hits).State.Unit(0).Experience);
        // 30 + 2 x 15 is 60, and the double would be 120.
        var result = Fight(gifted with { Level = 5 }, Enemy with { Level = 20, Hp = 10 }, [Hits, .. NoGrowth]);
        Assert.Contains(new ExperienceGained(0, 100), result.Events);
        Assert.Equal((6, 0), (result.State.Unit(0).Level, result.State.Unit(0).Experience));

        var bearer = Player with { Inventory = Player.Inventory.Add(new(ParagonRing, null)) };
        Assert.Equal(20, Fight(bearer, Enemy, Hits).State.Unit(0).Experience);
    }

    [Fact]
    public void ARingThatWasJustObtainedDoesNotHelp()
    {
        var enemy = Enemy with
        {
            Hp = 10,
            Character = Enemy.Character with { DropItemId = ParagonRing.Id, DropId = 7 },
        };

        var result = Fight(Player, enemy, Hits);

        Assert.Contains(new ItemObtained(0, ParagonRing), result.Events);
        Assert.Equal(7, result.State.Unit(0).Inventory[^1].Number);
        Assert.Equal(30, result.State.Unit(0).Experience);
    }

    [Fact]
    public void TheRestOfTheExperienceIsKept()
    {
        var almost = Fight(Player with { Experience = 89 }, Enemy, Hits).State.Unit(0);
        Assert.Equal((10, 99), (almost.Level, almost.Experience));

        var result = Fight(Player with { Experience = 95 }, Enemy, [Hits, .. NoGrowth]);
        Assert.Equal((11, 5), (result.State.Unit(0).Level, result.State.Unit(0).Experience));
        Assert.Contains(new ExperienceGained(0, 10), result.Events);
        Assert.Contains(new LevelGained(0, 11, TestData.Zero), result.Events);
    }

    [Fact]
    public void NothingIsKeptAtLevel30()
    {
        var result = Fight(Player with { Level = 29, Experience = 95 }, Enemy with { Level = 29 }, [Hits, .. NoGrowth]);

        Assert.Equal((30, 0), (result.State.Unit(0).Level, result.State.Unit(0).Experience));
        Assert.Contains(new ExperienceGained(0, 5), result.Events);

        Assert.Empty(Fight(Player with { Level = 30 }, Enemy with { Level = 30 }, Hits).Events.OfType<ExperienceGained>());
    }

    [Fact]
    public void StatsAreRolledInTheOriginalOrder()
    {
        // Luck goes before defense and resistance.
        Stats[] inOrder =
        [
            TestData.Zero with { Hp = 1 },
            TestData.Zero with { Strength = 1 },
            TestData.Zero with { Magic = 1 },
            TestData.Zero with { Skill = 1 },
            TestData.Zero with { Speed = 1 },
            TestData.Zero with { Luck = 1 },
            TestData.Zero with { Defense = 1 },
            TestData.Zero with { Resistance = 1 },
        ];

        for (var roll = 0; roll < inOrder.Length; roll++)
        {
            int[] luck = [.. Enumerable.Range(0, inOrder.Length).Select(other => other == roll ? 49 : 50)];
            Assert.Equal(inOrder[roll], Gains(TestData.All(50), luck));
        }
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(99, 98, 1)]
    [InlineData(99, 99, 0)]
    [InlineData(100, 0, 1)]
    [InlineData(130, 29, 2)]
    [InlineData(130, 30, 1)]
    [InlineData(250, 99, 2)]
    public void AGrowthOf100IsSureAndTheRestIsLuck(int growth, int luck, int gained) => Assert.Equal(
        TestData.All(gained), Gains(TestData.All(growth), [.. Enumerable.Repeat(luck, 8)]));

    [Theory]
    [InlineData(false, 44, 1)]
    [InlineData(false, 45, 0)]
    [InlineData(true, 49, 1)]
    [InlineData(true, 50, 0)]
    public void HolyBloodHelpsToGrowAndTwiceIfMajor(bool isMajor, int luck, int gained)
    {
        // It has to be more than one bloodline to see that they add up.
        HolyBlood[] blood = [new(HolyBloodline.Baldr, isMajor), new(HolyBloodline.Naga, IsMajor: false)];
        var player = Growing(TestData.All(38));
        player = player with { Character = player.Character with { HolyBlood = blood } };

        var result = Fight(player, Enemy, [Hits, .. Enumerable.Repeat(luck, 8)]);

        Assert.Equal(TestData.All(gained), Assert.Single(result.Events.OfType<LevelGained>()).Gains);
    }

    [Fact]
    public void NoStatGoesOverItsCap()
    {
        var player = Growing(TestData.All(200)) with { PersonalStats = new Stats(79, 14, 15, 13, 14, 14, 14, 29) };

        var result = Fight(player, Enemy, [Hits, .. NoGrowth]);

        Assert.Equal(new Stats(80, 15, 15, 15, 15, 15, 15, 30), result.State.Unit(0).PersonalStats);
        // What it really gained, not the 2 points that it rolled.
        Assert.Equal(
            new Stats(1, 1, 0, 2, 1, 1, 1, 1), Assert.Single(result.Events.OfType<LevelGained>()).Gains);
    }

    [Fact]
    public void ALevelDoesNotHeal()
    {
        var player = Growing(TestData.All(100)) with { Hp = 20 };
        player = player with { PersonalStats = player.PersonalStats! with { Hp = 40 } };

        var after = Fight(player, Enemy, [Hits, .. NoGrowth]).State.Unit(0);

        Assert.Equal((20, 41), (after.Hp, UnitStats.MaxHp(after)));
    }

    [Fact]
    public void AMissingGrowthIsAnError()
    {
        var player = Growing(TestData.Zero);
        player = player with { Character = player.Character with { PersonalGrowths = null } };

        Assert.Contains(
            "Run the extractor again", Assert.Throws<InvalidOperationException>(() => Fight(player, Enemy, Hits)).Message);
    }

    /// <summary>What the eight stats ask for. No growth rate below 100 works with it.</summary>
    private static int[] NoGrowth => [.. Enumerable.Repeat(99, 8)];

    private static Stats Gains(Stats growths, params int[] luck) =>
        Assert.Single(Fight(Growing(growths), Enemy, [Hits, .. luck]).Events.OfType<LevelGained>()).Gains;

    /// <summary>About to gain a level.</summary>
    private static BattleUnit Growing(Stats growths) => Player with
    {
        Experience = 95,
        PersonalStats = TestData.All(1),
        Character = Player.Character with { PersonalGrowths = growths },
    };

    private static OrderResult Fight(BattleUnit player, BattleUnit enemy, params int[] luck) =>
        Execute(State(player, enemy), new AttackOrder(0, player.Position, 0, 1), luck);

    private static OrderResult Execute(BattleState state, AttackOrder order, params int[] luck)
    {
        var numbers = new FixedNumbers(luck);
        var runner = new BattleRunner(
            TestData.Combat, TestData.Terrain, Blood, [Sword, ParagonRing], numbers);
        var result = runner.Execute(state, order);
        Assert.Equal(0, numbers.Left);
        return result;
    }

    /// <summary>Baldr gives 5 of growth, and Naga, 2.</summary>
    private static HolyBloodData Blood => new(
    [
        .. TestData.HolyBlood.Bloodlines.Select(row => row with
        {
            Growths = TestData.All(row.Bloodline switch { HolyBloodline.Baldr => 5, HolyBloodline.Naga => 2, _ => 0 }),
        }),
    ]);

    private static ItemData Weapon(WeaponTrait trait = WeaponTrait.None)
    {
        var item = TestData.Weapon(trait: trait);
        return item with { Weapon = item.Weapon! with { Might = 10, Accuracy = 70, Weight = 3 } };
    }

    private static BattleUnit Unit(int id, int army, Tile position, params ItemData[] items) =>
        TestData.Unit(id, items) with
        {
            // Out of the way of the characters that the rules name.
            Character = TestData.Character(90 + id) with { PersonalGrowths = TestData.Zero },
            Level = 10,
            PersonalStats = TestData.All(1) with { Hp = 80 },
            Hp = 80,
            Army = army,
            Position = position,
            EquippedSlot = items.Length == 0 ? null : 0,
        };

    /// <summary>In the player's phase. The army 2 is the player's ally.</summary>
    private static BattleState State(params BattleUnit[] units)
    {
        const int Side = 13;
        ArmyData[] armies =
        [
            new(null, null, [Allegiance.Own, Allegiance.Enemy, Allegiance.Allied]),
            new(null, null, [Allegiance.Enemy, Allegiance.Own, Allegiance.Enemy]),
            new(null, null, [Allegiance.Allied, Allegiance.Enemy, Allegiance.Own]),
        ];
        return new BattleState(
            new BattleMap(Enumerable.Range(0, Side).Select(_ => new int[Side]).ToArray()), armies, units, turn: 1);
    }
}
