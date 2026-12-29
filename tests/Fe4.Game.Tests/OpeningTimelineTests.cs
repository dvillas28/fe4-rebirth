using Fe4.Core.Data;
using Fe4.Game.Opening;

namespace Fe4.Game.Tests;

public sealed class OpeningTimelineTests
{
    private const int Start = 16;
    private const int Scroll = 2 * (5 + 1);
    private const int Hold = 10;
    private const int Still = 13;

    private static readonly HistoryData History = new(
        new ScreenPicture("paper", [], []), "clouds", new HistoryText("text", [new HistoryLine(0, 0, null, "A")]), null,
        Song: 4, StartTicks: Start, ScrollTicks: 2, ScrollPixels: 5, CloudTicks: 1, HoldTicks: Hold);

    [Fact]
    public void ThePaperWaitsGoesUpStaysAndGetsDark()
    {
        var history = new HistoryTimeline(History);
        for (var tick = 0; tick < Start; tick++)
        {
            Assert.Equal((0, 0, Math.Min(15, tick), false), (history.Top, history.Clouds, history.Brightness, history.CanSkip));
            history.Tick();
        }

        for (var tick = 0; tick < Scroll; tick++)
        {
            Assert.Equal((Math.Min(5, tick / 2), tick, 15), (history.Top, history.Clouds, history.Brightness));
            Assert.True(history.CanSkip && !history.IsAtEnd);
            history.Tick();
        }

        for (var tick = 0; tick < Hold; tick++)
        {
            Assert.Equal((5, Scroll, 15), (history.Top, history.Clouds, history.Brightness));
            Assert.True(history.CanSkip && history.IsAtEnd);
            history.Tick();
        }

        CheckThatItLeaves(history, top: 5, clouds: Scroll);
    }

    [Theory]
    [InlineData(Start, 0)]
    [InlineData(Start + 5, 5)]
    [InlineData(Start + Scroll + 3, Scroll)]
    public void SkippingLeavesFromWhereThePaperIs(int ticks, int clouds)
    {
        var history = new HistoryTimeline(History);
        Assert.False(history.Skip());
        for (var tick = 0; tick < ticks; tick++)
        {
            history.Tick();
        }

        Assert.True(history.Skip());
        Assert.False(history.Skip());
        CheckThatItLeaves(history, Math.Min(5, clouds / 2), clouds);
    }

    [Fact]
    public void TheCardAppearsStaysAndGoesAway()
    {
        var card = new CardData(
            "texture", TextureTicks: 2, new TitleColor(1, 0, 0), [], new CardFade([0, 7, 15], [31, 20, 9]), new CardFade([14, 3], [4, 30]), []);
        var timeline = new CardTimeline(card, new ChapterCard(0, null, HoldTicks: 2, new TitlePart("name", 0, 0), null));
        foreach (var expected in new[] { (0, 31, 0), (7, 20, 0), (15, 9, 1), (15, 0, 1), (15, 0, 2), (14, 4, 2), (3, 30, 3) })
        {
            Assert.Equal(expected, (timeline.Brightness, timeline.Shade, timeline.TextureTop));
            Assert.False(timeline.IsOver);
            timeline.Tick();
        }

        Assert.Equal((true, 0), (timeline.IsOver, timeline.Brightness));
    }

    [Theory]
    [InlineData(0, 0, 31)]
    [InlineData(1, 7, 20)]
    [InlineData(3, 15, 0)]
    [InlineData(6, 3, 30)]
    public void ASkippedCardGetsDarkFromHowItIs(int ticks, int brightness, int shade)
    {
        var card = new CardData(
            "texture", TextureTicks: 1, new TitleColor(1, 0, 0), [], new CardFade([0, 7, 15], [31, 20, 9]), new CardFade([14, 3], [4, 30]), []);
        var timeline = new CardTimeline(card, new ChapterCard(0, null, HoldTicks: 2, new TitlePart("name", 0, 0), null));
        for (var tick = 0; tick < ticks; tick++)
        {
            timeline.Tick();
        }

        Assert.True(timeline.CanSkip);
        timeline.Skip();
        for (var left = brightness; left > 0; left--)
        {
            Assert.Equal((left, shade, false, false), (timeline.Brightness, timeline.Shade, timeline.IsOver, timeline.CanSkip));
            timeline.Tick();
            // Once is enough.
            timeline.Skip();
        }

        Assert.Equal((0, true), (timeline.Brightness, timeline.IsOver));
    }

    private static void CheckThatItLeaves(HistoryTimeline history, int top, int clouds)
    {
        for (var tick = 0; tick < Still + 15; tick++)
        {
            Assert.False(history.IsOver || history.CanSkip);
            // As it gets dark, the clouds are at their beginning again.
            Assert.Equal(
                (top, tick < Still ? clouds : 0, tick < Still ? 15 : 14 - (tick - Still)), (history.Top, history.Clouds, history.Brightness));
            history.Tick();
        }

        Assert.Equal((true, 0), (history.IsOver, history.Brightness));
    }
}
