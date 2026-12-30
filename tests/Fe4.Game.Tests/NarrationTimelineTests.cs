using Fe4.Core.Data;
using Fe4.Game.Opening;
using static Fe4.Game.Tests.NarrationExample;

namespace Fe4.Game.Tests;

/// <summary>The times are those of the original, measured with tools/mesen/capture_world_map.lua.</summary>
public sealed class NarrationTimelineTests
{
    [Fact]
    public void TheMapAppearsWhileTheTextStarts()
    {
        var narration = Timeline(new PlayMusic(94), new PlaceCamera(2, 3), new FadeInWorldMap(), new Pause(50), new WaitForScene(), Say(new DialogueText("a"), Wait), new WaitForScene(), new FadeOutWorldMap());
        Assert.Equal((94, 0), (narration.Song, narration.Brightness));

        Run(narration, 8);
        Assert.Equal((1, (32, 48)), (narration.Brightness, narration.Map.Camera));
        Run(narration, 42);
        Assert.Null(narration.Text);
        Run(narration, 1);
        Assert.NotNull(narration.Text);
        Run(narration, 100);
        Assert.Equal((15, true), (narration.Brightness, narration.IsWaiting));
    }

    [Fact]
    public void TheNextTextWaitsForTheMap()
    {
        var narration = Timeline(
            new PlaceCamera(0, 0), new ScrollWorldMap(20, 10), new WaitForScene(), Say(new DialogueText("a")), new WaitForScene(), new ClearNarration(), new WaitForScene(),
            new ScrollWorldMap(0, 10), new FadeOutWorldMap());

        // One of them is the stop after the first step.
        Assert.Equal(23, TicksUntil(narration, () => narration.Text is not null));
        // Five for it to start, and three for the letter. The next two steps come one by one.
        Assert.Equal(8, TicksUntil(narration, () => narration.Text!.IsOver));
        Assert.Equal(1, TicksUntil(narration, () => narration.Text is null));
        Assert.Equal((20, 10), narration.Map.Camera);
        Run(narration, 1);
        Assert.Equal((19, 10), narration.Map.Camera);
    }

    [Fact]
    public void TheTextIsClearedWithWhatIsLit()
    {
        var narration = Timeline(
            new HighlightRegion(MapRegion.Verdane), Say(new DialogueText("a"), Wait), new WaitForScene(), new ClearNarration(), new WaitForScene(), new Pause(5), new WaitForScene(), new FadeOutWorldMap());
        TicksUntil(narration, () => narration.IsWaiting);
        Assert.Equal(MapRegion.Verdane, narration.Map.Region);

        narration.Accept();
        TicksUntil(narration, () => narration.Text is null);

        Assert.Null(narration.Map.Region);
    }

    [Fact]
    public void ItKnowsWhatEachLineGetsToSay()
    {
        var narration = Timeline(
            Say(new DialogueText("a"), Wait, new DialoguePause(3), new DialogueText("b"), NewLine, new DialogueText("c"), Scroll, new DialogueText("d")), new WaitForScene(),
            Say(new DialogueText("e"), new DialogueCommand(DialogueAction.Clear)), new WaitForScene(), new FadeOutWorldMap());

        Assert.Equal(["ab", "c", "d", "e"], narration.Lines.Where(line => line.Length > 0));
    }

    [Fact]
    public void AtTheEndItGoesDarkWithItsMusic()
    {
        var narration = Bright(new PlaySound(0xE1), new FadeOutWorldMap());
        Assert.True(narration.CanSkip);

        narration.Tick();

        Assert.True(narration is { HasFadedMusic: true, CanSkip: false, IsOver: false, Brightness: 15 });
        Assert.Equal([15, 14, 14, 13, 13, 12], Enumerable.Range(0, 6).Select(_ =>
        {
            narration.Tick();
            Assert.False(narration.HasFadedMusic);
            return narration.Brightness;
        }));
        Assert.Equal(24, TicksUntil(narration, () => narration.IsOver));
        Assert.Equal(0, narration.Brightness);
    }

    [Fact]
    public void SkippingItGoesDarkFromWhereItIsAndStopsTheText()
    {
        var narration = Timeline(new FadeInWorldMap(), Say(new DialogueText("abcdefghijkl"), Wait), new WaitForScene(), new PlaySound(0xE1), new FadeOutWorldMap());
        Run(narration, 16);
        var said = narration.Text!.Lines[0];
        Assert.Equal((2, true), (narration.Brightness, narration.CanSkip));

        narration.Skip();
        Assert.False(narration.CanSkip);
        // Nothing goes on, and a second time does not start again.
        narration.Accept();
        narration.Tick();
        narration.Skip();

        Assert.Equal(3, TicksUntil(narration, () => narration.IsOver));
        Assert.Equal((said, false, false), (narration.Text.Lines[0], narration.HasFadedMusic, narration.IsWaiting));
    }

    [Fact]
    public void TheArrowIsSeenOnlyWhileItWaits()
    {
        var narration = Timeline(new FadeInWorldMap(), Say(new DialogueText("a"), Wait, new DialogueText("b"), Wait), new WaitForScene(), new FadeOutWorldMap());
        TicksUntil(narration, () => narration.IsWaiting);

        Assert.Equal([.. Enumerable.Repeat(true, 12), .. Enumerable.Repeat(false, 20)], Enumerable.Range(0, 32).Select(_ =>
        {
            do
            {
                narration.Tick();
            }
            while (narration.Ticks < 64);

            return narration.IsArrowDark;
        }));
        narration.Skip();
        Assert.False(narration.IsWaiting);
    }

    [Fact]
    public void WithoutATranslationTheTextStaysInJapanese()
    {
        var narration = new NarrationData(
            [new Narrate(new Conversation([new DialogueText("朝")], [new DialogueText("Morning")])), new Narrate(new Conversation([new DialogueText("夜")], null)), new FadeOutWorldMap()]);

        Assert.Equal(["Morning", "夜"], Said(isEnglish: true));
        Assert.Equal(["朝", "夜"], Said(isEnglish: false));

        string[] Said(bool isEnglish) => [.. new NarrationTimeline(narration, Data, isEnglish).Cues.OfType<DialogueText>().Select(text => text.Text)];
    }

    public static TheoryData<string, EventStep[]> Unknown => new()
    {
        { "going dark", [new ClearNarration()] },
        { "sound", [new PlaySound(0x6A), new FadeOutWorldMap()] },
        { "changes its song", [new PlayMusic(1), new PlayMusic(2), new FadeOutWorldMap()] },
        { "late", [new Pause(1), new PlayMusic(1), new FadeOutWorldMap()] },
        { "region", [new HighlightRegion(MapRegion.Aed), new FadeOutWorldMap()] },
        { "region", [Say(new HighlightCue(MapRegion.Aed)), new FadeOutWorldMap()] },
        { "marker", [Say(new ShowMarker(0, 0, 0, 30)), new FadeOutWorldMap()] },
        { "portrait", [Say(new LoadMapPortrait(0, 1), new FadeInMapPortrait(1, 0, 0)), new FadeOutWorldMap()] },
    };

    [Theory]
    [MemberData(nameof(Unknown))]
    public void WhatItCannotShowIsKnownFromTheStart(string problem, EventStep[] steps) =>
        Assert.Contains(problem, Assert.Throws<InvalidDataException>(() => Timeline(steps)).Message);

    /// <summary>One that is already whole when those steps come.</summary>
    private static NarrationTimeline Bright(params EventStep[] steps)
    {
        var narration = Timeline([new FadeInWorldMap(), new Pause(130), new WaitForScene(), .. steps]);
        Run(narration, 130);
        Assert.Equal(15, narration.Brightness);
        return narration;
    }

    private static void Run(NarrationTimeline narration, int ticks)
    {
        for (var i = 0; i < ticks; i++)
        {
            narration.Tick();
        }
    }

    private static int TicksUntil(NarrationTimeline narration, Func<bool> happens)
    {
        var start = narration.Ticks;
        while (!happens())
        {
            Assert.True(narration.Ticks < start + 500);
            narration.Tick();
        }

        return narration.Ticks - start;
    }
}
