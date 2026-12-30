using Fe4.Core.Data;

namespace Fe4.Core.Tests;

public sealed class NarrationLetterDataTests : IDisposable
{
    private static readonly LetterSheet Sheet = new("letters", "あb", [12, 7], ["あb", "bb"]);
    private static readonly NarrationLetterData Example = new(Sheet, Sheet with { Picture = "letters-english" });

    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory();

    public static TheoryData<LetterSheet> InvalidSheets =>
    [
        Sheet with { Picture = "" },
        Sheet with { Letters = "", Widths = [], Closer = [] },
        Sheet with { Letters = "bb" },
        Sheet with { Widths = [12] },
        Sheet with { Widths = [12, 0] },
        Sheet with { Widths = [12, LetterSheet.Size + 1] },
        Sheet with { Closer = ["b"] },
        Sheet with { Closer = ["bc"] },
    ];

    public void Dispose() => _folder.Delete(recursive: true);

    [Fact]
    public void SavedDataLoadsTheSame()
    {
        Example.Save(_folder.FullName);
        Assert.Equivalent(Example, NarrationLetterData.Load(_folder.FullName), strict: true);

        (Example with { English = null }).Save(_folder.FullName);
        Assert.Null(NarrationLetterData.Load(_folder.FullName).English);
    }

    [Theory]
    [MemberData(nameof(InvalidSheets))]
    public void InvalidDataSaysWhatToDo(LetterSheet sheet)
    {
        foreach (var data in new[] { new NarrationLetterData(sheet, null), Example with { English = sheet } })
        {
            data.Save(_folder.FullName);

            var error = Assert.Throws<InvalidDataException>(() => NarrationLetterData.Load(_folder.FullName));
            Assert.Contains("Run the extractor again", error.Message);
        }
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("{")]
    public void AFileOfAnotherKindSaysWhatToDo(string content)
    {
        File.WriteAllText(Path.Combine(_folder.FullName, "letters.json"), content);

        Assert.Contains("Run the extractor again", Assert.Throws<InvalidDataException>(() => NarrationLetterData.Load(_folder.FullName)).Message);
    }
}
