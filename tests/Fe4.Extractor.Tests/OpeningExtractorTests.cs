using Fe4.Core.Data;

namespace Fe4.Extractor.Tests;

/// <summary>The pixels and the movements are compared with the original by tools/compare_opening_with_game.py.</summary>
public sealed class OpeningExtractorTests(ExtractedDataFixture fixture) : IClassFixture<ExtractedDataFixture>
{
    [Fact]
    public void EveryPictureIsDescribed()
    {
        var (data, pictures) = fixture.Opening(translated: true);

        Assert.Equal(["card-0", "card-0-english", "card-texture", "history-clouds", "history-paper", "history-text", "history-text-english"], pictures.Keys.Order());
        Assert.Equal(pictures.Keys.Order(), data.Pictures.Order());
    }

    [Fact]
    public void TheEnglishRomOnlyBringsItsLetters()
    {
        var original = fixture.Opening(translated: false);
        var translated = fixture.Opening(translated: true);

        Assert.Null(original.Data.History.English);
        Assert.All(original.Data.Card.Chapters, chapter => Assert.Null(chapter.English));
        Assert.Equivalent(original.Data.History, translated.Data.History with { English = null }, strict: true);
        Assert.All(translated.Pictures.Keys.Except(original.Pictures.Keys), name => Assert.EndsWith("-english", name));
        Assert.All(original.Pictures, picture => Assert.True(AreSame(picture.Value, translated.Pictures[picture.Key])));
    }

    [Fact]
    public void ThePaperGoesOnFromTheScreenOfSaving()
    {
        var (data, pictures) = fixture.Opening(translated: false);
        var paper = pictures[data.History.Paper.Name];
        var save = fixture.Screens.Pictures["save"];

        Assert.Equal((ScreenData.Width, 1088), (paper.Width, paper.Height));
        Assert.All(Enumerable.Range(0, save.Width * save.Height), i => Assert.Equal(save[i % save.Width, i / save.Width], paper[i % save.Width, i / save.Width]));
        // The rest is made of the same four rows up to the end, so it can be longer, and not wider.
        Assert.Empty(data.History.Paper.Columns);
        Assert.Contains(new RepeatedPart(224, 920, 64), data.History.Paper.Rows);
        Assert.Equal(paper.Height - ScreenData.Height - 1, data.History.ScrollPixels);
    }

    [Fact]
    public void TheHistorySaysTheSameInBothLanguages()
    {
        var history = fixture.Opening(translated: true).Data.History;

        Assert.Equal(new HistoryLine(67, 224, Year: null, "JUGDRAL CHRONOLOGY"), history.Japanese.Lines[0]);
        Assert.Equal(new HistoryLine(90, 240, Year: null, "ユグドラル大陸史"), history.Japanese.Lines[1]);
        // A blank of one pixel is not part of the name.
        Assert.Contains(new HistoryLine(74, 576, 452, "ミレトスの嘆き"), history.Japanese.Lines);
        // The original has the end of a line here, which does nothing.
        Assert.Contains(new HistoryLine(74, 960, 757, "グランベル国軍"), history.Japanese.Lines);
        Assert.Equal(new HistoryLine(42, 224, Year: null, "THE JUGDRAL CHRONOLOGY"), history.English!.Lines[0]);
        // The font draws both letters alike.
        Assert.Contains(new HistoryLine(72, 976, Year: null, "the eastern nation of Isaach."), history.English.Lines);
        Assert.Equal(history.Japanese.Lines.Select(line => line.Year).OfType<int>(), history.English.Lines.Select(line => line.Year).OfType<int>());
        Assert.Equal((4, 16, 2, 1, 128), (history.Song, history.StartTicks, history.ScrollTicks, history.CloudTicks, history.HoldTicks));
    }

    [Fact]
    public void TheCardAppearsAndGoesAwayInItsTime()
    {
        var card = fixture.Opening(translated: true).Data.Card;

        Assert.Equal(new TitleColor(1, 0, 0), card.Background);
        Assert.Equal(142, card.FadeIn.Brightness.Length);
        Assert.Equal((0, 1, 15), (card.FadeIn.Brightness[5], card.FadeIn.Brightness[6], card.FadeIn.Brightness[90]));
        // The letters only leave the black at the end.
        Assert.Equal((31, 30, 0), (card.FadeIn.Shade[77], card.FadeIn.Shade[78], card.FadeIn.Shade[138]));
        Assert.Equal(105, card.FadeOut.Brightness.Length);
        Assert.Equal((15, 14, 1), (card.FadeOut.Brightness[6], card.FadeOut.Brightness[7], card.FadeOut.Brightness[104]));
        Assert.Equal((0, 1, 31), (card.FadeOut.Shade[3], card.FadeOut.Shade[4], card.FadeOut.Shade[64]));
        Assert.Equal([new(0, 0), new(6, 0), new(19, -39), new(24, 36), new(35, 59), new(35, 59)], new[] { 93, 94, 96, 97, 119, 223 }.Select(y => card.Lines[y]));
        var chapter = Assert.Single(card.Chapters);
        Assert.Equal(new ChapterCard(0, 0x6B, 200, new TitlePart("card-0", 64, 96), new TitlePart("card-0-english", 64, 80)), chapter);
    }

    [Fact]
    public void TheCardsOfTheOtherChaptersAreReadInTheSameWay()
    {
        var chapters = Enumerable.Range(0, CardExtractor.ChapterCount).ToArray();
        var (card, pictures) = new CardExtractor(fixture.Original, fixture.Translation).Extract(chapters);

        Assert.Equal(chapters, card.Chapters.Select(chapter => chapter.Chapter));
        // The texture, and a name in each language.
        Assert.Equal(1 + 2 * chapters.Length, pictures.Count);
        Assert.Null(card.Chapters[^1].Song);
        Assert.Contains("no card", Assert.Throws<RomException>(() => new CardExtractor(fixture.Original).Extract(CardExtractor.ChapterCount)).Message);
    }

    [Theory]
    [InlineData(0x91B34C, "unknown row")] // The first row of the paper.
    [InlineData(0x91B34F, "year", 1)] // The title turns into a year without a text.
    [InlineData(0x91B52D, "unknown addresses")]
    [InlineData(0x91B22B, "somewhere unknown")]
    [InlineData(0x91B2D3, "unknown letter")] // The first letter of the title.
    [InlineData(0x8D9CB9, "unknown control", 0x03)] // The first text clears the screen.
    [InlineData(0x91E71D, "unknown at")] // How many letters of the menus are copied.
    [InlineData(0x91DFF1, "unknown at")] // That the clouds are taken from the letters.
    [InlineData(0x91B173, "unknown frames")]
    [InlineData(0x91DFA7, "unknown height")]
    [InlineData(0x91E776, "another instruction")]
    [InlineData(0x91E777, "unknown time", 0)] // How long the end stays.
    [InlineData(0x80F52F, "unknown at")] // That the texture is added to the letters.
    [InlineData(0x80F42F, "copied")]
    [InlineData(0x80F448, "copied")] // From where the name is copied.
    [InlineData(0x80F44F, "copied")] // And to where.
    [InlineData(0x91F953, "unknown at")] // How the texture goes up.
    [InlineData(0x80F375, "unknown at")] // That the table is for the sides of the texture.
    [InlineData(0x91F873, "unknown time")] // How long the card stays.
    [InlineData(0x91F7D3, "another instruction")]
    [InlineData(0x91F799, "before it appears", 0x10)] // How many steps the letters take.
    [InlineData(0x91F995, "unknown size", 0)]
    [InlineData(0x91F995, "unknown size", 0x31)]
    [InlineData(0x91FA10, "unknown size", 0x4C)]
    [InlineData(0x91F995, "unknown size", 0x32)] // One more line than the table has.
    [InlineData(0x91FA10, "unknown size", 0x4E)]
    [InlineData(0x91F989, "unknown address", 0xAF)] // Where each table is: one more entry than it should.
    [InlineData(0x91FA05, "unknown address", 0x29)]
    [InlineData(0x91F7AE, "unknown address", 0xB9)] // The songs of the cards.
    [InlineData(0x91F843, "unknown address", 0x74)] // How long they stay.
    [InlineData(0x80F430, "unknown address", 0xA7)] // The letters of the names.
    [InlineData(0x80F3E3, "unknown address", 0x9F)] // The maps of the names.
    [InlineData(0x91B29D, "unknown address", 0xD4)] // The letters of the title.
    [InlineData(0x91B2CE, "unknown size", 0x11)] // How many it has.
    [InlineData(0x91E71A, "unknown address", 0x98)] // What draws them.
    [InlineData(0x91F965, "unknown lines", 0)] // How many lines do not move. For the console, this is the end of the table.
    [InlineData(0x91F965, "unknown lines", 0x82)] // And this, two lines with their own offsets.
    [InlineData(0x91F9E5, "unknown lines", 0)]
    [InlineData(0x91F9E5, "unknown lines", 0x82)]
    [InlineData(0x91F97C, "unknown at", 0x02)] // How many lines each offset is for.
    [InlineData(0x91F9FC, "unknown at", 0x02)]
    [InlineData(0x91B30C, "middle of a tile", 0x15)] // Where the texts start.
    [InlineData(0x91B21B, "middle of a tile", 0x0B)] // The years.
    [InlineData(0x91B27F, "middle of a tile", 0x09)] // The title.
    [InlineData(0x91E70A, "unknown song", 0)] // That of the history.
    [InlineData(0x91F7B8, "unknown song", 0xFF)] // That of the card.
    [InlineData(0x80F44D, "copied", 0)] // How the name is copied.
    [InlineData(0x80F3CA, "does not have", 0x01)] // What goes around the name.
    public void UnknownValuesStopTheExtraction(int address, string problem, byte value = 0x7D)
    {
        var error = Assert.Throws<RomException>(() => new OpeningExtractor(fixture.Damaged(address, value)).Extract());

        Assert.Contains(problem, error.Message);
    }

    [Theory]
    [InlineData(0x91B2F9, "instruction")]
    [InlineData(0x91FB00, "record")] // The size of the first picture.
    [InlineData(0x91FB0E, "record")] // The empty text.
    [InlineData(0x91FB07, "record", 0x9B)] // A place in the middle of a tile.
    [InlineData(0x460030, "not a known letter")]
    [InlineData(0x80F449, "copied")]
    [InlineData(0x91B29D, "unknown address", 0xE1)]
    [InlineData(0x91B2CE, "unknown size", 0x15)]
    public void AnotherTranslationStopsTheExtraction(int address, string problem, byte value = 0x7D)
    {
        var error = Assert.Throws<RomException>(() => new OpeningExtractor(fixture.Original, fixture.DamagedTranslation(address, value)).Extract());

        Assert.Contains(problem, error.Message);
    }

    private static bool AreSame(Image one, Image other) =>
        (one.Width, one.Height) == (other.Width, other.Height)
        && Enumerable.Range(0, one.Width * one.Height).All(i => one[i % one.Width, i / one.Width] == other[i % one.Width, i / one.Width]);
}
