using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;

namespace Fe4.Core.Tests;

public sealed class UnitSheetTests
{
    private const int Lord = 1;
    private const int Friend = 2;
    private const int Drop = 7;

    private static readonly ItemData Ring = TestData.Ring(1);

    private static readonly BattleUnit Known = Unit(0, Friend) with
    {
        Experience = 40,
        Gold = 300,
        LoverId = Lord,
        TalkTargetId = Lord,
        Inventory = [new InventoryItem(TestData.Weapon(), 20, Kills: 3), new InventoryItem(Ring, null)],
        EquippedSlot = 0,
        Status = UnitStatus.Sleep,
        StatusTurnsLeft = 2,
    };

    [Fact]
    public void ThePlayerKnowsAllOfItsUnits()
    {
        var sheet = SheetOf(Known, Unit(1, Lord));

        Assert.True(sheet.IsOwn);
        Assert.Equal((40, Lord, Lord, 2), (sheet.Experience, sheet.LoverId, sheet.TalkTargetId, sheet.StatusTurnsLeft));
        Assert.Equal((20, 3), (sheet.Items[0].UsesLeft, sheet.Items[0].Kills));
        Assert.Equal((true, false), (sheet.Items[0].IsEquipped, sheet.Items[1].IsEquipped));
        Assert.Same(Known.Inventory[0].Item, sheet.Weapon);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void ThereIsLessOfOtherArmies(int army)
    {
        var sheet = SheetOf(Known with { Army = army }, Unit(1, Lord));

        Assert.False(sheet.IsOwn);
        Assert.Equal((null, null, null), (sheet.Experience, sheet.LoverId, sheet.TalkTargetId));
        Assert.All(sheet.Items, item => Assert.Equal((null, null), (item.UsesLeft, item.Kills)));
        // The rest is there.
        Assert.Equal(2, sheet.StatusTurnsLeft);
        Assert.Equal(300, sheet.Unit.Gold);
        Assert.Same(Known.Inventory[0].Item, sheet.Weapon);
    }

    [Theory]
    [InlineData(UnitStatus.Healthy, null)]
    [InlineData(UnitStatus.Captive, null)]
    [InlineData(UnitStatus.Freelancer, 2)]
    public void OnlySomeStatusesEnd(UnitStatus status, int? turns) =>
        Assert.Equal(turns, SheetOf(Known with { Status = status }).StatusTurnsLeft);

    [Fact]
    public void NobodyTalksToWhoIsNotFree()
    {
        Assert.Null(SheetOf(Known).TalkTargetId);
        Assert.Null(SheetOf(Known, Unit(1, Lord) with { Status = UnitStatus.Captive }).TalkTargetId);
        Assert.Null(SheetOf(Known, Unit(1, Lord) with { Army = 2 }).TalkTargetId);
        Assert.Equal(Lord, SheetOf(Known, Unit(1, Lord) with { InsideCastle = 0 }).TalkTargetId);
    }

    [Fact]
    public void TheLordCommandsThePlayersArmy()
    {
        var lord = WithStars(Unit(1, Lord), 2);
        var unit = WithStars(Known, 1);

        Assert.Equal((Lord, 0), Command(SheetOf(unit, lord)));
        Assert.Equal((Lord, 0), Command(SheetOf(unit, lord with { InsideCastle = 0 })));
        Assert.Equal((null, 2), Command(SheetOf(lord, unit)));
    }

    [Fact]
    public void EachGroupOfTheOthersHasItsLeader()
    {
        var unit = WithStars(Unit(0, 50) with { Army = 1, Ai = 3 }, 1);
        var leader = WithStars(Unit(1, 51) with { Army = 1, Ai = 3, IsLeader = true }, 4);

        Assert.Equal((51, 0), Command(SheetOf(unit, leader)));
        Assert.Equal((null, 4), Command(SheetOf(leader, unit)));
        Assert.Equal((null, 1), Command(SheetOf(unit, leader with { Ai = 4 })));
        Assert.Equal((null, 1), Command(SheetOf(unit, leader with { Army = 2 })));
        Assert.Equal((null, 0), Command(SheetOf(Unit(0, 50) with { Army = 1 })));
    }

    [Fact]
    public void SkillsAreThoseOfItsOwnThatTheOriginalShows()
    {
        var unit = Known with
        {
            Character = Known.Character with { Skills = [Skill.Paragon, Skill.Escape, Skill.Wrath] },
            Class = Known.Class with { Skills = [Skill.Canto, Skill.Wrath, Skill.Pavise, Skill.Dismount] },
            Inventory = [new InventoryItem(Ring with { Skills = [Skill.Miracle] }, null)],
            EquippedSlot = null,
        };

        Assert.Equal(
            [new SheetSkill(Skill.Pavise, false), new SheetSkill(Skill.Wrath, true), new SheetSkill(Skill.Paragon, true)],
            SheetOf(unit).Skills);
    }

    [Fact]
    public void ItTellsWhatAnEnemyDropsUntilThePlayerHasIt()
    {
        var enemy = Known with { Army = 1, Character = Known.Character with { DropId = Drop, DropItemId = Ring.Id } };

        Assert.Equal([false, true], SheetOf(enemy).Items.Select(item => item.IsDrop));
        Assert.DoesNotContain(SheetOf(enemy with { Army = 0 }).Items, item => item.IsDrop);
        Assert.DoesNotContain(Sheet(State(enemy).WithTakenDrop(Drop), 0).Items, item => item.IsDrop);
    }

    [Fact]
    public void RanksCountTheBlood()
    {
        var unit = Known with { Character = Known.Character with { HolyBlood = [new HolyBlood(HolyBloodline.Baldr, IsMajor: true)] } };

        var ranks = SheetOf(unit).Ranks;

        Assert.Equal(WeaponRank.Holy, ranks[WeaponType.Sword]);
        Assert.Equal(WeaponRank.None, ranks[WeaponType.Lance]);
        Assert.Equal(Enum.GetValues<WeaponType>(), ranks.Keys);
    }

    [Fact]
    public void NextToGoesAroundThePlayersUnits()
    {
        var state = State(
            Of(0, 5), Of(1, 2) with { InsideCastle = 0 }, Of(2, 9), Of(3, 3) with { Status = UnitStatus.Captive }, Of(4, 6) with { Army = 1 });

        Assert.Equal([2, 0, 1], new[] { 0, 1, 2 }.Select(id => UnitSheet.NextTo(state, id, 1)));
        Assert.Equal([1, 2, 0], new[] { 0, 1, 2 }.Select(id => UnitSheet.NextTo(state, id, -1)));
        // A captive can be opened from somewhere else, and goes on from its place.
        Assert.Equal((0, 1), (UnitSheet.NextTo(state, 3, 1), UnitSheet.NextTo(state, 3, -1)));
        Assert.Null(UnitSheet.NextTo(state, 4, 1));
        Assert.Null(UnitSheet.NextTo(State(Of(0, 5)), 0, 1));

        static BattleUnit Of(int id, int generation) => Unit(id, 10 + id) with
        {
            Character = TestData.Character(10 + id) with { GenerationId = generation },
        };
    }

    private static (int? Commander, int Stars) Command(UnitSheet sheet) => (sheet.CommanderId, sheet.LeadershipStars);

    private static BattleUnit WithStars(BattleUnit unit, int stars) =>
        unit with { Character = unit.Character with { LeadershipStars = stars } };

    private static BattleUnit Unit(int id, int character) =>
        TestData.Unit(id) with { Character = TestData.Character(character), Position = new Tile(id, 0) };

    /// <summary>The sheet of the first one.</summary>
    private static UnitSheet SheetOf(params BattleUnit[] units) => Sheet(State(units), units[0].Id);

    private static UnitSheet Sheet(BattleState state, int id) => UnitSheet.Of(
        state, id, new BattleForecaster(TestData.Combat, TestData.Terrain, TestData.HolyBlood, []), TestData.HolyBlood);

    /// <summary>The player's army is 0, its enemy is 1 and its ally is 2.</summary>
    private static BattleState State(params BattleUnit[] units)
    {
        ArmyData[] armies =
        [
            new(null, null, [Allegiance.Own, Allegiance.Enemy, Allegiance.Allied]),
            new(null, null, [Allegiance.Enemy, Allegiance.Own, Allegiance.Enemy]),
            new(null, null, [Allegiance.Allied, Allegiance.Enemy, Allegiance.Own]),
        ];
        return new BattleState(new BattleMap([new int[8], new int[8]]), armies, units);
    }
}
