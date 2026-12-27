using Fe4.Core.Data;

namespace Fe4.Extractor.Tests;

public class TableExtractorTests(ExtractedDataFixture fixture) : IClassFixture<ExtractedDataFixture>
{
    [Fact]
    public void EveryRowIsExtracted()
    {
        var data = fixture.Data;

        Assert.Equal(569, data.Characters.Count);
        Assert.Equal(72, data.Classes.Count);
        Assert.Equal(138, data.Items.Count);
    }

    [Fact]
    public void SigurdIsAsInTheOriginal()
    {
        var sigurd = fixture.Data.Characters[0];

        Assert.Equal("シグルド", sigurd.JapaneseName);
        Assert.Equal("Sigurd", sigurd.EnglishName);
        Assert.Equal(CharacterKind.Static, sigurd.Kind);
        Assert.Equal(5, sigurd.Level);
        Assert.Equal(new Stats(35, 4, 0, 4, 5, 2, 0, 7), sigurd.PersonalStats);
        Assert.Equal(new Stats(70, 30, 5, 30, 30, 40, 5, 20), sigurd.PersonalGrowths);
        Assert.Equal([Skill.Pursuit], sigurd.Skills);
        Assert.Equal([new HolyBlood(HolyBloodline.Baldr, IsMajor: true)], sigurd.HolyBlood);
        // Player item IDs are resolved: a Steel Sword and an Iron Lance.
        Assert.Equal(["はがねの剣", "てつのやり"], sigurd.ItemIds.Select(id => fixture.Data.Items[id].JapaneseName));
        Assert.Equal(sigurd.ItemIds.Count, sigurd.ItemNumbers!.Distinct().Count());
    }

    [Fact]
    public void BloodFromBothWordsIsRead()
    {
        var deirdre = fixture.Data.Characters[15];

        Assert.Equal("Deirdre", deirdre.EnglishName);
        Assert.Equal(
            [new HolyBlood(HolyBloodline.Naga, IsMajor: true), new HolyBlood(HolyBloodline.Loptous, IsMajor: false)],
            deirdre.HolyBlood);
    }

    [Fact]
    public void ChildrenHaveNoStatsOfTheirOwn()
    {
        var seliph = fixture.Data.Characters[24];

        Assert.Equal("Seliph", seliph.EnglishName);
        Assert.Equal(CharacterKind.Child, seliph.Kind);
        Assert.Null(seliph.PersonalStats);
    }

    [Fact]
    public void CavalierIsAsInTheOriginal()
    {
        var cavalier = fixture.Data.Classes[0];

        Assert.Equal(new Stats(30, 7, 0, 6, 6, 6, 0, 0), cavalier.BaseStats);
        Assert.Equal(8, cavalier.Movement);
        Assert.Equal(MovementType.Tier1Mounted, cavalier.MovementType);
        Assert.Equal(WeaponRank.B, cavalier.WeaponRanks[WeaponType.Sword]);
        Assert.Equal([Skill.Canto], cavalier.Skills);
    }

    [Fact]
    public void WeaponsAndRingsAreToldApart()
    {
        var ironSword = fixture.Data.Items[0];
        var ring = fixture.Data.Items.First(item => item.EquipmentType == EquipmentType.Ring);

        Assert.Equal(50, ironSword.Durability);
        Assert.Equal(1000, ironSword.Cost);
        Assert.Equal((6, 80, 3), (ironSword.Weapon!.Might, ironSword.Weapon.Accuracy, ironSword.Weapon.Weight));
        Assert.Null(ring.Weapon);
        Assert.Null(ring.Durability);
    }

    [Theory]
    [InlineData(0, 27)] // Iron sword
    [InlineData(21, 122)] // Tyrfing
    [InlineData(28, 39)] // Iron lance
    [InlineData(49, 57)] // Iron bow
    [InlineData(63, 86)] // Elfire
    [InlineData(91, 104)] // Physic
    [InlineData(98, 136)] // Valkyria
    public void ItemsBecomeOthersWhenTheyBreak(int id, int broken) =>
        Assert.Equal(broken, fixture.Data.Items[id].BrokenItemId);

    [Fact]
    public void OnlyRingsNeverBreak() => Assert.All(
        fixture.Data.Items,
        item => Assert.Equal(item.EquipmentType == EquipmentType.Ring, item.BrokenItemId is null));

    [Theory]
    [InlineData(288, 69, 87)] // Ishtore, with stats of his own
    [InlineData(170, 117, 117)] // Duvall
    [InlineData(353, 117, 117)] // Travant, with the same ring as Duvall
    [InlineData(1, null, null)] // Sigurd
    public void SomeCharactersDropAnItem(int id, int? item, int? drop) => Assert.Equal(
        (item, drop), (fixture.Data.Characters[id - 1].DropItemId, fixture.Data.Characters[id - 1].DropId));

    [Fact]
    public void EveryReferenceExists()
    {
        var data = fixture.Data;

        Assert.All(data.Characters, character =>
        {
            Assert.InRange(character.ClassId, 0, data.Classes.Count - 1);
            Assert.All(character.ItemIds, id => Assert.InRange(id, 0, data.Items.Count - 1));
            Assert.InRange(character.DropItemId ?? 0, 0, data.Items.Count - 1);
        });
        Assert.All(data.Items, item => Assert.InRange(item.BrokenItemId ?? 0, 0, data.Items.Count - 1));
    }

    [Fact]
    public void EverythingHasAnEnglishName()
    {
        Assert.All(fixture.Data.Characters, character => Assert.False(string.IsNullOrEmpty(character.EnglishName)));
        Assert.All(fixture.Data.Classes, unitClass => Assert.False(string.IsNullOrEmpty(unitClass.EnglishName)));
        Assert.All(fixture.Data.Items, item => Assert.False(string.IsNullOrEmpty(item.EnglishName)));
    }

    [Theory]
    [InlineData(27, "Rodolbahn")]
    [InlineData(34, "Finn")]
    [InlineData(64, "Gerrard")]
    [InlineData(65, "DiMaggio")]
    [InlineData(66, "Verdane")]
    [InlineData(67, "Verdane")]
    [InlineData(78, "Commander")]
    [InlineData(91, "Cross Knight")]
    [InlineData(203, "André")]
    [InlineData(322, "Ishtar")]
    [InlineData(382, "Lopt. Bishop")]
    public void CharactersHaveTheNameOfTheirMenu(int id, string name) =>
        Assert.Equal(name, fixture.Data.Characters[id - 1].EnglishName);

    [Theory]
    [InlineData(6, "Knight Lord")]
    [InlineData(9, "Paladin")]
    [InlineData(10, "Paladin")]
    [InlineData(16, "Pegasus Kn.")]
    [InlineData(34, "Armr. Lance")]
    [InlineData(71, "Dark Prince")]
    public void ClassesHaveTheNameOfTheirMenu(int id, string name) =>
        Assert.Equal(name, fixture.Data.Classes[id].EnglishName);

    [Theory]
    [InlineData(0, "Iron sword")]
    [InlineData(28, "Iron lance")]
    [InlineData(36, "Gáe Bolg")]
    [InlineData(70, "Mjölnir")]
    [InlineData(122, "Broken sword")]
    [InlineData(137, "Circlet")]
    public void ItemsHaveTheNameOfTheirMenu(int id, string name) =>
        Assert.Equal(name, fixture.Data.Items[id].EnglishName);

    [Fact]
    public void TheEnglishRomOnlyAddsNamesAndDescriptions()
    {
        var folder = Directory.CreateTempSubdirectory("fe4-").FullName;
        var japaneseFolder = Directory.CreateTempSubdirectory("fe4-").FullName;
        try
        {
            var data = fixture.Data;
            new GameData(
                [.. data.Characters.Select(character => character with { EnglishName = null })],
                [.. data.Classes.Select(unitClass => unitClass with { EnglishName = null })],
                [.. data.Items.Select(item => item with { EnglishName = null, EnglishDescription = null })]).Save(folder);
            fixture.JapaneseData.Save(japaneseFolder);

            foreach (var file in Directory.GetFiles(folder))
            {
                Assert.Equal(
                    File.ReadAllText(file), File.ReadAllText(Path.Combine(japaneseFolder, Path.GetFileName(file))));
            }
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
            Directory.Delete(japaneseFolder, recursive: true);
        }
    }

    [Fact]
    public void SavedDataLoadsBackTheSame()
    {
        var folder = Directory.CreateTempSubdirectory("fe4-").FullName;
        var copy = Directory.CreateTempSubdirectory("fe4-").FullName;
        try
        {
            fixture.Data.Save(folder);
            GameData.Load(folder).Save(copy);

            foreach (var file in Directory.GetFiles(folder))
            {
                Assert.Equal(File.ReadAllText(file), File.ReadAllText(Path.Combine(copy, Path.GetFileName(file))));
            }
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
            Directory.Delete(copy, recursive: true);
        }
    }
}
