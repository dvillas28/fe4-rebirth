using Fe4.Core.Data;
using Fe4.Game.Opening;
using Fe4.Game.Play;
using static Fe4.Game.Tests.NarrationExample;

namespace Fe4.Game.Tests;

/// <summary>The times are those of the original, measured with tools/mesen/capture_world_map.lua.</summary>
public sealed class NarrationTextTests
{
    private readonly List<DialogueCue> _onMap = [];

    [Fact]
    public void ItStartsAfterAMomentAndLettersComeOneByOne()
    {
        var text = Open(new DialogueText("a b"), Wait);

        Assert.Equal([4, 7, 10], Ticks(text, 12, () => text.IsLetterHeard));
        Assert.False(text.IsWaiting);
        text.Tick();
        Assert.True(text.IsWaiting);
        Assert.Equal(["a b", ""], text.Lines);
    }

    [Fact]
    public void AFreeLineTakesAsLongAsGoingUp()
    {
        var text = Open(new DialogueText("a"), NewLine, new DialogueText("b"), NewLine, new DialogueText("c"), Wait);

        // Three for the letter and eight for the line.
        Assert.Equal([4, 15], Ticks(text, 17, () => text.IsLetterHeard));
        AssertShows(text, ["a", "b"], 0);
        Run(text, 1);
        AssertShows(text, ["a", "b"], 2);
        Run(text, 7);
        AssertShows(text, ["b", ""], 0);
        Run(text, 1);
        Assert.Equal(["b", "c"], text.Lines);
    }

    [Fact]
    public void AfterAButtonAllOfItGoesUp()
    {
        var text = Open(new DialogueText("a"), Wait, Scroll, new DialogueText("b"), Wait);
        Run(text, 8);
        Assert.True(text.IsWaiting);
        Run(text, 100);
        Assert.True(text.IsWaiting);

        text.Accept();

        Assert.Equal([29], Ticks(text, 31, () => text.IsLetterHeard));
        AssertShows(text, ["b", ""], 0);
    }

    [Fact]
    public void WhatItAsksOfTheMapDoesNotTakeTime()
    {
        var text = Open(new DialogueText("a"), new HideMarker(3), new HighlightCue(MapRegion.Verdane), new DialogueText("b"), Wait);

        Run(text, 7);
        Assert.Empty(_onMap);
        Run(text, 1);
        Assert.Equal([new HideMarker(3), new HighlightCue(MapRegion.Verdane)], _onMap);
        Assert.Equal("ab", text.Lines[0]);
    }

    [Fact]
    public void PausesLastWhatTheySay()
    {
        var text = Open(new DialogueText("a"), new DialoguePause(10), new DialogueText("b"));

        Assert.Equal([4, 17], Ticks(text, 19, () => text.IsLetterHeard));
        Assert.False(text.IsOver);
        Run(text, 1);
        Assert.True(text.IsOver);
    }

    [Fact]
    public void AGapTakesAsLongAsALetter()
    {
        var text = Open(new DialogueText("a"), new DialogueCommand(DialogueAction.SpaceOnePixel), new DialogueText("b"), Wait);

        Assert.Equal([4, 7, 10], Ticks(text, 12, () => text.IsLetterHeard));
        Assert.Equal("a\u200Ab", text.Lines[0]);
        Assert.Equal("ab", LetterGaps.Without(text.Lines[0]));
    }

    [Fact]
    public void ThePlayerCanSeeAtOnceWhatComesBeforeTheNextWait()
    {
        var text = Open(new DialogueText("abc"), NewLine, new HideMarker(1), new DialogueText("d"), Wait, Scroll, new DialogueText("f"), Wait);
        Run(text, 5);

        text.Accept();
        Assert.True(text.IsWaiting);
        AssertShows(text, ["abc", "d"], 0);
        Assert.Equal([new HideMarker(1)], _onMap);
        // Nobody hears it.
        text.Tick();
        Assert.False(text.IsLetterHeard);

        // The same in the middle of what goes up.
        text.Accept();
        Run(text, 10);
        Assert.NotEqual(0, text.Scrolled);
        text.Accept();
        Assert.True(text.IsWaiting);
        AssertShows(text, ["f", ""], 0);

        text.Accept();
        text.Accept();
        Assert.True(text.IsOver);
    }

    [Fact]
    public void WhatHasJustBeenShownDoesNotGoAwayBeforeItsTime()
    {
        DialogueCue[] cues = [new DialogueText("abc"), NewLine, new DialogueText("def"), NewLine, new DialogueText("ghi"), NewLine, new DialogueText("j"), Wait];
        var (slow, text) = (Open(cues), Open(cues));
        Run(slow, 5);
        Run(text, 5);

        text.Accept();
        Assert.False(text.IsWaiting);
        AssertShows(text, ["abc", "def"], 0);

        // The rest comes as if nothing had been pressed.
        while (slow.Scrolled == 0)
        {
            AssertShows(text, ["abc", "def"], 0);
            slow.Tick();
            text.Tick();
        }

        while (!slow.IsWaiting)
        {
            AssertShows(text, [.. slow.Lines], slow.Scrolled);
            slow.Tick();
            text.Tick();
        }

        Assert.True(text.IsWaiting);
    }

    [Fact]
    public void AskingAgainShowsTheRestOfWhatDidNotFit()
    {
        var text = Open(new DialogueText("abc"), NewLine, new DialogueText("def"), NewLine, new DialogueText("ghi"), NewLine, new DialogueText("j"), Wait);
        Run(text, 5);

        text.Accept();
        text.Accept();
        Assert.True(text.IsWaiting);
        AssertShows(text, ["ghi", "j"], 0);
    }

    [Fact]
    public void WhatWasAlreadyReadCanGoAwayAtOnce()
    {
        var text = Open(new DialogueText("a"), NewLine, new DialogueText("bcd"), NewLine, new DialogueText("e"), Wait);
        Run(text, 17);
        Assert.Equal(["a", "b"], text.Lines);

        text.Accept();
        Assert.True(text.IsWaiting);
        AssertShows(text, ["bcd", "e"], 0);
    }

    [Fact]
    public void WhatIsNotOfANarrationIsAnError() =>
        Assert.Throws<NotSupportedException>(() => Run(Open(new DialogueCommand(DialogueAction.OpenBox)), 5));

    private NarrationText Open(params DialogueCue[] cues) => new(cues, ticksPerLetter: 3, _onMap.Add);

    private static void AssertShows(NarrationText text, string[] lines, int scrolled)
    {
        Assert.Equal(lines, text.Lines);
        Assert.Equal(scrolled, text.Scrolled);
    }

    private static void Run(NarrationText text, int ticks)
    {
        for (var i = 0; i < ticks; i++)
        {
            text.Tick();
        }
    }

    /// <summary>In which frames, from 0, something happens.</summary>
    private static int[] Ticks(NarrationText text, int ticks, Func<bool> happens) => [.. Enumerable.Range(0, ticks + 1).Where(_ =>
    {
        text.Tick();
        return happens();
    })];
}
