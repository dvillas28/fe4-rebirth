using Fe4.Core.Data;

namespace Fe4.Core.Tests;

public sealed class SkillDescriptionsTests : IDisposable
{
    private static readonly SkillDescription Pursuit = new(Skill.Pursuit, "説明", "Attacks again.");
    private static readonly SkillDescription Charm = new(Skill.Charm, "説明", null);

    private readonly string _file = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.json");

    public static TheoryData<string, SkillDescriptions> InvalidData => new()
    {
        { "There are no skills", new SkillDescriptions([]) },
        { "missing 'japanese'", new SkillDescriptions([Charm, null!]) },
        { "missing 'japanese'", new SkillDescriptions([Charm with { Japanese = "" }]) },
        { "repeated", new SkillDescriptions([Charm, Pursuit, Charm]) },
    };

    public void Dispose() => File.Delete(_file);

    [Fact]
    public void SavedDataLoadsTheSame()
    {
        new SkillDescriptions([Pursuit, Charm]).Save(_file);

        var loaded = SkillDescriptions.Load(_file);

        Assert.Equal([Pursuit, Charm], loaded.Skills);
        Assert.Equal(Charm, loaded.Of(Skill.Charm));
        Assert.Null(loaded.Of(Skill.Canto));
    }

    [Theory]
    [MemberData(nameof(InvalidData), DisableDiscoveryEnumeration = true)]
    public void InvalidDataIsRejected(string problem, SkillDescriptions data)
    {
        data.Save(_file);

        var error = Assert.Throws<InvalidDataException>(() => SkillDescriptions.Load(_file));

        Assert.Contains(problem, error.Message);
        Assert.Contains("Run the extractor again", error.Message);
    }

    [Fact]
    public void MissingFieldIsNamed()
    {
        new SkillDescriptions([Pursuit]).Save(_file);
        MissingField.Check(_file, json => json["skills"]![0]!, "skill", () => SkillDescriptions.Load(_file));
    }
}
