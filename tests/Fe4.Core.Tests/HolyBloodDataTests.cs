using Fe4.Core.Data;

namespace Fe4.Core.Tests;

public sealed class HolyBloodDataTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());

    private static HolyBloodData Data => TestData.HolyBlood;

    public static TheoryData<string, HolyBloodData> InvalidData => new()
    {
        { "'bloodlines'", new HolyBloodData(null!) },
        { "bloodlines needs 13 bloodlines, but has 12", new HolyBloodData(Data.Bloodlines[1..]) },
        { "bloodlines[0] is empty", new HolyBloodData([null!, .. Data.Bloodlines[1..]]) },
        { "bloodlines[0] is Naga, but must be Baldr", new HolyBloodData([Data.Bloodlines[1], .. Data.Bloodlines[1..]]) },
        { "bloodlines[0].holyItemId is -1", WithFirst(Data.Bloodlines[0] with { HolyItemId = -1 }) },
        { "'growths'", WithFirst(Data.Bloodlines[0] with { Growths = null! }) },
        { "'weaponBonus'", WithFirst(Data.Bloodlines[0] with { WeaponBonus = null! }) },
    };

    private string FilePath => Path.Combine(_folder, "holy-blood.json");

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

        Assert.Equal(Data.Bloodlines, HolyBloodData.Load(FilePath).Bloodlines);
    }

    [Theory]
    [MemberData(nameof(InvalidData), DisableDiscoveryEnumeration = true)]
    public void InvalidDataIsRejected(string problem, HolyBloodData data)
    {
        data.Save(FilePath);

        var error = Assert.Throws<InvalidDataException>(() => HolyBloodData.Load(FilePath));

        Assert.Contains(problem, error.Message);
        Assert.Contains("Run the extractor again", error.Message);
    }

    private static HolyBloodData WithFirst(BloodlineData first) => new([first, .. Data.Bloodlines[1..]]);

    [Fact]
    public void MissingFieldIsNamed()
    {
        Data.Save(FilePath);
        MissingField.Check(FilePath, json => json["bloodlines"]![0]!["growths"], "hp",
            () => HolyBloodData.Load(FilePath));
    }
}
