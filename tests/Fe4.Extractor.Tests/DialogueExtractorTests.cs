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
            Assert.Equal(34, loaded.Conversations.Count);
            Assert.Equal(22, Directory.GetFiles(Path.Combine(folder.FullName, "portraits"), "*.png").Length);
            foreach (var (id, original) in extracted.Data.Conversations)
            {
                Assert.Equal(original.Japanese, loaded.Conversations[id].Japanese);
                Assert.Equal(original.English, loaded.Conversations[id].English);
                Assert.Equal(translated, loaded.Conversations[id].English is not null);
            }

            var first = loaded.Conversations[0xB18771];
            Assert.Equal([7, 23], first.Japanese.OfType<LoadPortrait>().Select(p => p.Id));
            Assert.Contains(new DialoguePause(16), first.Japanese);
            Assert.Contains(new DialogueCommand(DialogueAction.SpaceOnePixel), first.Japanese);
            Assert.StartsWith("エー", first.Japanese.OfType<DialogueText>().First().Text);
            if (translated)
            {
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
}
