using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;

namespace Fe4.Core.Tests;

/// <summary>Unit 0 is the player's, has a Heal staff and is at (7, 5) on a plain. Unit 1 is hurt, next to it.</summary>
public sealed class HealingTests
{
    private const int Player = 0;
    private const int Foes = 1;
    private const int Friends = 2;
    private const int Neutrals = 3;
    private const int Home = 0;
    private const int Plain = 1;
    private const int CastleTerrain = 9;

    private static readonly Tile Start = new(7, 5);
    private static readonly Tile Beside = new(8, 5);

    /// <summary>The player's castle is two tiles above.</summary>
    private static readonly Tile Gate = new(3, 3);
    private static readonly Tile Post = new(3, 1);

    private static readonly ItemData BrokenStaff = TestData.Weapon(id: 9, type: WeaponType.Staff, durability: 0);
    private static readonly ItemData Staff =
        TestData.Weapon(id: 1, type: WeaponType.Staff) with { StaffEffectId = 1, Cost = 5000, BrokenItemId = 9 };
    private static readonly ItemData OtherStaff = Staff with { Id = 2, StaffEffectId = 2 };
    private static readonly ItemData Sword = TestData.Weapon(id: 3);

    private static readonly ClassData Healer = TestData.Class((WeaponType.Staff, WeaponRank.C), (WeaponType.Sword, WeaponRank.C));

    [Fact]
    public void HealsByItsMagicAndTenMoreAndLearns()
    {
        // Its magic is 10 of the class and 5 of its own.
        var state = Battle(Unit(0, Start, Staff), Hurt(1, new Tile(8, 6)));

        var result = Execute(state, new HealOrder(0, new Tile(8, 5), 0, 1));

        Assert.Equal(
            [
                new StaffUsed(0, 0, 1), new UnitHealed(1, 5, 30, HealingSource.Staff, 0), new ExperienceGained(0, 15), new ActionEnded(0),
            ],
            result.Events.Skip(1));
        Assert.IsType<UnitMoved>(result.Events[0]);
        Assert.Equal((30, false), (result.State.Unit(1).Hp, result.State.Unit(1).HasActed));
        var healer = result.State.Unit(0);
        Assert.Equal((49, 15, true, new Tile(8, 5)), (healer.Inventory[0].UsesLeft, healer.Experience, healer.HasActed, healer.Position));
    }

    [Fact]
    public void NobodyGoesOverItsHp()
    {
        var state = Battle(Unit(0, Start, Staff), Hurt(1, Beside) with { Hp = 39 });

        Assert.Equal(40, Execute(state, new HealOrder(0, Start, 0, 1)).State.Unit(1).Hp);
    }

    /// <summary>For the original, the staff is already broken when it looks at what it does.</summary>
    [Fact]
    public void LastUseHealsTwiceAndBreaksTheStaff()
    {
        var healer = Unit(0, Start, Sword, Staff) with { EquippedSlot = 0 };
        healer = healer with { Inventory = healer.Inventory.SetItem(1, new InventoryItem(Staff, 1)) };
        var target = Hurt(1, Beside) with { PersonalStats = TestData.All(5) with { Hp = 80 } };
        var state = Battle(healer, target);

        var result = Execute(state, new HealOrder(0, Start, 1, 1));

        Assert.Equal(55, result.State.Unit(1).Hp);
        Assert.Equal(55, Assert.Single(Choices(state).HealsFrom(Start)).HpAfter);
        // It teaches as much as any other.
        Assert.Equal(
            [
                new StaffUsed(0, 1, 1), new UnitHealed(1, 5, 55, HealingSource.Staff, 0), new WeaponBroke(0, 1),
                new ExperienceGained(0, 15), new ActionEnded(0),
            ],
            result.Events);
        var after = result.State.Unit(0);
        Assert.Equal(new InventoryItem(BrokenStaff, 0, Unbroken: Staff), after.Inventory[1]);
        Assert.Equal(0, after.EquippedSlot);
        Assert.Empty(Healing.StavesOf(after, TestData.HolyBlood));
    }

    [Fact]
    public void StavesOfTheOtherArmiesDoNotWearOut()
    {
        var healer = Unit(0, Start, Staff) with { Army = Friends };
        healer = healer with { Inventory = [new InventoryItem(Staff, 1)] };

        var result = Execute(Battle(healer, Hurt(1, Beside)).WithPhase(1, Friends), new HealOrder(0, Start, 0, 1));

        Assert.Equal((30, 1, 0), (result.State.Unit(1).Hp, result.State.Unit(0).Inventory[0].UsesLeft, result.State.Unit(0).Experience));
    }

    [Fact]
    public void ParagonLearnsTwiceAndLevelsUp()
    {
        var healer = Unit(0, Start, Staff) with { Experience = 80 };
        healer = healer with
        {
            Class = Healer with { Skills = [Skill.Paragon] },
            Character = healer.Character with { PersonalGrowths = TestData.Zero },
        };

        var result = Execute(Battle(healer, Hurt(1, Beside)), new HealOrder(0, Start, 0, 1));

        Assert.Equal((2, 10), (result.State.Unit(0).Level, result.State.Unit(0).Experience));
        Assert.Contains(new LevelGained(0, 2, TestData.Zero), result.Events);
    }

    [Fact]
    public void WhoHasCantoMovesAgainButDoesNothingElse()
    {
        var healer = Unit(0, Start, Staff) with { Class = Healer with { Skills = [Skill.Canto] } };
        var state = Battle(healer, Hurt(1, new Tile(8, 6)), Hurt(2, new Tile(7, 4)));

        var result = Execute(state, new HealOrder(0, Beside, 0, 1));

        Assert.Equal(new CantoStarted(0), result.Events[^1]);
        // It had 60 and a step takes 10.
        Assert.Equal((50, false), (result.State.Unit(0).CantoMovement, result.State.Unit(0).HasActed));
        AssertRejected("cannot attack or use staves", result.State, new HealOrder(0, Start, 0, 2));
        Assert.Empty(Choices(result.State).HealsFrom(Start));
        Assert.Empty(Choices(result.State).HealsOn(2));
    }

    [Fact]
    public void WhoHealsAtItsGateStillHasToGoIn()
    {
        var state = Battle(Unit(0, new Tile(3, 4), Staff), Hurt(1, new Tile(4, 3)));

        var result = Execute(state, new HealOrder(0, Gate, 0, 1));

        Assert.Equal(new StoppedAtHomeGate(0), result.Events[^1]);
        Assert.Equal(30, result.State.Unit(1).Hp);

        var hurtAgain = result.State.With(Hurt(1, new Tile(4, 3)));
        Assert.Empty(Choices(hurtAgain).HealsFrom(Gate));
        AssertRejected("must go in", hurtAgain, new HealOrder(0, Gate, 0, 1));
    }

    [Fact]
    public void WhoGuardsACastleHealsFromItsPost()
    {
        var state = Battle(Unit(0, Post, Staff), Hurt(1, new Tile(4, 1)), Hurt(2, Gate));

        Assert.Equal([new(Post, 0, 1, 30)], Choices(state).HealsFrom(Post));
        var result = Execute(state, new HealOrder(0, Post, 0, 1));

        Assert.Equal((30, true, Post), (result.State.Unit(1).Hp, result.State.Unit(0).HasActed, result.State.Unit(0).Position));
        // The gate is two tiles below.
        AssertRejected("does not reach", state, new HealOrder(0, Post, 0, 2));
    }

    [Fact]
    public void InsideTheCastleTheDistanceDoesNotMatterAndNobodyMovesAgain()
    {
        var healer = AtHome(Unit(0, Gate, Staff)) with { Class = Healer with { Skills = [Skill.Canto] } };
        var state = Battle(healer, AtHome(Hurt(1, Gate)), AtHome(Unit(2, Gate)), Hurt(3, new Tile(3, 4)));

        Assert.Equal([new(Gate, 0, 1, 30)], Healing.ChoicesInside(state, healer, TestData.HolyBlood));
        var result = Execute(state, new HealOrder(0, Gate, 0, 1));

        Assert.Equal(
            [
                new StaffUsed(0, 0, 1), new UnitHealed(1, 5, 30, HealingSource.Staff, 0), new ExperienceGained(0, 15), new ActionEnded(0),
            ],
            result.Events);
        var after = result.State.Unit(0);
        Assert.Equal((true, Home, null, 49), (after.HasActed, after.InsideCastle, after.CantoMovement, after.Inventory[0].UsesLeft));
        Assert.Equal((30, Home), (result.State.Unit(1).Hp, result.State.Unit(1).InsideCastle));

        var silenced = healer with { Status = UnitStatus.Silence };
        Assert.Empty(Healing.ChoicesInside(state, silenced, TestData.HolyBlood));
        AssertRejected("silenced", state.With(silenced), new HealOrder(0, Gate, 0, 1));

        // It has to go out for whoever is outside, and nobody outside reaches those inside.
        AssertRejected("does not reach", state, new HealOrder(0, new Tile(3, 5), 0, 1));
        Assert.Empty(Healing.ChoicesInside(result.State, after, TestData.HolyBlood));
        AssertRejected("does not reach", state.With(healer with { InsideCastle = null }), new HealOrder(0, Gate, 0, 1));
    }

    [Fact]
    public void WhoCannotHeal()
    {
        var stay = new HealOrder(0, Start, 0, 1);
        var (healer, hurt) = (Unit(0, Start, Staff), Hurt(1, Beside));

        AssertRejected("silenced", Battle(healer with { Status = UnitStatus.Silence }, hurt), stay);
        AssertRejected("is asleep", Battle(healer with { Status = UnitStatus.Sleep }, hurt), stay);
        AssertRejected("cannot heal with", Battle(healer with { Class = TestData.Class() }, hurt), stay);
        AssertRejected("cannot heal with", Battle(Unit(0, Start, BrokenStaff), hurt), stay);
        AssertRejected("cannot heal with", Battle(Unit(0, Start, OtherStaff), hurt), stay);
        AssertRejected("cannot heal with", Battle(Unit(0, Start, Sword), hurt), stay);
        AssertRejected("none in place 1", Battle(healer, hurt), stay with { Slot = 1 });
        AssertRejected("no other", Battle(healer with { Hp = 5 }, hurt), stay with { TargetId = 0 });
        AssertRejected("no other", Battle(healer, hurt), stay with { TargetId = 8 });
        AssertRejected("all its HP", Battle(healer, Unit(1, Beside)), stay);
        AssertRejected("not on the side", Battle(healer, hurt with { Army = Foes }), stay);
        AssertRejected("not on the side", Battle(healer, hurt with { Army = Neutrals }), stay);
        AssertRejected("does not reach", Battle(healer, hurt with { Position = new Tile(8, 6) }), stay);
        Assert.Equal(30, Execute(Battle(healer, hurt with { Army = Friends }), stay).State.Unit(1).Hp);
    }

    /// <summary>On every tile, the choices are the orders that the rules accept, and end as they say.</summary>
    [Fact]
    public void ChoicesAreTheOrdersThatTheRulesAccept()
    {
        var healer = Unit(0, Start, Sword, OtherStaff, Staff);
        BattleUnit[] others =
        [
            Hurt(1, Beside), Hurt(2, new Tile(7, 4)) with { Army = Friends }, Hurt(3, new Tile(5, 5)) with { Army = Foes },
            Unit(4, new Tile(6, 7)), Hurt(5, new Tile(10, 7)) with { Hp = 39 }, Hurt(6, Post), AtHome(Hurt(7, Gate)),
        ];
        var found = 0;
        foreach (var unit in new[]
            {
                healer, healer with { Hp = 5 }, healer with { Status = UnitStatus.Silence }, healer with { CantoMovement = 20 },
                AtHome(healer with { Position = Gate }),
            })
        {
            var state = Battle([unit, .. others]);
            var choices = Choices(state);
            foreach (var tile in from y in Enumerable.Range(0, 10) from x in Enumerable.Range(0, 15) select new Tile(x, y))
            {
                var accepted =
                    from slot in Enumerable.Range(0, 3)
                    from other in others
                    where other.InsideCastle is null
                    let hp = HpAfter(state, new HealOrder(0, tile, slot, other.Id))
                    where hp is not null
                    select new HealChoice(tile, slot, other.Id, hp.Value);
                var expected = accepted.ToHashSet();
                Assert.Equal(expected, choices.HealsFrom(tile).ToHashSet());
                found += expected.Count;
            }
        }

        Assert.NotEqual(0, found);

        static int? HpAfter(BattleState state, HealOrder order)
        {
            try
            {
                return Execute(state, order).State.Unit(order.TargetId).Hp;
            }
            catch (InvalidOrderException)
            {
                return null;
            }
        }
    }

    [Fact]
    public void TargetsGoAroundFromAbove()
    {
        var state = Battle(
            Unit(0, Start, Staff), Hurt(1, new Tile(6, 5)), Hurt(2, new Tile(7, 6)), Hurt(3, Beside), Hurt(4, new Tile(7, 4)));

        Assert.Equal([4, 3, 2, 1], Choices(state).HealsFrom(Start).Select(heal => heal.TargetId));
    }

    [Fact]
    public void HealsFromTheTileThatTakesTheLeastMovement()
    {
        var state = Battle(Unit(0, Start, Staff), Hurt(1, new Tile(10, 5)), Hurt(2, new Tile(4, 3)), Hurt(3, new Tile(14, 9)));

        Assert.Equal([new(new Tile(9, 5), 0, 1, 30)], Choices(state).HealsOn(1));
        // Its gate is not the first choice.
        Assert.NotEqual(Gate, Assert.Single(Choices(state).HealsOn(2)).Destination);
        Assert.Empty(Choices(state).HealsOn(3));
    }

    private static void AssertRejected(string problem, BattleState state, Order order) =>
        Assert.Contains(problem, Assert.Throws<InvalidOrderException>(() => Execute(state, order)).Message);

    /// <summary>A level takes eight numbers. Healing takes none, so anything else would end them.</summary>
    private static OrderResult Execute(BattleState state, Order order) => new BattleRunner(
        TestData.Combat, TestData.Terrain, TestData.HolyBlood, [Staff, BrokenStaff, OtherStaff, Sword], new FixedNumbers(NoGrowth))
        .Execute(state, order);

    private static readonly int[] NoGrowth = [99, 99, 99, 99, 99, 99, 99, 99];

    private static UnitChoices Choices(BattleState state) => new(
        state,
        0,
        TestData.Terrain,
        TestData.HolyBlood,
        new BattleForecaster(TestData.Combat, TestData.Terrain, TestData.HolyBlood, []));

    private static BattleUnit AtHome(BattleUnit unit) => unit with { InsideCastle = Home, Position = Gate };

    private static BattleUnit Hurt(int id, Tile tile) => Unit(id, tile) with { Hp = 5 };

    private static BattleUnit Unit(int id, Tile tile, params ItemData[] items) => TestData.Unit(id, items) with
    {
        Character = TestData.Character(90 + id),
        Class = Healer,
        Position = tile,
        PersonalStats = TestData.All(5) with { Hp = 40 },
        Hp = 40,
    };

    private static BattleState Battle(params BattleUnit[] units)
    {
        var terrains = new int[MapData.TileCount];
        (terrains[1], terrains[2]) = (Plain, CastleTerrain);
        var tiles = Enumerable.Range(0, 10).Select(_ => Enumerable.Repeat(1, 15).ToArray()).ToArray();
        tiles[Post.Y][Post.X] = 2;
        ArmyData[] armies =
        [
            new("味方", Home, [Allegiance.Own, Allegiance.Enemy, Allegiance.Allied, Allegiance.Neutral]),
            new("敵", null, [Allegiance.Enemy, Allegiance.Own, Allegiance.Enemy, Allegiance.Neutral]),
            new("友", null, [Allegiance.Allied, Allegiance.Enemy, Allegiance.Own, Allegiance.Neutral]),
            new("中", null, [Allegiance.Neutral, Allegiance.Neutral, Allegiance.Neutral, Allegiance.Own]),
        ];
        return new BattleState(
            BattleMap.From(new MapData(15, 10, tiles, tiles.Select(row => new int[row.Length]).ToArray(), terrains, new TileAnimation(1, 1, []))),
            armies,
            units,
            [new LocationData(Home, LocationKind.Castle, "城", Post.X, Post.Y)])
            .WithPhase(1, Player);
    }
}
