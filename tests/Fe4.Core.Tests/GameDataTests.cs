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
    }

    [Theory]
    [InlineData("characters.json", "level")]
    [InlineData("classes.json", "movement")]
    [InlineData("items.json", "cost")]
    public void MissingNumberIsNamed(string file, string field)
    {
        new GameData([TestData.Character()], [TestData.Class()], [TestData.Ring(1)]).Save(_folder);
        MissingField.Check(Path.Combine(_folder, file), json => json[0], field, () => GameData.Load(_folder));
    }
}
