namespace Fe4.Extractor.Tests;

public class EnglishNameExtractorTests
{
    private const int CharacterTextsOffset = 0x505C00;

    [Theory]
    [InlineData("Isaach")]
    [InlineData("Iron lance")]
    [InlineData("Chagall")]
    [InlineData("Riddell's")]
    [InlineData("Lopt. Bishop")]
    [InlineData("Gáe Bolg")]
    [InlineData("Mjölnir")]
    [InlineData("André")]
    public void ALabelIsReadLetterByLetter(string name) =>
        Assert.Equal(name, new SyntheticLabelRom().WithLabel(name).Read());

    [Fact]
    public void ALabelCanFillItsWidth()
    {
        var name = new string('m', SyntheticLabelRom.LettersPerLabel);

        Assert.Equal(name, new SyntheticLabelRom().WithLabel(name).Read());
    }

    [Fact]
    public void AnUnknownLetterIsRejected()
    {
        // The font has this one, but no name uses it.
        const int DottedA = 0x8C;

        AssertRejected(
            new SyntheticLabelRom().WithLabel(SyntheticLabelRom.CodeOf('B'), DottedA), "not a known letter");
    }

    [Fact]
    public void AStrayPixelIsRejected()
    {
        var rom = new SyntheticLabelRom().WithLabel("Sage");
        // The last row of the third tile, to the right of the last letter.
        rom.Image[SyntheticLabelRom.PictureOffset + 5 * 16 + 14] = 1;
        rom.Image[SyntheticLabelRom.PictureOffset + 5 * 16 + 15] = 1;

        AssertRejected(rom, "not a known letter");
    }

    [Fact]
    public void AnAmbiguousLabelIsRejected()
    {
        var rom = new SyntheticLabelRom();
        rom.Repeat('n', shape: 'u');

        AssertRejected(rom.WithLabel("Aura"), "'Aura' or 'Anra'", "'Anra' or 'Aura'");
    }

    [Theory]
    [InlineData("")]
    [InlineData(" Sage")]
    public void ALabelWithoutANameAtItsStartIsRejected(string name) =>
        AssertRejected(new SyntheticLabelRom().WithLabel(name), "is empty");

    [Fact]
    public void AColorThatLettersDoNotUseIsRejected()
    {
        var rom = new SyntheticLabelRom().WithLabel("Sage");
        rom.Image[SyntheticLabelRom.PictureOffset] = 0xFF;
        rom.Image[SyntheticLabelRom.PictureOffset + 1] = 0;

        AssertRejected(rom, "color 1");
    }

    [Theory]
    [InlineData(0, SyntheticLabelRom.PictureOffset)]
    [InlineData(9, SyntheticLabelRom.PictureOffset)]
    [InlineData(4, 0x3FFFFF)]
    public void ARecordThatIsNotALabelIsRejected(int width, int pictureOffset)
    {
        var rom = new SyntheticLabelRom();
        rom.WriteRecord(width, pictureOffset);

        AssertRejected(rom, "there is no label");
    }

    [Fact]
    public void ACutPictureIsRejected()
    {
        var rom = new SyntheticLabelRom();
        rom.WriteRecord(4, rom.Image.Length - 100);

        AssertRejected(rom, "outside the ROM");
    }

    [Fact]
    public void ANameOutsideItsTableIsRejected()
    {
        var names = new EnglishNameExtractor(new Rom(new SyntheticLabelRom().Image));

        Assert.Contains("character 64", Assert.Throws<RomException>(() => names.OfCharacter(64, nameId: 570)).Message);
        Assert.Contains("class 72", Assert.Throws<RomException>(() => names.OfClass(72)).Message);
        Assert.Contains("item 5", Assert.Throws<RomException>(() => names.OfItem(5, nameId: 138)).Message);
        Assert.Contains("terrain 26", Assert.Throws<RomException>(() => names.OfTerrain(26)).Message);
        Assert.Contains("castle 2", Assert.Throws<RomException>(() => names.OfCastle(2, nameId: 46)).Message);
    }

    [Fact]
    public void OnlyPlayableCharactersUseTheText()
    {
        var rom = new SyntheticLabelRom().WithLabel("Label");
        byte[] text = [9, .. "Text".Select(letter => (byte)SyntheticLabelRom.CodeOf(letter)), 1];
        text.CopyTo(rom.Image, CharacterTextsOffset);
        var names = new EnglishNameExtractor(new Rom(rom.Image));

        Assert.Equal("Text", names.OfCharacter(1, nameId: 0));
        Assert.Equal("Label", names.OfCharacter(64, nameId: 0));
    }

    [Theory]
    [InlineData(1, "Empty")]
    [InlineData(0x10, "Unterminated")]
    public void APlayableNameNeedsLettersAndATerminator(byte code, string reason)
    {
        var rom = new SyntheticLabelRom();
        rom.Image.AsSpan(CharacterTextsOffset, 16).Fill(code);
        var names = new EnglishNameExtractor(new Rom(rom.Image));

        var error = Assert.Throws<RomException>(() => names.OfCharacter(1, nameId: 0));
        Assert.Contains(reason, error.Message);
        Assert.Contains("character 1", error.Message);
        Assert.Contains("0x505C00", error.Message);
    }

    [Fact]
    public void AnUnknownCodeInTheTextIsRejected()
    {
        var rom = new SyntheticLabelRom();
        rom.Image[CharacterTextsOffset] = 0xF0;
        var names = new EnglishNameExtractor(new Rom(rom.Image));

        var error = Assert.Throws<RomException>(() => names.OfCharacter(1, nameId: 0));
        Assert.Contains("$F0", error.Message);
        Assert.Contains("character 1", error.Message);
    }

    /// <summary>The error must say whose label it is, where it is and one of the reasons.</summary>
    private static void AssertRejected(SyntheticLabelRom rom, params string[] reasons)
    {
        var error = Assert.Throws<RomException>(rom.Read);
        Assert.Contains("item 7", error.Message);
        Assert.Contains($"0x{SyntheticLabelRom.RecordOffset:X}", error.Message);
        Assert.Contains(reasons, error.Message.Contains);
    }
}
