using Fe4.Core.Data;

namespace Fe4.Extractor.Tests;

/// <summary>The lines that these letters make are compared with the original by tools/compare_world_map_with_game.py.</summary>
public sealed class NarrationLetterExtractorTests(ExtractedDataFixture fixture) : IClassFixture<ExtractedDataFixture>
{
    [Fact]
    public void ThereAreTheLettersOfTheNarrationInBothLanguages()
    {
        var narration = fixture.PrologueNarration(translated: true).Data;
        var (data, pictures) = new NarrationLetterExtractor(fixture.Original, fixture.Translation).Extract(narration);

        Assert.Equal(["letters", "letters-english"], pictures.Keys.Order());
        Assert.Equal((257, 54), (data.Japanese.Letters.Length, data.English!.Letters.Length));
        Assert.All([data.Japanese, data.English], sheet => Assert.Equal(
            (sheet.Letters.Length * LetterSheet.Size, LetterSheet.Size), (pictures[sheet.Picture].Width, pictures[sheet.Picture].Height)));
        Assert.Equal((12, 7, 2), (WidthOf(data.Japanese, 'あ'), WidthOf(data.English, 'A'), WidthOf(data.English, 'I')));

        static int WidthOf(LetterSheet sheet, char letter) => sheet.Widths[sheet.Letters.IndexOf(letter)];
    }

    [Fact]
    public void OnlyTheOriginalPutsSomeLettersCloser()
    {
        var narration = fixture.PrologueNarration(translated: true).Data;
        var data = new NarrationLetterExtractor(fixture.Original, fixture.Translation).Extract(narration).Data;

        Assert.Equal(773, data.Japanese.Closer.Length);
        // Only those of the first page of the font, whose only kanji are numbers.
        Assert.DoesNotContain(data.Japanese.Closer, pair => pair.Any(letter => letter is >= '一' and <= '龯' && !"一二三四五六七十".Contains(letter)));
        Assert.Empty(data.English!.Closer);
    }

    [Fact]
    public void TheLettersHaveTheColorsOfTheBox()
    {
        var narration = fixture.PrologueNarration(translated: false).Data;
        var picture = new NarrationLetterExtractor(fixture.Original).Extract(narration).Pictures["letters"];
        var text = fixture.WorldMap(translated: false).Data.Box.Text;

        var colors = from y in Enumerable.Range(0, picture.Height)
                     from x in Enumerable.Range(0, picture.Width)
                     let color = picture[x, y]
                     where color.Alpha != 0
                     select $"#{color.Red:x2}{color.Green:x2}{color.Blue:x2}";
        Assert.Equal(new[] { text.Soft, text.Stroke, text.Outline }.Order(), colors.Distinct().Order());
    }

    [Theory]
    [InlineData(0x918686, "put together")]
    [InlineData(0x919971, "width", 0)] // That of the first letter of the font.
    public void UnknownValuesStopTheExtraction(int address, string problem, byte value = 0x7D)
    {
        var narration = new NarrationData([new Narrate(new Conversation([new DialogueText("あ")], null))]);

        var error = Assert.Throws<RomException>(() => new NarrationLetterExtractor(fixture.Damaged(address, value)).Extract(narration));

        Assert.Contains(problem, error.Message);
    }

    [Fact]
    public void AnUnknownLetterStopsTheExtraction()
    {
        var narration = new NarrationData([new Narrate(new Conversation([new DialogueText("龍")], null))]);

        Assert.Contains("'龍'", Assert.Throws<RomException>(() => new NarrationLetterExtractor(fixture.Original).Extract(narration)).Message);
    }
}
