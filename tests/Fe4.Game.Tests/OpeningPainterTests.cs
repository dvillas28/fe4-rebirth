using Fe4.Core.Data;
using Fe4.Game.Opening;

namespace Fe4.Game.Tests;

public sealed class OpeningPainterTests
{
    private const int Nothing = -1;

    [Fact]
    public void TheHistoryTakesTheCloudsOnlyFromTheLetters()
    {
        var paper = Picture(2, 10, 11, 12, 13, 14, 15, 16, 17);
        var text = Picture(2, Nothing, Nothing, 20, Nothing, Nothing, 21, Nothing, Nothing);
        var clouds = Picture(2, 1, 2, 30, 4);
        var painter = new HistoryPainter(paper, text, clouds);

        Assert.Equal([10, 11, 0, 13], Painted(first: 0, top: 0, cloudTop: 0));
        Assert.Equal([19, 13, 14, 17], Painted(first: 0, top: 1, cloudTop: 0));
        // The clouds repeat, and are where they are on the screen, whatever part of it is seen.
        Assert.Equal([0, 13, 14, 19], Painted(first: 0, top: 1, cloudTop: 3));
        Assert.Equal([0, 0, 10, 11], Painted(first: -1, top: 0, cloudTop: 0));
        Assert.Equal([16, 17, 0, 0], Painted(first: 1, top: 2, cloudTop: 0));
        // As the console, it rounds down.
        Assert.Equal([5, 5, 0, 6], Painted(first: 0, top: 0, cloudTop: 0, brightness: 8));

        int[] Painted(int first, int top, int cloudTop, int brightness = 15)
        {
            var screen = new byte[4 * ConsolePicture.Channels];
            painter.Paint(screen, first, top, cloudTop, brightness);
            Assert.All(Enumerable.Range(0, 4), pixel => Assert.Equal(255, screen[pixel * 4 + 3]));
            return Levels(screen);
        }
    }

    [Fact]
    public void TheLinesOfTheCardComeFromTheirSidesAndTheTextureStays()
    {
        var name = Picture(2, 10, Nothing, 12, 13, 14, 30);
        var texture = Picture(4, [.. Enumerable.Range(0, 16).Select(i => i % 4)]);
        var lines = Enumerable.Repeat(new CardLine(0, 0), ScreenData.Height).ToArray();
        (lines[5], lines[6], lines[7]) = (new CardLine(1, 0), new CardLine(0, 6), new CardLine(0, -5));
        var painter = new CardPainter(name, x: 8, y: 5, texture, lines);

        // At the start, the lines have already moved by two pixels. The texture is added where the letter is, up to the most.
        Assert.Equal([(8, 5, 11), (12, 6, 12), (13, 6, 14), (5, 7, 15), (6, 7, 31)], Painted(tick: 0, shade: 0));
        Assert.Equal([(8, 5, 11), (11, 6, 15), (12, 6, 13), (6, 7, 16), (7, 7, 31)], Painted(tick: 1, shade: 0));
        Assert.Equal([(8, 5, 11), (8, 6, 12), (9, 6, 14), (8, 7, 14), (9, 7, 31)], Painted(tick: 9, shade: 0));
        // What the letters lose does not take anything from the texture.
        Assert.Equal([(8, 5, 1), (8, 6, 0), (9, 6, 1), (8, 7, 0), (9, 7, 11)], Painted(tick: 9, shade: 20));

        (int X, int Y, int Level)[] Painted(int tick, int shade)
        {
            // Wider than the original's screen, which goes in the middle.
            const int width = ScreenData.Width + 4;
            var screen = new byte[width * ScreenData.Height * ConsolePicture.Channels];
            painter.Paint(screen, width, tick, textureTop: 0, shade, brightness: 15);
            var levels = Levels(screen);
            return [.. from i in Enumerable.Range(0, levels.Length) where screen[i * 4 + 3] != 0 select (i % width - 2, i / width, levels[i])];
        }
    }

    [Fact]
    public void ALineOutsideOfTheScreenIsCut()
    {
        var lines = Enumerable.Repeat(new CardLine(0, 6), ScreenData.Height).ToArray();
        var painter = new CardPainter(Picture(2, 10, 11), x: ScreenData.Width - 5, y: 0, Picture(1, 0), lines);
        var screen = new byte[ScreenData.Width * ScreenData.Height * ConsolePicture.Channels];

        painter.Paint(screen, ScreenData.Width, tick: 0, textureTop: 0, shade: 0, brightness: 15);

        Assert.Equal([ScreenData.Width - 1], Enumerable.Range(0, screen.Length / 4).Where(i => screen[i * 4 + 3] != 0));
    }

    /// <param name="levels">Of the three channels, out of 31, by lines.</param>
    private static ConsolePicture Picture(int width, params int[] levels) => new(
        width,
        [.. levels.SelectMany(level => level == Nothing ? new byte[4] : [ConsolePicture.Lit(level, 15), ConsolePicture.Lit(level, 15), ConsolePicture.Lit(level, 15), 255])]);

    private static int[] Levels(byte[] screen) => [.. screen.Chunk(4).Select(pixel =>
    {
        Assert.True(pixel[0] == pixel[1] && pixel[1] == pixel[2]);
        return pixel[0] >> 3;
    })];
}
