namespace Fe4.Game.Opening;

/// <summary>Paints the history of Jugdral as the console does: the letters go over the paper, and lose what the clouds have there.</summary>
public sealed class HistoryPainter(ConsolePicture paper, ConsolePicture text, ConsolePicture clouds)
{
    /// <summary>How wide what it paints is.</summary>
    public int Width => paper.Width;

    /// <param name="screen">Where to paint, by lines. It takes as many as fit.</param>
    /// <param name="first">Which line of the original's screen is the first one. Before 0, it is what the original has already hidden.</param>
    /// <param name="top">How far up the paper and the text have gone.</param>
    /// <param name="cloudTop">The same for the clouds.</param>
    /// <param name="brightness">Of the screen, up to <see cref="ConsolePicture.Brightest"/>.</param>
    public void Paint(Span<byte> screen, int first, int top, int cloudTop, int brightness)
    {
        // It goes through every pixel in each frame, so what does not change between them is found before.
        Span<byte> lit = stackalloc byte[ConsolePicture.Most + 1];
        for (var value = 0; value < lit.Length; value++)
        {
            lit[value] = ConsolePicture.Lit(value, brightness);
        }

        var length = Width * ConsolePicture.Channels;
        for (var row = 0; row < screen.Length / length; row++)
        {
            var line = screen.Slice(row * length, length);
            var y = row + first;
            var letters = text.Line(y + top);
            var back = paper.Line(y + top);
            var less = clouds.LineAround(y + cloudTop);
            for (var i = 0; i < length; i += ConsolePicture.Channels)
            {
                var alpha = i + ConsolePicture.Channels - 1;
                var isLetter = alpha < letters.Length && letters[alpha] != 0;
                var isPaper = alpha < back.Length && back[alpha] != 0;
                for (var at = i; at < alpha; at++)
                {
                    line[at] = lit[isLetter ? Math.Max(0, letters[at] - less[at % less.Length]) : isPaper ? back[at] : 0];
                }

                line[alpha] = byte.MaxValue;
            }
        }
    }
}
