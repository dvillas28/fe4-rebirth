using Fe4.Core.Data;

namespace Fe4.Game.Opening;

/// <summary>Puts together the lines of a narration with the letters of the original, as it does.</summary>
public sealed class NarrationLetters
{
    /// <summary>How long the lines that it draws are, in pixels. None is longer.</summary>
    public const int LineWidth = ScreenData.Width;

    // Each letter is drawn with numbers from 1 to 3, and those of two letters that touch are mixed by their bits.
    private readonly Dictionary<char, (byte[] Numbers, int Width)> _letters;
    private readonly HashSet<string> _closer;
    private readonly byte[][] _colors;

    /// <summary>Throws an <see cref="InvalidDataException"/> if the picture is not that of the letters.</summary>
    /// <param name="colors">Those of the picture.</param>
    public NarrationLetters(LetterSheet sheet, ConsolePicture picture, WindowText colors)
    {
        _colors = [[], ColorOf(colors.Soft), ColorOf(colors.Stroke), ColorOf(colors.Outline)];
        if (picture.Width != sheet.Letters.Length * LetterSheet.Size || picture.Height != LetterSheet.Size)
        {
            throw new InvalidDataException($"The picture {sheet.Picture} does not have its {sheet.Letters.Length} letters. Run the extractor again, as the README says.");
        }

        _closer = [.. sheet.Closer];
        _letters = [];
        for (var i = 0; i < sheet.Letters.Length; i++)
        {
            var numbers = new byte[LetterSheet.Size * LetterSheet.Size];
            for (var at = 0; at < numbers.Length; at++)
            {
                numbers[at] = NumberOf(picture.At(i * LetterSheet.Size + at % LetterSheet.Size, at / LetterSheet.Size), sheet.Picture);
            }

            _letters.Add(sheet.Letters[i], (numbers, sheet.Widths[i]));
        }

        static byte[] ColorOf(string color) => [.. Convert.FromHexString(color[1..]).Select(value => (byte)(value >> 3))];
    }

    /// <summary>The first letter of a text that has no picture, or null if they all have one.</summary>
    public char? MissingIn(string text) => text.Where(letter => !_letters.ContainsKey(letter)).Select(letter => (char?)letter).FirstOrDefault();

    /// <summary>The color of a number of <see cref="Draw"/>, or nothing for 0.</summary>
    public ReadOnlySpan<byte> ColorOf(byte number) => _colors[number];

    /// <param name="text">See <see cref="NarrationText.Lines"/>.</param>
    /// <param name="line">Where to draw it: <see cref="LineWidth"/> pixels in each row, as numbers.</param>
    public void Draw(string text, Span<byte> line)
    {
        line.Clear();
        var x = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] is NarrationText.OnePixel or NarrationText.FourPixels)
            {
                x += text[i] == NarrationText.OnePixel ? 1 : 4;
                continue;
            }

            var (numbers, width) = _letters[text[i]];
            for (var at = 0; at < numbers.Length; at++)
            {
                var place = x + at % LetterSheet.Size;
                if (place < LineWidth)
                {
                    line[at / LetterSheet.Size * LineWidth + place] |= numbers[at];
                }
            }

            x += width - (i + 1 < text.Length && _closer.Contains(text.Substring(i, 2)) ? 1 : 0);
        }
    }

    private byte NumberOf(ReadOnlySpan<byte> pixel, string picture)
    {
        for (byte number = 0; number < _colors.Length; number++)
        {
            if (pixel.SequenceEqual(_colors[number]))
            {
                return number;
            }
        }

        throw new InvalidDataException($"The letters of {picture} have an unknown color. Run the extractor again, as the README says.");
    }
}
