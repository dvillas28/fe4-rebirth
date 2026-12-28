using Fe4.Core.Data;

namespace Fe4.Core.Tests;

public sealed class IconDataTests : IDisposable
{
    private static readonly IconData Example = new([0, 25, 25], [new SkillIcon(Skill.Pursuit, 1), new SkillIcon(Skill.Charm, 4)]);

    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory();

    public void Dispose() => _folder.Delete(recursive: true);

    [Fact]
    public void SavedDataLoadsTheSame()
    {
        Example.Save(_folder.FullName);

        Assert.Equivalent(Example, IconData.Load(_folder.FullName), strict: true);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{}")]
    [InlineData("""{ "items": [], "skills": [{ "skill": "charm", "icon": 1 }] }""")]
    [InlineData("""{ "items": [-1], "skills": [{ "skill": "charm", "icon": 1 }] }""")]
    [InlineData("""{ "items": [1], "skills": [null] }""")]
    [InlineData("""{ "items": [1], "skills": [{ "skill": "charm" }] }""")]
    [InlineData("""{ "items": [1], "skills": [{ "skill": "flying", "icon": 1 }] }""")]
    public void DamagedFilesAreExplained(string text)
    {
        File.WriteAllText(Path.Combine(_folder.FullName, "icons.json"), text);

        Assert.Contains("Run the extractor again", Assert.Throws<InvalidDataException>(() => IconData.Load(_folder.FullName)).Message);
    }
}
