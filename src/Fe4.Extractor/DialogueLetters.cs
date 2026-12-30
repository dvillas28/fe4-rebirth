namespace Fe4.Extractor;

/// <summary>Draws with the letters of the dialogues, as the original does. The English ROM has its own ones in the same place.</summary>
/// <remarks>Each letter has its own width, and some lose one pixel depending on the one that follows.</remarks>
public sealed class DialogueLetters(Rom rom)
{
    public const int Height = 16;

    private const int Font = 0x928000;
    private const int FontBank = 0x10000;
    private const int LettersPerBank = 512;
    private const int LettersPerRow = 8;
    private const int TilesPerRow = LettersPerRow * 2;
    private const int BytesPerTile = 16;
    private const int Tile = TileGraphics.Size;
    private const int LettersPerPage = 0xF0;
    private const int FirstLetter = 0x10;
    private const int FirstPage = 9;
    private const int LastPage = 14;
    private const int EndOfText = 1;
    private const int NewLine = 2;
    private const int MostLetters = 64;

    private const int Widths = 0x919971;
    // Those of the first page: the letters that always bring the previous one closer, and for the others, the list of those that they do.
    private const int BringsCloser = 0x919E71;
    private const int CloserLists = 0x91A1A5;
    private const int EndOfList = 0x0200;
    private const int LongestList = 0x400;

    /// <summary>Draws a line of Japanese text.</summary>
    /// <returns>The color numbers, from 0 to 3, row by row.</returns>
    public byte[,] Draw(int address)
    {
        var letters = new List<(int X, int Index)>();
        var (page, x, right) = (0, 0, 0);
        for (var place = address; rom.Byte(place) != EndOfText; place++)
        {
            var code = rom.Byte(place);
            if (code is >= FirstPage and <= LastPage)
            {
                page = code - FirstPage;
                continue;
            }

            // The original leaves one at the end of a line, where it does nothing.
            if (code == NewLine && rom.Byte(place + 1) == EndOfText)
            {
                continue;
            }

            if (code < FirstLetter || letters.Count == MostLetters)
            {
                throw new RomException($"The line of text at ${address:X6} has the unknown control ${code:X2}, or does not end.");
            }

            var index = page * LettersPerPage + code - FirstLetter;
            letters.Add((x, index));
            right = x + Height;
            x += rom.Byte(Widths + index) - (page == 0 && IsCloser(code, place + 1) ? 1 : 0);
        }

        var line = new byte[Height, right];
        foreach (var (left, index) in letters)
        {
            Draw(line, left, index);
        }

        return line;
    }

    /// <summary>Draws a single letter, and says how far the next one goes from it.</summary>
    /// <param name="page">Of the font, from 0.</param>
    /// <param name="code">What stands for it in the texts.</param>
    public (byte[,] Letter, int Width) DrawLetter(int page, int code)
    {
        var index = page * LettersPerPage + code - FirstLetter;
        var letter = new byte[Height, Height];
        Draw(letter, 0, index);
        return (letter, rom.Byte(Widths + index));
    }

    /// <summary>Whether a letter of the first page loses a pixel before another one, which the font of the other pages never does.</summary>
    public bool IsCloserTo(int letter, int next)
    {
        if (rom.Byte(BringsCloser + next - FirstLetter) != 0)
        {
            return true;
        }

        // Each list goes on until the end of the last one, as the original reads it.
        var list = CloserLists & 0xFF0000 | rom.Word(CloserLists + (next - FirstLetter) * 2);
        for (var place = list; rom.Word(place) != EndOfList; place++)
        {
            if (rom.Byte(place) == letter)
            {
                return true;
            }

            if (place - list == LongestList)
            {
                throw new RomException($"The list of letters at ${list:X6} does not end.");
            }
        }

        return false;
    }

    private void Draw(byte[,] line, int left, int index)
    {
        var (bank, letter) = Math.DivRem(index, LettersPerBank);
        var first = letter / LettersPerRow * TilesPerRow * 2 + letter % LettersPerRow * 2;
        for (var i = 0; i < Height * Height; i++)
        {
            var (y, x) = Math.DivRem(i, Height);
            var tile = Font + bank * FontBank + (first + y / Tile * TilesPerRow + x / Tile) * BytesPerTile;
            var row = rom.Word(tile + y % Tile * 2);
            var bit = Tile - 1 - x % Tile;
            // Letters that touch are mixed.
            line[y, left + x] |= (byte)(row >> bit & 1 | (row >> bit + 8 & 1) << 1);
        }
    }

    /// <summary>Whether a letter of the first page loses a pixel because of what comes next.</summary>
    private bool IsCloser(int letter, int next)
    {
        // It looks past the change to the first page, and not past the others.
        var code = rom.Byte(next) == FirstPage ? rom.Byte(next + 1) : rom.Byte(next);
        return code >= FirstLetter && IsCloserTo(letter, code);
    }
}
