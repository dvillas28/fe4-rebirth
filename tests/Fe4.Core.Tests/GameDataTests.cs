using Fe4.Core.Data;

namespace Fe4.Core.Tests;

public sealed class GameDataTests : IDisposable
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
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("[{}]")]
    public void ADamagedFileIsNamed(string content)
    {
        new GameData([], [], []).Save(_folder);
        var path = Path.Combine(_folder, "classes.json");
        File.WriteAllText(path, content);

        var error = Assert.Throws<InvalidDataException>(() => GameData.Load(_folder));
        Assert.Contains(path, error.Message);
        Assert.Contains("Run the extractor again", error.Message);
    }

    [Theory]
    [InlineData("characters.json", "level")]
    [InlineData("classes.json", "movement")]
    [InlineData("items.json", "cost")]
    public void MissingNumberIsNamed(string file, string field)
    {
        new GameData([TestData.Character(kind: CharacterKind.Enemy) with { LeadershipStars = 0 }], [TestData.Class()], [TestData.Ring(1)]).Save(_folder);
        MissingField.Check(Path.Combine(_folder, file), json => json[0], field, () => GameData.Load(_folder));
    }

    [Fact]
    public void EvenAnUnusableWeaponNeedsARank()
    {
        new GameData([], [TestData.Class()], []).Save(_folder);
        MissingField.Check(Path.Combine(_folder, "classes.json"), json => json[0]!["weaponRanks"], "sword",
            () => GameData.Load(_folder));
    }

    [Theory]
    [InlineData(WeaponType.Sword, "weapon")]
    [InlineData(WeaponType.Staff, "weapon")]
    [InlineData(WeaponType.Sword, "brokenItemId")]
    [InlineData(WeaponType.Staff, "brokenItemId")]
    public void NonRingsNeedWeaponData(WeaponType type, string field)
    {
        var item = TestData.Weapon(type: type) with { BrokenItemId = 0 };
        new GameData([], [], [item]).Save(_folder);
        MissingField.Check(Path.Combine(_folder, "items.json"), json => json[0], field, () => GameData.Load(_folder));
    }

    [Theory]
    [InlineData("personalStats")]
    [InlineData("personalGrowths")]
    [InlineData("itemNumbers")]
    [InlineData("fatherId")]
    [InlineData("rawMoney")]
    [InlineData("generationId")]
    [InlineData("leadershipStars")]
    [InlineData("dropId")]
    [InlineData("dropItemId")]
    public void StaticCharacterNeedsItsOwnData(string field)
    {
        var character = TestData.Character() with
        {
            PersonalGrowths = TestData.Class().Growths,
            ItemNumbers = [],
            FatherId = 0,
            RawMoney = 0,
            GenerationId = 0,
            LeadershipStars = 0,
            DropId = 1,
            DropItemId = 0,
        };
        new GameData([character], [], []).Save(_folder);
        MissingField.Check(Path.Combine(_folder, "characters.json"), json => json[0], field, () => GameData.Load(_folder));
    }

    [Theory]
    [InlineData(CharacterKind.Holy, "personalStats")]
    [InlineData(CharacterKind.Holy, "personalGrowths")]
    [InlineData(CharacterKind.Holy, "fatherId")]
    [InlineData(CharacterKind.Holy, "rawMoney")]
    [InlineData(CharacterKind.Holy, "generationId")]
    [InlineData(CharacterKind.Holy, "leadershipStars")]
    [InlineData(CharacterKind.Child, "generationId")]
    [InlineData(CharacterKind.Child, "itemNumbers")]
    [InlineData(CharacterKind.Enemy, "leadershipStars")]
    public void RequiredFieldsDependOnCharacterKind(CharacterKind kind, string field)
    {
        var character = TestData.Character(kind: kind);
        character = kind switch
        {
            CharacterKind.Holy => character with
            {
                PersonalGrowths = TestData.Class().Growths,
                FatherId = 0,
                RawMoney = 0,
                GenerationId = 0,
                LeadershipStars = 0,
            },
            CharacterKind.Child => character with { GenerationId = 0, ItemNumbers = [] },
            _ => character with { LeadershipStars = 0 },
        };
        new GameData([character], [], []).Save(_folder);
        MissingField.Check(Path.Combine(_folder, "characters.json"), json => json[0], field, () => GameData.Load(_folder));
    }
}
