using Fe4.Core.Data;

namespace Fe4.Extractor.Tests;

public sealed class DialogueExtractorTests(ExtractedDataFixture fixture) : IClassFixture<ExtractedDataFixture>
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PrologueSurvivesSavingWithOrWithoutTranslation(bool translated)
    {
        var extracted = fixture.PrologueDialogue(translated);
        var folder = Directory.CreateTempSubdirectory();
        try
        {
            extracted.Save(folder.FullName);
            var loaded = DialogueData.Load(Path.Combine(folder.FullName, "chapters", "prologue-dialogue.json"));
            Assert.Equal(40, loaded.Conversations.Count);
            Assert.Equal(22, Directory.GetFiles(Path.Combine(folder.FullName, "portraits"), "*.png").Length);
            var midir = extracted.Portraits[7];
            Assert.Equal(default(Rgba), midir[0, 0]);
            Assert.Equal(new Rgba(33, 165, 16, 255), midir[24, 12]);
            Assert.Equal(new Rgba(239, 198, 132, 255), midir[63, 39]);
            Assert.Equal(new Rgba(214, 165, 99, 255), midir[63, 55]);
            foreach (var (id, original) in extracted.Data.Conversations)
            {
                Assert.Equal(original.Japanese, loaded.Conversations[id].Japanese);
                Assert.Equal(original.English, loaded.Conversations[id].English);
                Assert.Equal(translated, loaded.Conversations[id].English is not null);
            }

            // The names of the castles, that of Yngvi first. The translation has blanks before them.
            string?[] castles = [.. new[] { 0x8D9118, 0x8D9110 }.Select(name => loaded.Conversations[name])
                .Select(name => string.Concat((name.English ?? name.Japanese).OfType<DialogueText>().Select(text => text.Text)))];
            Assert.Equal(translated ? ["Jungby", "Chalphy"] : ["ユングヴィ", "シアルフィ"], castles);

            // What Quan says when he arrives home, and Ethlyn's reply.
            var (quan, ethlyn) = (loaded.Conversations[0x8CF168], loaded.Conversations[0x8CFA2D]);
            Assert.StartsWith("ただ", string.Concat(quan.Japanese.OfType<DialogueText>().Select(text => text.Text)));
            Assert.Equal(new DialogueCommand(DialogueAction.SelectLeft), quan.Japanese[0]);
            Assert.Equal(new DialogueCommand(DialogueAction.SelectRight), ethlyn.Japanese[0]);
            Assert.Equal(new DialogueCommand(DialogueAction.WaitForInput), ethlyn.Japanese[^1]);
            Assert.DoesNotContain(quan.Japanese.Concat(ethlyn.Japanese), cue => cue is LoadPortrait);

            var first = loaded.Conversations[0xB18771];
            Assert.Equal([7, 23], first.Japanese.OfType<LoadPortrait>().Select(p => p.Id));
            Assert.Contains(new DialoguePause(16), first.Japanese);
            Assert.Contains(new DialogueCommand(DialogueAction.SpaceOnePixel), first.Japanese);
            Assert.StartsWith("エー", first.Japanese.OfType<DialogueText>().First().Text);
            if (translated)
            {
                // Naga opens the default left box without a preceding side command.
                var talk = loaded.Conversations[0xAE8000].English!;
                Assert.Equal(new DialogueCommand(DialogueAction.OpenBox), talk[0]);
                Assert.Equal(new LoadPortrait(17), talk[1]);
                Assert.Equal(new DialogueCommand(DialogueAction.SelectRight), talk[2]);
                Assert.StartsWith("Milady", first.English!.OfType<DialogueText>().First().Text);
                Assert.Equal(new LoadPortrait(7), loaded.Conversations[0xB18ECD].English![2]);
            }
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData(false, 0, 0x41, "command")]
    [InlineData(false, 9, 0xFF, "letter")]
    [InlineData(true, 9, 0xFF, "letter")]
    [InlineData(true, 9, 0x0A, "font")]
    [InlineData(false, 9, 0x0F, "control")]
    public void UnknownBytesIncludeScriptAndPosition(bool english, byte first, byte bad, string kind)
    {
        var reader = new DialogueReader(new Rom([first, bad, 1]), english);
        var address = english ? 0 : 0xC00000;
        var error = Assert.Throws<RomException>(() => reader.Read(address));
        Assert.Contains($"Unknown {kind} ${bad:X2} at ${address + 1:X6}", error.Message);
        Assert.Contains($"dialogue ${address:X6}", error.Message);
    }

    [Fact]
    public void NewEventReferenceRequiresACorrespondingPointer()
    {
        var events = fixture.PrologueEvents;
        var changed = events with { Opening = [.. events.Opening, new Speak(0xB1FFFF)] };
        var error = Assert.Throws<RomException>(() => fixture.PrologueDialogue(false, changed));
        Assert.Contains("$B1FFFF", error.Message);
    }

    [Fact]
    public void CommandsAndOperandsStayInOrderAcrossFontChanges()
    {
        var reader = new DialogueReader(new Rom([
            6, 0, 0x3D, 0, 0x3F, 1, 2, 9, 0x10, 10, 0x18, 9, 0x11,
            2, 0, 0x1D, 8, 8, 4, 7, 3, 0, 0x29, 0, 0x40, 0, 0x3E, 1,
        ]), false);
        DialogueCue[] expected =
        [
            new DialogueCommand(DialogueAction.SelectLeft), new DialogueCommand(DialogueAction.OpenBox),
            new LoadPortrait(513), new DialogueText("あ"), new DialogueCommand(DialogueAction.SpaceOnePixel),
            new DialogueText("い"), new DialogueCommand(DialogueAction.NewLine), new DialoguePause(8),
            new DialogueCommand(DialogueAction.WaitForInput), new DialogueCommand(DialogueAction.Scroll),
            new DialogueCommand(DialogueAction.SelectRight), new DialogueCommand(DialogueAction.Clear),
            new DialogueCommand(DialogueAction.ScrollAll), new DialogueCommand(DialogueAction.UnloadPortrait),
            new DialogueCommand(DialogueAction.CloseBox),
        ];
        Assert.Equal(expected, reader.Read(0xC00000));
    }

    [Fact]
    public void MissingEndStopsTheReader()
    {
        var reader = new DialogueReader(new Rom([.. Enumerable.Repeat((byte)0x10, 0x2000)]), false);
        Assert.Contains("Missing end", Assert.Throws<RomException>(() => reader.Read(0xC00000)).Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(697)]
    public void UnknownPortraitStopsBeforeReadingTables(int id)
    {
        var portraits = new PortraitExtractor(new Rom([]));
        Assert.Contains($"Unknown portrait {id}", Assert.Throws<RomException>(() => portraits.Extract(id)).Message);
    }
}
