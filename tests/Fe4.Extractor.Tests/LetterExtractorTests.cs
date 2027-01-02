using Fe4.Core.Data;

namespace Fe4.Extractor.Tests;

/// <summary>Every letter is compared with the disassembly by tools/compare_letters_with_disassembly.py.</summary>
public sealed class LetterExtractorTests(ExtractedDataFixture fixture) : IClassFixture<ExtractedDataFixture>
{
    [Fact]
    public void ThereAreTheLettersOfBothLanguages()
    {
        var (data, pictures) = new LetterExtractor(fixture.Original, fixture.Translation).Extract();

        Assert.Equal(["english", "japanese"], pictures.Keys.Order());
        Assert.Equal((1180, 151), (data.Japanese.Letters.Length, data.English!.Letters.Length));
        Assert.All([data.Japanese, data.English], sheet => Assert.Equal(
            (LetterSheet.Columns * LetterSheet.Size, sheet.Rows * LetterSheet.Size), (pictures[sheet.Picture].Width, pictures[sheet.Picture].Height)));
        Assert.Equal((12, 11, 8), (WidthOf(data.Japanese, 'あ'), WidthOf(data.Japanese, '例') - 2, WidthOf(data.Japanese, '％')));
        Assert.Equal((7, 2, 3), (WidthOf(data.English, 'A'), WidthOf(data.English, 'I'), WidthOf(data.English, ' ')));

        static int WidthOf(LetterSheet sheet, char letter) => sheet.Widths[sheet.Letters.IndexOf(letter)];
    }

    [Fact]
    public void WithoutTheTranslationThereAreOnlyTheJapaneseOnes()
    {
        var (data, pictures) = new LetterExtractor(fixture.Original).Extract();

        Assert.Null(data.English);
        Assert.Equal(["japanese"], pictures.Keys);
    }

    [Fact]
    public void OnlyTheOriginalPutsSomeLettersCloser()
    {
        var data = new LetterExtractor(fixture.Original, fixture.Translation).Extract().Data;

        Assert.Equal(1417, data.Japanese.Closer.Sum(pair => pair.Before.Length));
        // Only those of the first page of the font, whose only kanji are numbers.
        Assert.DoesNotContain(
            data.Japanese.Closer.SelectMany(pair => pair.Before.Append(pair.Next)),
            letter => letter is >= '一' and <= '龯' && !"一二三四五六七八九十".Contains(letter));
        Assert.Empty(data.English!.Closer);
    }

    [Fact]
    public void EveryTextOfTheOriginalCanBeWrittenWithThem()
    {
        var letters = new LetterExtractor(fixture.Original, fixture.Translation).Extract().Data;
        var (data, skills) = (fixture.Data, fixture.SkillDescriptions(translated: true).Skills);
        var narration = fixture.PrologueNarration(translated: true).Data.Steps.OfType<Narrate>().Select(step => step.Text);
        var conversations = fixture.PrologueDialogue(translated: true).Data.Conversations.Values.Concat(narration).ToArray();
        var japanese = data.Characters.Select(row => row.JapaneseName)
            .Concat(data.Classes.Select(row => row.JapaneseName))
            .Concat(data.Items.SelectMany(row => new[] { row.JapaneseName, row.JapaneseDescription }))
            .Concat(skills.Select(skill => skill.Japanese))
            .Concat(fixture.Terrain.Terrains.Select(terrain => terrain.JapaneseName))
            .Concat(fixture.Prologue.Locations.Select(place => place.JapaneseName))
            .Concat(conversations.SelectMany(text => TextsOf(text.Japanese)));
        var english = data.Characters.Select(row => row.EnglishName)
            .Concat(data.Classes.Select(row => row.EnglishName))
            .Concat(data.Items.SelectMany(row => new[] { row.EnglishName, row.EnglishDescription }))
            .Concat(skills.Select(skill => skill.English))
            .Concat(fixture.Terrain.Terrains.Select(terrain => terrain.EnglishName))
            .Concat(fixture.Prologue.Locations.Select(place => place.EnglishName))
            .Concat(conversations.SelectMany(text => TextsOf(text.English ?? [])));

        Assert.Empty(string.Concat(japanese).Except(letters.Japanese.Letters));
        Assert.Empty(string.Concat(english).Except(letters.English!.Letters));

        static IEnumerable<string> TextsOf(IEnumerable<DialogueCue> cues) => cues.OfType<DialogueText>().Select(cue => cue.Text);
    }

    [Theory]
    [InlineData(0x918686, "put together", 0x7D)]
    [InlineData(0x919971, "width", 0)] // That of the first letter of the font.
    [InlineData(0x8795BE, "tile", 0x40)] // Whether the upper half of a sign of the menus is turned.
    public void UnknownValuesStopTheExtraction(int address, string problem, byte value)
    {
        var error = Assert.Throws<RomException>(() => new LetterExtractor(fixture.Damaged(address, value)).Extract());

        Assert.Contains(problem, error.Message);
    }
}
