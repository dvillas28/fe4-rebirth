using Fe4.Core.Data;

namespace Fe4.Core.Tests;

public sealed class EnglishNameTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, true);
        }
    }

    [Theory]
    [InlineData("Gáe Bolg")]
    [InlineData(null)]
    public void NamesAreSavedOnlyWhenKnown(string? name)
    {
        new GameData([Character(name)], [Class(name)], [Item(name)]).Save(_folder);

        // A file without the name is what the extractor wrote before it knew them.
        Assert.All(
            Directory.GetFiles(_folder),
            file => Assert.Equal(name is not null, File.ReadAllText(file).Contains("englishName")));
        var loaded = GameData.Load(_folder);
        Assert.Equal(name, Assert.Single(loaded.Characters).EnglishName);
        Assert.Equal(name, Assert.Single(loaded.Classes).EnglishName);
        Assert.Equal(name, Assert.Single(loaded.Items).EnglishName);
    }

    [Theory]
    [InlineData("説明", "Attacks again.")]
    [InlineData("説明", null)]
    [InlineData(null, null)]
    public void DescriptionsAreSavedOnlyWhenKnown(string? japanese, string? english)
    {
        var item = Item(null) with { JapaneseDescription = japanese, EnglishDescription = english };
        new GameData([], [], [item]).Save(_folder);

        var loaded = Assert.Single(GameData.Load(_folder).Items);
        Assert.Equal((japanese, english), (loaded.JapaneseDescription, loaded.EnglishDescription));
    }

    private static CharacterData Character(string? englishName) => new()
    {
        Id = 1,
        Kind = CharacterKind.Enemy,
        LeadershipStars = 0,
        JapaneseName = "人",
        EnglishName = englishName,
        ClassId = 0,
        Level = 1,
        Gender = Gender.Male,
        ItemIds = [],
    };

    private static ClassData Class(string? englishName) => new()
    {
        Id = 0,
        JapaneseName = "職",
        EnglishName = englishName,
        PromotionLevel = 0,
        BaseStats = new Stats(0, 0, 0, 0, 0, 0, 0, 0),
        Growths = new Stats(0, 0, 0, 0, 0, 0, 0, 0),
        WeaponRanks = TestData.Class().WeaponRanks,
        Movement = 0,
        MovementType = default,
        TerrainAvoidTable = 0,
        Skills = [],
        RawMoney = 0,
    };

    private static ItemData Item(string? englishName) => new()
    {
        Id = 0,
        JapaneseName = "剣",
        EnglishName = englishName,
        EquipmentType = EquipmentType.Ring,
        Cost = 0,
        StatBonusId = 0,
        StaffEffectId = 0,
        Rank = default,
        Skills = [],
    };
}
