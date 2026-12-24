using System.Text.Json.Nodes;
using Fe4.Core.Data;

namespace Fe4.Core.Tests;

public sealed class CombatDataTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());

    private static CombatData Data => TestData.Combat;

    public static TheoryData<string, CombatData> InvalidData => new()
    {
        { "classWeaknesses is missing", Data with { ClassWeaknesses = null! } },
        { "classWeaknesses[0] is empty", Data with { ClassWeaknesses = [null!] } },
        { "weaponTriangle needs 10 rows, one for each weapon type, but has 9", Data with { WeaponTriangle = Data.WeaponTriangle[1..] } },
        { "leadershipBonuses needs 6 values, but has 5", Data with { LeadershipBonuses = [0, 1, 2, 3, 4] } },
        { "siblings[0] needs 2 different characters, but has 11", Data with { Siblings = [[11]] } },
        { "triangleAttacks[0] needs 3 different characters, but has 1, 2, 2", Data with { TriangleAttacks = [[1, 2, 2]] } },
        { "criticalBonuses is missing", Data with { CriticalBonuses = null! } },
    };

    private string FilePath => Path.Combine(_folder, "combat.json");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void SavedDataLoadsTheSame()
    {
        Data.Save(FilePath);

        var loaded = CombatData.Load(FilePath);

        Assert.Equal(Data.ClassWeaknesses, loaded.ClassWeaknesses);
        Assert.Equal(Data.WeaponTriangle, loaded.WeaponTriangle);
        Assert.Equal(Data.LeadershipBonuses, loaded.LeadershipBonuses);
        Assert.Equal(Data.Siblings, loaded.Siblings);
        Assert.Equal(Data.TriangleAttacks, loaded.TriangleAttacks);
        Assert.Equal(Data.CriticalBonuses, loaded.CriticalBonuses);
    }

    [Theory]
    [MemberData(nameof(InvalidData), DisableDiscoveryEnumeration = true)]
    public void InvalidDataIsRejected(string problem, CombatData data)
    {
        data.Save(FilePath);

        var error = Assert.Throws<InvalidDataException>(() => CombatData.Load(FilePath));

        Assert.Contains(problem, error.Message);
        Assert.Contains("Run the extractor again", error.Message);
    }

    [Theory]
    [InlineData("sibling")]
    [InlineData("lover")]
    [InlineData("triangleAttack")]
    public void AMissingCriticalBonusIsNotZero(string name)
    {
        Data.Save(FilePath);
        var json = JsonNode.Parse(File.ReadAllText(FilePath))!;
        Assert.True(json["criticalBonuses"]!.AsObject().Remove(name));
        File.WriteAllText(FilePath, json.ToJsonString());

        var error = Assert.Throws<InvalidDataException>(() => CombatData.Load(FilePath));

        Assert.Contains($"'{name}'", error.Message);
        Assert.Contains("Run the extractor again", error.Message);
    }
}
