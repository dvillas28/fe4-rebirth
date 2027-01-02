using Fe4.Core.Data;

namespace Fe4.Core.Tests;

public sealed class LetterDataTests : IDisposable
{
    private static readonly LetterSheet Sheet = new("japanese", "あb　", [12, 7, 8], [new('b', "あb")]);
    private static readonly LetterData Example = new(Sheet, Sheet with { Picture = "english" });

    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory();

    public static TheoryData<LetterSheet> InvalidSheets =>
    [
        Sheet with { Picture = "" },
        Sheet with { Letters = "", Widths = [], Closer = [] },
        Sheet with { Letters = "bb　" },
        Sheet with { Letters = "あbc" },
        Sheet with { Letters = "あb\u00A0" },
        Sheet with { Letters = "あb\t" },
        Sheet with { Widths = [12] },
        Sheet with { Widths = [12, 0, 8] },
        Sheet with { Widths = [12, LetterSheet.Size + 1, 8] },
        Sheet with { Closer = [new('b', "")] },
        Sheet with { Closer = [new('b', "c")] },
        Sheet with { Closer = [new('c', "b")] },
    ];

    public void Dispose() => _folder.Delete(recursive: true);

    [Fact]
    public void SavedDataLoadsTheSame()
    {
        Example.Save(_folder.FullName);
        Assert.Equivalent(Example, LetterData.Load(_folder.FullName), strict: true);

        (Example with { English = null }).Save(_folder.FullName);
        Assert.Null(LetterData.Load(_folder.FullName).English);
    }

    [Theory]
    [MemberData(nameof(InvalidSheets))]
    public void InvalidDataSaysWhatToDo(LetterSheet sheet)
    {
        foreach (var data in new[] { new LetterData(sheet, null), Example with { English = sheet } })
        {
            data.Save(_folder.FullName);

            var error = Assert.Throws<InvalidDataException>(() => LetterData.Load(_folder.FullName));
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

        Assert.Contains("Run the extractor again", Assert.Throws<InvalidDataException>(() => LetterData.Load(_folder.FullName)).Message);
    }
}
