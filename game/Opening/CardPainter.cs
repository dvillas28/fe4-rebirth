using Fe4.Core.Data;

namespace Fe4.Game.Opening;

/// <summary>Paints the name of a chapter as the console does: the lines of the letters come from the sides, and the texture is added to them.</summary>
/// <param name="name">Its letters.</param>
/// <param name="x">Where they go in the original's screen.</param>
/// <param name="y">The same.</param>
public sealed class CardPainter(ConsolePicture name, int x, int y, ConsolePicture texture, IReadOnlyList<CardLine> lines)
{
    // In the first frame, the letters have already moved this far.
    private const int AlreadyMoved = 2;

    /// <summary>How far to the right of its place a line is.</summary>
    /// <param name="slide">See <see cref="CardLine"/>.</param>
    /// <param name="tick">Since the card started.</param>
    public static int DistanceOf(int slide, int tick) => Math.Sign(slide) * Math.Max(0, Math.Abs(slide) - AlreadyMoved - tick);

    /// <param name="screen">Where to paint all the lines of the original's screen. What is not a letter is left without color.</param>
    /// <param name="width">How wide it is. The original's screen goes in the middle.</param>
    /// <param name="tick">Since the card started.</param>
    /// <param name="textureTop">How far up the texture has gone.</param>
    /// <param name="shade">How much each channel of the letters loses.</param>
    /// <param name="brightness">Of the screen, up to <see cref="ConsolePicture.Brightest"/>.</param>
    public void Paint(Span<byte> screen, int width, int tick, int textureTop, int shade, int brightness)
    {
        screen.Clear();
        var margin = (width - ScreenData.Width) / 2;
        for (var row = 0; row < name.Height; row++)
        {
            var line = y + row;
            var left = x + DistanceOf(lines[line].Slide, tick);
            for (var column = 0; column < name.Width; column++)
            {
                var letter = name.At(column, row);
                var place = left + column + margin;
                if (letter.IsEmpty || place < 0 || place >= width)
                {
                    continue;
                }

                var more = texture.Around(left + column + lines[line].Wave, line + textureTop);
                var pixel = screen.Slice((line * width + place) * ConsolePicture.Channels, ConsolePicture.Channels);
                for (var channel = 0; channel < letter.Length; channel++)
                {
                    var value = Math.Max(0, letter[channel] - shade) + (more.IsEmpty ? 0 : more[channel]);
                    pixel[channel] = ConsolePicture.Lit(Math.Min(ConsolePicture.Most, value), brightness);
                }

                pixel[^1] = byte.MaxValue;
            }
        }
    }
}
