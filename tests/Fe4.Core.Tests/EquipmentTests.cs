using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;

namespace Fe4.Core.Tests;

public sealed class EquipmentTests
{
    private static readonly HolyBlood MinorBaldr = new(HolyBloodline.Baldr, IsMajor: false);
    private static readonly HolyBlood MajorBaldr = new(HolyBloodline.Baldr, IsMajor: true);
    private static readonly HolyBlood MinorHodr = new(HolyBloodline.Hodr, IsMajor: false);
    private static readonly HolyBlood MajorHodr = new(HolyBloodline.Hodr, IsMajor: true);
    private static readonly HolyBlood MinorDain = new(HolyBloodline.Dain, IsMajor: false);

    public static TheoryData<WeaponRank, HolyBlood[], WeaponRank> SwordRanks => new()
    {
        { WeaponRank.C, [], WeaponRank.C },
        { WeaponRank.C, [MinorBaldr], WeaponRank.B },
        { WeaponRank.B, [MinorBaldr], WeaponRank.A },
        { WeaponRank.A, [MinorBaldr], WeaponRank.A },
        { WeaponRank.C, [MinorBaldr, MinorHodr], WeaponRank.A },
        { WeaponRank.C, [MajorBaldr], WeaponRank.Holy },
        { WeaponRank.C, [MinorDain], WeaponRank.C },
        { WeaponRank.None, [MajorBaldr], WeaponRank.None },
        // Hodr comes last, so the original looks at it first.
        { WeaponRank.C, [MajorBaldr, MinorHodr], WeaponRank.Holy },
        { WeaponRank.B, [MajorBaldr, MinorHodr], WeaponRank.A },
        { WeaponRank.B, [MinorBaldr, MajorHodr], WeaponRank.Holy },
    };

    [Theory]
    [MemberData(nameof(SwordRanks), DisableDiscoveryEnumeration = true)]
    public void BloodRaisesTheRankOfTheClass(WeaponRank rank, HolyBlood[] blood, WeaponRank expected) => Assert.Equal(
        expected,
        WeaponRanks.Of(TestData.Class((WeaponType.Sword, rank)), blood, WeaponType.Sword, TestData.HolyBlood));

    [Theory]
    [InlineData(WeaponRank.A, true)]
    [InlineData(WeaponRank.B, true)]
    [InlineData(WeaponRank.C, false)]
    [InlineData(WeaponRank.None, false)]
    public void WeaponNeedsItsRankOrBetter(WeaponRank rank, bool expected) =>
        Assert.Equal(expected, CanEquip(Swordsman(rank), TestData.Weapon(rank: WeaponRank.B)));

    [Fact]
    public void HolyWeaponNeedsTheMajorBloodOfItsLine()
    {
        var tyrfing = TestData.Weapon(TestData.HolyItemOf(HolyBloodline.Baldr), rank: WeaponRank.Holy);

        Assert.True(CanEquip(Swordsman(WeaponRank.A, MajorBaldr), tyrfing));
        Assert.True(CanEquip(Swordsman(WeaponRank.A, MajorBaldr), TestData.Weapon(rank: WeaponRank.A)));
        Assert.False(CanEquip(Swordsman(WeaponRank.A, MinorBaldr), tyrfing));
        Assert.False(CanEquip(Swordsman(WeaponRank.A, MajorHodr), tyrfing));
        Assert.False(CanEquip(Swordsman(WeaponRank.None, MajorBaldr), tyrfing));
        Assert.True(CanEquip(Swordsman(WeaponRank.A), tyrfing with { Durability = 0 }));
    }

    [Fact]
    public void ASilencedUnitCanOnlyUseWhatIsNotMagic()
    {
        var tome = TestData.Weapon(type: WeaponType.Fire);
        var staff = TestData.Weapon(type: WeaponType.Staff);
        var unit = TestData.Unit() with
        {
            Class = TestData.Class((WeaponType.Sword, WeaponRank.C), (WeaponType.Fire, WeaponRank.C), (WeaponType.Staff, WeaponRank.C)),
        };
        var silenced = unit with { Status = UnitStatus.Silence };

        Assert.All([TestData.Weapon(), tome, staff, TestData.Ring(1)], item => Assert.True(IsUseful(unit, item)));
        Assert.All([TestData.Weapon(), TestData.Ring(1)], item => Assert.True(IsUseful(silenced, item)));
        Assert.All([tome, staff], item => Assert.False(IsUseful(silenced, item)));
    }

    [Fact]
    public void AStaffNeedsItsRankAndUses()
    {
        var staff = TestData.Weapon(type: WeaponType.Staff, rank: WeaponRank.B);
        var healer = TestData.Unit() with { Class = TestData.Class((WeaponType.Staff, WeaponRank.B)) };

        Assert.True(IsUseful(healer, staff));
        Assert.False(IsUseful(healer, staff with { Durability = 0 }));
        Assert.False(IsUseful(healer, staff with { Rank = WeaponRank.A }));
        // Unlike what the shops ask, the blood counts.
        Assert.False(IsUseful(healer, staff with { Rank = WeaponRank.Holy }));
        Assert.False(IsUseful(TestData.Unit(), staff));
        Assert.False(IsUseful(TestData.Unit(), TestData.Weapon(type: WeaponType.Axe)));
    }

    private static bool IsUseful(BattleUnit unit, ItemData item) => Equipment.IsUseful(unit, item, TestData.HolyBlood);

    [Fact]
    public void SomeWeaponsAreOnlyForWomen()
    {
        var sword = TestData.Weapon(trait: WeaponTrait.FemaleOnly);
        var man = Swordsman(WeaponRank.A);

        Assert.False(CanEquip(man, sword));
        Assert.True(CanEquip(man with { Character = man.Character with { Gender = Gender.Female } }, sword));
    }

    [Fact]
    public void BrokenWeaponsStillWorkButDrainedTomesDoNot()
    {
        var unit = TestData.Unit() with
        {
            Class = TestData.Class((WeaponType.Sword, WeaponRank.A), (WeaponType.Fire, WeaponRank.A)),
        };

        Assert.True(CanEquip(unit, TestData.Weapon(durability: 0)));
        Assert.True(CanEquip(unit, TestData.Weapon(type: WeaponType.Fire)));
        Assert.False(CanEquip(unit, TestData.Weapon(type: WeaponType.Fire, durability: 0)));
    }

    [Fact]
    public void FirstUsableWeaponSkipsTheRest()
    {
        var unit = TestData.Unit(
            0,
            TestData.Ring(1),
            TestData.Weapon(type: WeaponType.Staff),
            TestData.Weapon(type: WeaponType.Lance),
            TestData.Weapon(),
            TestData.Weapon()) with
        {
            Class = TestData.Class((WeaponType.Sword, WeaponRank.C), (WeaponType.Staff, WeaponRank.A)),
        };

        Assert.Equal(3, Equipment.FirstUsableWeapon(unit, TestData.HolyBlood));
        Assert.Null(Equipment.FirstUsableWeapon(TestData.Unit(0, TestData.Ring(1)), TestData.HolyBlood));
    }

    private static BattleUnit Swordsman(WeaponRank rank, params HolyBlood[] blood) => TestData.Unit() with
    {
        Class = TestData.Class((WeaponType.Sword, rank)),
        Character = TestData.Character() with { HolyBlood = blood },
    };

    private static bool CanEquip(BattleUnit unit, ItemData item) => Equipment.CanEquip(unit, item, TestData.HolyBlood);
}
