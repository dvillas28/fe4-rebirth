using Fe4.Core.Data;
using Fe4.Game.Opening;
using static Fe4.Game.Tests.NarrationExample;

namespace Fe4.Game.Tests;

public sealed class NarrationPainterTests
{
    // Wider than the original's screen, which goes in the middle.
    private const int Side = 20;
    private const int Width = ScreenData.Width + 2 * Side;

    private static readonly (int, int, int)? Nothing = null;

    private readonly byte[] _screen = new byte[Width * ScreenData.Height * ConsolePicture.Channels];

    [Fact]
    public void WhatLightsUpIsTakenFromTheMapAndTheLinesGoOverIt()
    {
        var narration = Bright(new HighlightRegion(MapRegion.Verdane), new Pause(20), new WaitForScene(), new FadeOutWorldMap());
        Run(narration, 10);
        Paint(narration);

        // The map is (30, 28, 26), its lines take (9, 5, 1) in one of each four columns, and the region, 3 of the red of its half.
        Assert.Equal((21, 23, 25), At(0, 80));
        Assert.Equal((27, 28, 26), At(1, 80));
        Assert.Equal((27, 28, 26), At(127, 80));
        Assert.Equal((30, 28, 26), At(129, 80));
        // It goes on at both sides, but what lights up does not.
        Assert.Equal((21, 23, 25), At(-20, 80));
        Assert.Equal((30, 28, 26), At(-19, 80));
        Assert.Equal((30, 28, 26), At(275, 80));
    }

    [Fact]
    public void ItIsBlackAroundTheMapAndDarkAtItsEdges()
    {
        var narration = Bright(new Pause(20), new WaitForScene(), new FadeOutWorldMap());
        Paint(narration);

        Assert.Equal([0, 0, 30 * 2 / 15, 30 * 8 / 15, 30], Enumerable.Range(0, 5).Select(y => At(-19, y).Red));
        Assert.Equal([30, 30 * 6 / 15, 30 * 4 / 15, 0], Enumerable.Range(165, 4).Select(y => At(-19, y).Red));
        // The first lines of the box are black, and it is not seen beyond it.
        Assert.Equal([(0, 0, 0), (0, 0, 0), (4, 4, 4)], Enumerable.Range(168, 3).Select(y => At(8, y)));
        Assert.Equal((0, 0, 0), At(7, 180));
        Assert.All(Enumerable.Range(0, _screen.Length / 4), i => Assert.Equal(255, _screen[i * 4 + 3]));
    }

    [Fact]
    public void BeyondTheMapThereIsPlainPaperWithItsLines()
    {
        // The map has something else at both ends, but for its corner.
        var map = Picture(512, 256, (x, y) => y > 0 && x is < 8 or >= 504 ? (12, 13, 14) : (30, 28, 26));
        var narration = Bright(new PlaceCamera(0, 0), new Pause(20), new WaitForScene(), new FadeOutWorldMap());
        Run(narration, 5);
        Paint(narration, map);

        Assert.Equal([(21, 23, 25), (30, 28, 26), (30, 28, 26), (30, 28, 26), (3, 8, 13), (12, 13, 14)], Enumerable.Range(-4, 6).Select(x => At(x, 80)));

        narration.Map.Place(512 - ScreenData.Width, 0);
        Paint(narration, map);
        Assert.Equal([(12, 13, 14), (21, 23, 25), (30, 28, 26)], Enumerable.Range(255, 3).Select(x => At(x, 80)));
    }

    [Fact]
    public void TheFirstPiecesGoInFrontAndTheLastPortrait()
    {
        var narration = Bright(
            Say(new LoadMapPortrait(0, 5), new LoadMapPortrait(1, 6), new ShowMarker(60, 60, 0, 1), new FadeInMapPortrait(1, 61, 100), new FadeInMapPortrait(0, 60, 100)),
            new Pause(80), new WaitForScene(), new FadeOutWorldMap());
        Run(narration, 60);
        Paint(narration);

        // The one that shines has a square for each color, and the step under it is seen where it ends.
        Assert.Contains(At(61, 61), new[] { (11, 11, 11), (12, 12, 12) });
        Assert.Equal((4, 4, 4), At(65, 61));
        // The other step is turned: its last pixel is the first one.
        Assert.Equal((4, 4, 4), At(64, 63));
        Assert.Equal((5, 5, 5), At(60, 100));
        Assert.Equal((6, 6, 6), At(61, 100));
    }

    [Fact]
    public void APortraitComesFromWhite()
    {
        var narration = Bright(Say(new LoadMapPortrait(0, 5), new FadeInMapPortrait(0, 60, 100)), new Pause(80), new WaitForScene(), new FadeOutWorldMap());
        while (!narration.Map.Portraits.Any())
        {
            narration.Tick();
        }

        Paint(narration);
        Assert.Equal((20, 20, 20), At(60, 100));
    }

    [Fact]
    public void TheLettersAreMixedAndGoUpBehindTheEdge()
    {
        var narration = Bright(Say(new DialogueText("ab"), Wait, Scroll, new DialogueText("b"), Wait), new WaitForScene(), new FadeOutWorldMap());
        while (!narration.IsWaiting)
        {
            narration.Tick();
        }

        Paint(narration);
        // Each letter has a column of its color, soft and stroke, and another one of the first where the second begins, with one pixel less.
        Assert.Equal(((7, 7, 7), (0, 0, 1), (4, 4, 4)), (At(16, 180), At(18, 180), At(19, 180)));
        Assert.NotEqual((4, 4, 4), At(226, 196));

        narration.Accept();
        Run(narration, 7);
        Paint(narration);
        Assert.Equal((4, 4, 4), At(226, 196));
        Assert.True(narration.Text!.Scrolled > 0);
        Assert.Equal((4, 4, 4), At(16, 175));
        Assert.Equal((7, 7, 7), At(16, 176));
        Assert.Equal((4, 4, 4), At(16, 191));
    }

    [Fact]
    public void AMapWithoutPaperInItsCornerIsAnError()
    {
        var narration = Bright(new Pause(20), new WaitForScene(), new FadeOutWorldMap());

        Assert.Throws<InvalidDataException>(() => Paint(narration, Picture(512, 256, (x, y) => (x, y) == (0, 0) ? Nothing : (30, 28, 26))));
    }

    [Fact]
    public void ALetterWithoutAPictureIsFound()
    {
        var letters = Letters();

        Assert.Null(letters.MissingIn("abba"));
        Assert.Equal('c', letters.MissingIn("abcd"));
        Assert.Throws<InvalidDataException>(() => new NarrationLetters(new LetterSheet("letters", "abc", [1, 1, 1], []), Picture(32, 16, (_, _) => Nothing), Data.Box.Text));
        Assert.Throws<InvalidDataException>(() => new NarrationLetters(new LetterSheet("letters", "a", [1], []), Picture(16, 16, (_, _) => (1, 2, 3)), Data.Box.Text));
    }

    private void Paint(NarrationTimeline narration, ConsolePicture? map = null)
    {
        var others = new Dictionary<string, ConsolePicture>
        {
            ["lines"] = Picture(4, 1, (x, _) => x == 0 ? (9, 5, 1) : Nothing),
            ["region"] = Picture(256, 168, (x, _) => x < 128 ? (3, 0, 0) : Nothing),
            ["shadow"] = Picture(4, 4, (_, _) => (10, 0, 31)),
            // Two squares.
            ["shiny"] = Picture(8, 4, (x, _) => x < 4 ? (11, 11, 11) : (12, 12, 12)),
            ["step"] = Picture(4, 4, (x, y) => y == 0 ? (x + 1, x + 1, x + 1) : Nothing),
            ["box"] = Picture(240, 48, (_, _) => (4, 4, 4)),
            ["bright"] = Picture(1, 1, (_, _) => (8, 8, 8)),
            ["dark"] = Picture(1, 1, (_, _) => (9, 9, 9)),
        };
        var portraits = new[] { 5, 6 }.ToDictionary(id => id, id => Picture(80, 1, (x, _) => x < 48 ? (id, id, id) : (31, 31, 31)));
        new NarrationPainter(Data, new NarrationPictures(map ?? Picture(512, 256, (_, _) => (30, 28, 26)), others, portraits, Letters())).Paint(_screen, Width, narration);
    }

    // A column of soft pixels and one of stroke, three pixels away from it, and for the other letter, one of stroke in its first pixel.
    private static NarrationLetters Letters() => new(
        new LetterSheet("letters", "ab", [3, 2], ["ab"]),
        Picture(32, 16, (x, _) => x switch { 0 => (7, 7, 7), 2 => (7, 7, 7), 16 => (29, 31, 31), _ => Nothing }),
        Data.Box.Text);

    private static NarrationTimeline Bright(params EventStep[] steps)
    {
        var narration = Timeline([new FadeInWorldMap(), new Pause(130), new WaitForScene(), .. steps]);
        Run(narration, 131);
        return narration;
    }

    private static void Run(NarrationTimeline narration, int ticks)
    {
        for (var i = 0; i < ticks; i++)
        {
            narration.Tick();
        }
    }

    private (int Red, int Green, int Blue) At(int x, int y)
    {
        var pixel = _screen.AsSpan((y * Width + x + Side) * 4, 4);
        return (pixel[0] >> 3, pixel[1] >> 3, pixel[2] >> 3);
    }

    private static ConsolePicture Picture(int width, int height, Func<int, int, (int, int, int)?> color) => new(
        width,
        [.. from y in Enumerable.Range(0, height)
            from x in Enumerable.Range(0, width)
            from value in color(x, y) is (var red, var green, var blue) ? new[] { red << 3, green << 3, blue << 3, 255 } : [0, 0, 0, 0]
            select (byte)value]);
}
