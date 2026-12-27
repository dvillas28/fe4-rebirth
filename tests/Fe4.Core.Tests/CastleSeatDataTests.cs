using Fe4.Core.Data;

namespace Fe4.Core.Tests;

public sealed class CastleSeatDataTests : IDisposable
{
    private static readonly int[] InOrder = [.. Enumerable.Range(1, CastleSeatData.SeatCount)];
    private static readonly int[] Backwards = [.. InOrder.Reverse()];

    private readonly string _file = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.json");

    public static TheoryData<string, CastleSeatData> InvalidData => new()
    {
        { "firstGeneration", new CastleSeatData(null!, InOrder) },
        { "secondGeneration", new CastleSeatData(InOrder, InOrder[1..]) },
        { "secondGeneration", new CastleSeatData(InOrder, [2, .. InOrder[1..]]) },
        { "firstGeneration", new CastleSeatData([0, .. InOrder[1..]], InOrder) },
    };

    public void Dispose() => File.Delete(_file);

    [Fact]
    public void SavedDataLoadsTheSame()
    {
        new CastleSeatData(InOrder, Backwards).Save(_file);

        var loaded = CastleSeatData.Load(_file);

        Assert.Equal(InOrder, loaded.FirstGeneration);
        Assert.Equal(Backwards, loaded.SecondGeneration);
    }

    [Theory]
    [MemberData(nameof(InvalidData), DisableDiscoveryEnumeration = true)]
    public void InvalidDataIsRejected(string problem, CastleSeatData data)
    {
        data.Save(_file);

        var error = Assert.Throws<InvalidDataException>(() => CastleSeatData.Load(_file));

        Assert.Contains(problem, error.Message);
        Assert.Contains("Run the extractor again", error.Message);
    }

    [Fact]
    public void EachCharacterHasItsSeat()
    {
        Assert.Equal(0, CastleSeatData.SeatOf(Backwards, 24));
        Assert.Equal(23, CastleSeatData.SeatOf(Backwards, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => CastleSeatData.SeatOf(InOrder, 25));
    }

    [Fact]
    public void MissingFieldIsNamed()
    {
        new CastleSeatData(InOrder, Backwards).Save(_file);
        MissingField.Check(_file, json => json, "firstGeneration",
            () => CastleSeatData.Load(_file));
    }
}
