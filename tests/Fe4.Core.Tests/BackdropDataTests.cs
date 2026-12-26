using Fe4.Core.Data;

namespace Fe4.Core.Tests;

public sealed class BackdropDataTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory();

    public void Dispose() => _folder.Delete(recursive: true);

    [Fact]
    public void SavesAndLoads()
    {
        new BackdropData([new(1, 1), new(5, 5)]).Save(_folder.FullName);

        Assert.Equal([new(1, 1), new(5, 5)], BackdropData.Load(_folder.FullName).Pictures);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{}")]
    [InlineData("""{ "pictures": [] }""")]
    [InlineData("""{ "pictures": [null] }""")]
    [InlineData("""{ "pictures": [{ "frames": 1 }] }""")]
    [InlineData("""{ "pictures": [{ "frames": 0, "ticksPerFrame": 1 }] }""")]
    public void DamagedFilesAreExplained(string text)
    {
        File.WriteAllText(Path.Combine(_folder.FullName, "backdrops.json"), text);

        Assert.Contains("Run the extractor again", Assert.Throws<InvalidDataException>(() => BackdropData.Load(_folder.FullName)).Message);
    }
}
