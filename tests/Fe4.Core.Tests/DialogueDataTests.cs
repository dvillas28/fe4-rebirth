using Fe4.Core.Data;

namespace Fe4.Core.Tests;

public sealed class DialogueDataTests : IDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.json");

    public void Dispose() => File.Delete(_file);

    [Fact]
    public void BilingualAndUntranslatedScriptsRoundTrip()
    {
        DialogueCue[] japanese = [new DialogueCommand(DialogueAction.OpenBox), new LoadPortrait(2), new DialogueText("朝")];
        DialogueCue[] english = [new DialoguePause(3), new DialogueText("Morning")];
        new DialogueData(new() { [1] = new(japanese, english), [2] = new(japanese, null) }).Save(_file);

        var loaded = DialogueData.Load(_file).Conversations;
        Assert.Equal(japanese, loaded[1].Japanese);
        Assert.Equal(english, loaded[1].English);
        Assert.Equal(japanese, loaded[2].Japanese);
        Assert.Null(loaded[2].English);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("""[{"text":"a"}]""")]
    [InlineData("""[{"text":"a","cue":"text"}]""")]
    [InlineData("""[{"cue":"text","text":""}]""")]
    [InlineData("""[{"cue":"pause","frames":256}]""")]
    [InlineData("""[{"cue":"loadPortrait","id":0}]""")]
    [InlineData("""[{"cue":"command","action":"unknown"}]""")]
    public void MalformedScriptsIdentifyTheFileAndRecovery(string cues)
    {
        File.WriteAllText(_file, "{\"conversations\":{\"1\":{\"japanese\":" + cues + "}}}");
        var error = Assert.Throws<InvalidDataException>(() => DialogueData.Load(_file));
        Assert.Contains(_file, error.Message);
        Assert.Contains("Run the extractor", error.Message);
    }

    [Theory]
    [InlineData("cue")]
    [InlineData("frames")]
    public void MissingFieldIsNamed(string field)
    {
        new DialogueData(new() { [1] = new([new DialoguePause(0)], null) }).Save(_file);
        MissingField.Check(_file, json => json["conversations"]!["1"]!["japanese"]![0], field,
            () => DialogueData.Load(_file));
    }
}
