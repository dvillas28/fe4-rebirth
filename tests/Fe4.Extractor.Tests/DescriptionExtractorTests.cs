using System.Text;
using Fe4.Core.Data;

namespace Fe4.Extractor.Tests;

public sealed class DescriptionExtractorTests(ExtractedDataFixture fixture) : IClassFixture<ExtractedDataFixture>
{
    private const int ItemRecords = 0x507000;
    private const int ItemPicture = 0x508000;
    private const int SkillPointers = 0x9AC56;
    private const int SkillTexts = 0x9ABF9;
    private const int PictureTiles = 16;

    [Theory]
    [InlineData(0, null, null)]
    [InlineData(14, "しゅびりょく＋７", "Defense +7.")]
    // The picture lacks the outline after the last letter.
    [InlineData(119, "まほうぼうぎょ　＋５", "Resistance +5.")]
    // The original breaks it in lines with two spaces.
    [InlineData(107, "けいけんちを　２ばいもらえる", "Doubles the user's experience gain.")]
    public void ItemsSayWhatTheyDo(int id, string? japanese, string? english)
    {
        var item = fixture.Data.Items[id];

        Assert.Equal((japanese, english), (item.JapaneseDescription, item.EnglishDescription));
        Assert.Equal((japanese, null), (fixture.JapaneseData.Items[id].JapaneseDescription, fixture.JapaneseData.Items[id].EnglishDescription));
    }

    [Fact]
    public void ARepeatedLineIsReadOnce() =>
        Assert.EndsWith("within 10 spaces into a berserker rage.", fixture.Data.Items[101].EnglishDescription);

    [Fact]
    public void SkillsSayWhatTheyDo()
    {
        var skills = fixture.SkillDescriptions(translated: true);

        Assert.Equal(18, skills.Skills.Length);
        Assert.Equal(
            new SkillDescription(Skill.Paragon, "けいけんちを　２ばいもらえる", "Doubles user's experience gain."), skills.Of(Skill.Paragon));
        Assert.Null(skills.Of(Skill.Canto));
        Assert.All(skills.Skills, text => Assert.NotNull(text.English));
        Assert.Equal(
            skills.Skills.Select(text => text with { English = null }), fixture.SkillDescriptions(translated: false).Skills);
    }

    [Fact]
    public void LinesAreJoined()
    {
        var rom = WithItem("If agile", "attack.", "", "Illusion", "lasts", "lasts");

        Assert.Equal("If agile attack. Illusion lasts", Read(rom));
    }

    [Fact]
    public void ALineCanLoseTheOutlineAfterItsLastLetter()
    {
        // With 16 letters, the last column falls where the next line starts.
        var line = new string('m', SyntheticLabelRom.LettersPerLabel + 1);

        Assert.Equal($"{line} attack.", Read(WithItem(line, "attack.")));
    }

    [Fact]
    public void AnItemWithABlankPictureHasNoDescription() => Assert.Null(Read(WithItem("", "", "", "", "", "")));

    [Theory]
    [InlineData(0)]
    [InlineData(17)]
    public void AnUnknownSizeStopsTheExtraction(byte tiles)
    {
        var rom = WithItem("Sleep", "", "", "", "", "");
        rom.Image[ItemRecords] = tiles;

        Assert.Contains($"item 7: a picture of {tiles} tiles", Assert.Throws<RomException>(() => Read(rom)).Message);
    }

    [Fact]
    public void AnUnknownLetterStopsTheExtraction()
    {
        var rom = WithItem("Sleep", "", "", "", "", "");
        rom.Image[ItemPicture + 14] ^= 1;
        rom.Image[ItemPicture + 15] ^= 1;

        var error = Assert.Throws<RomException>(() => Read(rom));

        Assert.Contains("item 7", error.Message);
        Assert.Contains($"0x{ItemPicture:X}", error.Message);
    }

    [Fact]
    public void AnItemOutsideOfTheTableStopsTheExtraction()
    {
        var descriptions = new DescriptionExtractor(new Rom(new byte[0x100000]), new Rom(new SyntheticLabelRom().Image));

        Assert.Contains("item 7", Assert.Throws<RomException>(() => descriptions.EnglishOfItem(7, nameId: 138)).Message);
    }

    [Fact]
    public void ASkillWithoutItsDescriptionStopsTheExtraction()
    {
        var image = WithSkillTexts();
        image.AsSpan(SkillTexts + 4 * 3, 3).Clear();

        var error = Assert.Throws<RomException>(() => new DescriptionExtractor(new Rom(image)).OfSkills());

        Assert.Contains("Skill 4 at $89AC05 has no description", error.Message);
    }

    [Fact]
    public void ADescriptionOfAnUnknownSkillStopsTheExtraction()
    {
        var image = WithSkillTexts();
        image[SkillTexts + 2] = 0x89;

        var error = Assert.Throws<RomException>(() => new DescriptionExtractor(new Rom(image)).OfSkills());

        Assert.Contains("Skill 0 at $89ABF9 has a description", error.Message);
    }

    [Fact]
    public void ThePictureOfAnotherSkillStopsTheExtraction()
    {
        var english = new SyntheticLabelRom();
        for (var row = 0; row < 2; row++)
        {
            english.DrawLine(ItemPicture + row * PictureTiles * 32, PictureTiles, 0, row == 0 ? "Wrath" : "Attacks.");
        }

        for (var number = 0; number < 31; number++)
        {
            english.Image[SkillPointers + number * 3 + 1] = ItemPicture >> 8 & 0xFF;
            english.Image[SkillPointers + number * 3 + 2] = ItemPicture >> 16;
        }

        var descriptions = new DescriptionExtractor(new Rom(WithSkillTexts()), new Rom(english.Image));

        Assert.Contains("Pavise: the picture at 0x508000 is of 'Wrath'", Assert.Throws<RomException>(descriptions.OfSkills).Message);
    }

    private static string? Read(SyntheticLabelRom rom) =>
        new DescriptionExtractor(new Rom(new byte[0x100000]), new Rom(rom.Image)).EnglishOfItem(7, nameId: 0);

    private static SyntheticLabelRom WithItem(params string[] lines)
    {
        var rom = new SyntheticLabelRom();
        rom.Image[ItemRecords] = (byte)(lines.Length * 8);
        rom.Image[ItemRecords + 2] = ItemPicture >> 8 & 0xFF;
        rom.Image[ItemRecords + 3] = ItemPicture >> 16;
        for (var i = 0; i < lines.Length; i++)
        {
            rom.DrawLine(ItemPicture + i / 2 * PictureTiles * 32, PictureTiles, i % 2 * 8, lines[i]);
        }

        return rom;
    }

    /// <summary>The same text for every skill that has one.</summary>
    private static byte[] WithSkillTexts()
    {
        var image = new byte[0x100000];
        foreach (var number in new[] { 2, 3, 4, 5, 6, 8, 12, 14, 15, 16, 17, 18, 19, 20, 21, 24, 25, 28 })
        {
            new byte[] { 0x00, 0xA0, 0x89 }.CopyTo(image, SkillTexts + number * 3);
        }

        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        Encoding.GetEncoding(932).GetBytes("ねむる").CopyTo(image, 0x9A000);
        return image;
    }
}
