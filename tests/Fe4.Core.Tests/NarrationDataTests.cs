using Fe4.Core.Data;

namespace Fe4.Core.Tests;

public sealed class NarrationDataTests : IDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.json");

    public void Dispose() => File.Delete(_file);

    [Fact]
    public void EveryStepAndCueRoundTrips()
    {
        DialogueCue[] japanese =
        [
            new HighlightCue(MapRegion.Verdane), new EndHighlightCue(), new ShowMarker(255, 0, 7, 47), new HideMarker(7),
            new LoadMapPortrait(5, 1), new FadeInMapPortrait(5, 0, 255), new FadeOutMapPortrait(0), new DialogueText("朝"),
            new DialogueCommand(DialogueAction.SpaceFourPixels), new DialoguePause(0),
        ];
        DialogueCue[] english = [new DialogueText("Morning")];
        EventStep[] others =
        [
            new PlayMusic(1), new PlaySound(2), new Pause(3), new WaitForScene(), new PlaceCamera(63, 0),
            new FadeInWorldMap(), new ScrollWorldMap(0, 1023), new HighlightRegion(MapRegion.UnifiedThracia),
            new ClearNarration(), new FadeOutWorldMap(),
        ];
        new NarrationData([.. others, new Narrate(new(japanese, english)), new Narrate(new(japanese, null))]).Save(_file);

        var loaded = NarrationData.Load(_file).Steps;
        Assert.Equal(others, loaded[..^2]);
        Conversation[] texts = [.. loaded.OfType<Narrate>().Select(step => step.Text)];
        Assert.Equal(japanese, texts[0].Japanese);
        Assert.Equal(english, texts[0].English);
        Assert.Equal(japanese, texts[1].Japanese);
        Assert.Null(texts[1].English);
    }

    [Theory]
    [InlineData("""{"step":"unknown"}""")]
    [InlineData("""{"step":"remember","event":1}""")]
    [InlineData("""{"step":"scrollWorldMap","x":1024,"y":0}""")]
    [InlineData("""{"step":"placeCamera","x":0,"y":64}""")]
    [InlineData("""{"step":"placeCamera","x":268435456,"y":0}""")]
    [InlineData("""{"step":"highlightRegion","region":"atlantis"}""")]
    [InlineData("""{"step":"narrate","text":{"japanese":[]}}""")]
    [InlineData("""{"step":"narrate","text":{"japanese":[{"cue":"loadPortrait","id":1}]}}""")]
    [InlineData("""{"step":"narrate","text":{"japanese":[{"cue":"command","action":"openBox"}]}}""")]
    [InlineData("""{"step":"narrate","text":{"japanese":[{"cue":"showMarker","x":0,"y":0,"slot":0,"marker":48}]}}""")]
    [InlineData("""{"step":"narrate","text":{"japanese":[{"cue":"hideMarker","slot":8}]}}""")]
    [InlineData("""{"step":"narrate","text":{"japanese":[{"cue":"fadeOutMapPortrait","slot":6}]}}""")]
    public void MalformedNarrationsIdentifyTheFileAndRecovery(string step)
    {
        File.WriteAllText(_file, "{\"steps\":[" + step + "]}");
        var error = Assert.Throws<InvalidDataException>(() => NarrationData.Load(_file));
        Assert.Contains(_file, error.Message);
        Assert.Contains("Run the extractor", error.Message);
    }

    [Theory]
    [InlineData("step")]
    [InlineData("x")]
    public void MissingFieldIsNamed(string field)
    {
        new NarrationData([new ScrollWorldMap(0, 0)]).Save(_file);
        MissingField.Check(_file, json => json["steps"]![0], field, () => NarrationData.Load(_file));
    }

    [Fact]
    public void ConversationsCannotChangeTheMap()
    {
        new DialogueData(new() { [1] = new([new EndHighlightCue()], null) }).Save(_file);
        Assert.Throws<InvalidDataException>(() => DialogueData.Load(_file));
    }
}
