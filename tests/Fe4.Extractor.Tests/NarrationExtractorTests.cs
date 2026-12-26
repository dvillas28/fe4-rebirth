using Fe4.Core.Data;

namespace Fe4.Extractor.Tests;

public sealed class NarrationExtractorTests(ExtractedDataFixture fixture) : IClassFixture<ExtractedDataFixture>
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PrologueSurvivesSavingWithOrWithoutTranslation(bool translated)
    {
        var extracted = fixture.PrologueNarration(translated);
        var folder = Directory.CreateTempSubdirectory();
        try
        {
            extracted.Save(folder.FullName);
            var loaded = NarrationData.Load(Path.Combine(folder.FullName, "chapters", "prologue-narration.json"));
            Assert.Equal(52, loaded.Steps.Length);
            Assert.Equal(extracted.Data.Steps.Where(step => step is not Narrate), loaded.Steps.Where(step => step is not Narrate));
            Assert.Equal(new PlaceCamera(21, 30), loaded.Steps[2]);
            Assert.Equal([MapRegion.Agustria, MapRegion.Verdane], loaded.Steps.OfType<HighlightRegion>().Select(step => step.Region));
            Assert.IsType<FadeOutWorldMap>(loaded.Steps[^1]);

            Conversation[] texts = [.. loaded.Steps.OfType<Narrate>().Select(step => step.Text)];
            Assert.Equal(6, texts.Length);
            foreach (var (original, text) in extracted.Data.Steps.OfType<Narrate>().Select(step => step.Text).Zip(texts))
            {
                Assert.Equal(original.Japanese, text.Japanese);
                Assert.Equal(original.English, text.English);
                Assert.Equal(translated, text.English is not null);
            }

            Assert.Equal(new HighlightCue(MapRegion.Grannvale), texts[0].Japanese[0]);
            Assert.StartsWith("ユグドラル", texts[0].Japanese.OfType<DialogueText>().First().Text);
            Assert.Equal(new ShowMarker(X: 114, Y: 120, Slot: 0, Marker: 1), texts[1].Japanese[0]);
            Assert.Contains(new DialogueCommand(DialogueAction.SpaceFourPixels), texts[5].Japanese);
            Assert.Contains(new LoadMapPortrait(Slot: 2, Id: 1), texts[5].Japanese);
            Assert.Contains(new FadeInMapPortrait(Slot: 2, X: 180, Y: 6), texts[5].Japanese);

            Assert.Equal(
                [1, 12, 23, 77, 177, 580, 582, 635, 636, 637, 638],
                Directory.GetFiles(Path.Combine(folder.FullName, "world-map", "portraits"), "*.png")
                    .Select(file => int.Parse(Path.GetFileNameWithoutExtension(file))).Order());
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public void PortraitsOnTheMapChangeOneColor()
    {
        var portraits = new PortraitExtractor(fixture.Original);
        var (usual, onMap) = (portraits.Extract(1), portraits.ExtractForWorldMap(1));
        var changes = (from y in Enumerable.Range(0, 64)
                       from x in Enumerable.Range(0, 80)
                       where usual[x, y] != onMap[x, y]
                       select (usual[x, y], onMap[x, y])).Distinct();
        Assert.Equal((new Rgba(24, 24, 24, 255), new Rgba(107, 107, 107, 255)), Assert.Single(changes));
    }

    [Fact]
    public void EveryKnownStepIsRead()
    {
        byte[] script =
        [
            0x0E, 5, 0x12, 1, 2, 0x34, 50, 0, 0x3A, 3, 4, 0x4F, 0x51, 0, 2, 1, 0, 0x5B, 10,
            0x58, 0x30, 0, 0xC0, 0xFD, 0x5A, 0x50, 0xFF, 0xFF,
        ];
        var rom = new byte[0x40];
        script.CopyTo(rom, 0);
        ((byte[])[0x10, 1]).CopyTo(rom, 0x30);
        var steps = new NarrationExtractor(new Rom(rom)).Read(0xC00000);
        EventStep[] others =
        [
            new PlayMusic(5), new PlaySound(0x201), new Pause(50), new PlaceCamera(3, 4), new FadeInWorldMap(),
            new ScrollWorldMap(512, 1), new HighlightRegion(MapRegion.UnifiedThracia),
            new WaitForScene(), new ClearNarration(), new FadeOutWorldMap(),
        ];
        Assert.Equal(others, steps.Where(step => step is not Narrate));
        var text = Assert.IsType<Narrate>(steps[7]).Text;
        Assert.Equal([new DialogueText("あ")], text.Japanese);
        Assert.Null(text.English);
    }

    [Theory]
    [InlineData(0x52, 0)]
    [InlineData(0x5B, 11)]
    [InlineData(0x3A, 64)]
    [InlineData(0x3A, 0, 64)]
    [InlineData(0x51, 0, 4)]
    [InlineData(0x51, 0, 0, 0, 4)]
    public void UnknownStepSaysWhereItIs(byte command, byte operand, params int[] others)
    {
        byte[] script = [0xFD, command, operand, .. others.Select(value => (byte)value), 0, 0, 0, 0];
        var extractor = new NarrationExtractor(new Rom(script));
        var error = Assert.Throws<RomException>(() => extractor.Read(0xC00000));
        Assert.Contains($"Unknown command ${command:X2} with ${operand:X2} at $C00001", error.Message);
    }

    [Fact]
    public void EmptyScriptIsAnError()
    {
        var extractor = new NarrationExtractor(new Rom([0xFF, 0xFF]));
        Assert.Contains("is empty", Assert.Throws<RomException>(() => extractor.Read(0xC00000)).Message);
    }

    [Fact]
    public void MissingEndStopsTheReader()
    {
        var extractor = new NarrationExtractor(new Rom([.. Enumerable.Repeat((byte)0xFD, 0x300)]));
        Assert.Contains("does not end", Assert.Throws<RomException>(() => extractor.Read(0xC00000)).Message);
    }

    [Fact]
    public void TextsChangeTheMapInOrder()
    {
        var reader = new DialogueReader(new Rom([
            0, 0x86, 8, 0x10, 0, 0x80, 1, 2, 0x0E, 0x5E, 0, 0x82, 0x0A, 3, 2, 0, 0x83, 4, 5, 6,
            0, 0x84, 2, 0, 0x81, 6, 0, 0x87, 1,
        ]), english: false, onWorldMap: true);
        DialogueCue[] expected =
        [
            new HighlightCue(MapRegion.Grannvale), new DialogueText("あ"), new ShowMarker(X: 1, Y: 2, Slot: 7, Marker: 47),
            new LoadMapPortrait(Slot: 5, Id: 515), new FadeInMapPortrait(Slot: 2, X: 5, Y: 6), new FadeOutMapPortrait(Slot: 1),
            new HideMarker(Slot: 3), new EndHighlightCue(),
        ];
        Assert.Equal(expected, reader.Read(0xC00000));
    }

    [Theory]
    [InlineData("marker slot $10", 0x81, 0x10)]
    [InlineData("marker slot $03", 0x81, 0x03)]
    [InlineData("marker $60", 0x80, 0, 0, 0, 0x60)]
    [InlineData("portrait slot $0C", 0x84, 0x0C)]
    [InlineData("region $0B", 0x86, 0x0B)]
    [InlineData("map command $85", 0x85)]
    [InlineData("command $88", 0x88)]
    public void UnknownMapCommandsAreErrors(string problem, params int[] command)
    {
        byte[] script = [0, .. command.Select(value => (byte)value), 1];
        var reader = new DialogueReader(new Rom(script), english: false, onWorldMap: true);
        var error = Assert.Throws<RomException>(() => reader.Read(0xC00000));
        Assert.Contains($"Unknown {problem} at ${0xC00000 + command.Length:X6}", error.Message);
    }

    [Fact]
    public void OnlyTheNarratorCanChangeTheMap()
    {
        var reader = new DialogueReader(new Rom([0, 0x87, 1]), english: false);
        Assert.Contains("Unknown command $87", Assert.Throws<RomException>(() => reader.Read(0xC00000)).Message);
    }
}
