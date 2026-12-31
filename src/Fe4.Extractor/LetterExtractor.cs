using Fe4.Core.Data;

namespace Fe4.Extractor;

/// <param name="Pictures">By the name of their file, without the extension.</param>
public sealed record ExtractedLetters(LetterData Data, IReadOnlyDictionary<string, Image> Pictures)
{
    public void Save(string folder)
    {
        Data.Save(folder);
        foreach (var (name, image) in Pictures)
        {
            PngWriter.Write(image, LetterData.PictureFile(folder, name));
        }
    }
}

/// <summary>Reads the letters of the original and how far each one goes from the next.</summary>
/// <remarks>
/// The Japanese ROM has two fonts: that of the dialogues, and a smaller one for the menus, with few kanji. The first one has almost
/// everything that the second has, and the rest is taken from it. The English ROM has a single one, with which it also made the
/// pictures of its menus.
/// </remarks>
public sealed class LetterExtractor(Rom japanese, Rom? english = null)
{
    // Where the original moves a letter closer to the one before. Project Naga takes it out.
    private const int MoveCloser = 0x918686;

    private const int MenuFont = 0x80C5C3; // The address of the packed one.
    private const int MenuFontSize = 0x1800;
    private const int BytesPerTile = 16;
    private const int TileNumber = 0x3FF;

    // The signs of the font of the menus that the other one lacks. Its letters stand two pixels lower.
    private const string MenuSigns = "％＋／－";
    private const int MenuDrop = 2;

    // Where the menus find the two tiles of a letter: a list for each first byte of its Shift-JIS code, in groups of eight.
    private const int MenuLetters = 0x879471;
    private const int FirstLead = 0x81;
    private const int FirstTrail = 0x40;
    private const int GroupSize = 8;
    private const int BytesPerPlace = 2;

    private static readonly byte[] MovesCloser = [0x20, 0xBA, 0x86];
    private static readonly byte[] DoesNothing = [0xEA, 0xEA, 0xEA];

    // By the number of the color in the ROM. The game gives them those of each window.
    private static readonly Rgba[] Colors = [default, new(128, 128, 128, 255), new(255, 255, 255, 255), new(0, 0, 0, 255)];

    private readonly Dictionary<string, Image> _pictures = [];

    public ExtractedLetters Extract()
    {
        _pictures.Clear();
        var font = new DialogueLetters(japanese);
        var letters = DialogueFont.Letters.ToArray();
        var data = new LetterData(
            Read("japanese", [.. letters.Select(glyph => Draw(font, glyph.Letter, glyph.Page, glyph.Code)), .. ReadMenuSigns()],
                ReadCloser(japanese, font, [.. letters.Where(glyph => glyph.Page == 0).Select(glyph => (glyph.Letter, glyph.Code))])),
            english is null ? null : ReadEnglish(english));
        return new ExtractedLetters(data, new Dictionary<string, Image>(_pictures));
    }

    private LetterSheet ReadEnglish(Rom rom)
    {
        var font = new DialogueLetters(rom);
        var letters = EnglishFont.Letters.ToArray();
        return Read("english", [.. letters.Select(glyph => Draw(font, glyph.Letter, 0, glyph.Code))], ReadCloser(rom, font, letters));
    }

    private static Glyph Draw(DialogueLetters font, char letter, int page, int code)
    {
        var (picture, width) = font.DrawLetter(page, code);
        return new(letter, picture, width);
    }

    private LetterSheet Read(string name, Glyph[] glyphs, CloserLetters[] closer)
    {
        var sheet = new LetterSheet(name, string.Concat(glyphs.Select(glyph => glyph.Letter)), [.. glyphs.Select(glyph => glyph.Width)], closer);
        var image = new Image(LetterSheet.Columns * LetterSheet.Size, sheet.Rows * LetterSheet.Size);
        for (var i = 0; i < glyphs.Length; i++)
        {
            if (glyphs[i].Width is < 1 or > LetterSheet.Size)
            {
                throw new RomException($"The letter '{glyphs[i].Letter}' has the unknown width {glyphs[i].Width}. Check the ROM.");
            }

            var (row, column) = Math.DivRem(i, LetterSheet.Columns);
            for (var at = 0; at < glyphs[i].Picture.Length; at++)
            {
                var (y, x) = Math.DivRem(at, LetterSheet.Size);
                image[column * LetterSheet.Size + x, row * LetterSheet.Size + y] = Colors[glyphs[i].Picture[y, x]];
            }
        }

        _pictures.Add(name, image);
        return sheet;
    }

    /// <summary>Only the letters of the first page of the font get closer, and only to one of that page.</summary>
    private static CloserLetters[] ReadCloser(Rom rom, DialogueLetters font, (char Letter, int Code)[] letters)
    {
        var code = rom.Bytes(MoveCloser, MovesCloser.Length);
        if (code.SequenceEqual(DoesNothing))
        {
            return [];
        }

        if (!code.SequenceEqual(MovesCloser))
        {
            throw new RomException($"The letters are put together in an unknown way at ${MoveCloser:X6}. Check the ROM.");
        }

        return [
            .. from next in letters
               let before = string.Concat(letters.Where(letter => font.IsCloserTo(letter.Code, next.Code)).Select(letter => letter.Letter))
               where before != ""
               select new CloserLetters(next.Letter, before),
        ];
    }

    private Glyph[] ReadMenuSigns()
    {
        var font = Decompressor.Decompress(japanese, japanese.Pointer(MenuFont), MenuFontSize);
        return [.. MenuSigns.Select(sign => ReadMenuSign(font, sign))];
    }

    private Glyph ReadMenuSign(byte[] font, char sign)
    {
        var code = Names.ShiftJis.GetBytes([sign]);
        var (group, place) = Math.DivRem(code[1] - FirstTrail, GroupSize);
        var list = MenuLetters + japanese.Word(MenuLetters + (code[0] - FirstLead) * BytesPerPlace);
        var upper = list + (group * 2 * GroupSize + place) * BytesPerPlace;
        int[] tiles = [japanese.Word(upper), japanese.Word(upper + GroupSize * BytesPerPlace)];
        var picture = new byte[LetterSheet.Size, LetterSheet.Size];
        for (var i = 0; i < TileGraphics.Size * LetterSheet.Size; i++)
        {
            var (y, x) = Math.DivRem(i, TileGraphics.Size);
            var tile = tiles[y / TileGraphics.Size];
            var row = tile * BytesPerTile + y % TileGraphics.Size * 2;
            // Above this there are the ways to turn it, which these do not have.
            if (tile > TileNumber || row >= font.Length)
            {
                throw new RomException($"The sign '{sign}' of the menus has the unknown tile ${tile:X4}. Check the ROM.");
            }

            var bit = TileGraphics.Size - 1 - x;
            var color = (byte)(font[row] >> bit & 1 | (font[row + 1] >> bit & 1) << 1);
            if (y >= MenuDrop)
            {
                picture[y - MenuDrop, x] = color;
            }
            else if (color != 0)
            {
                throw new RomException($"The sign '{sign}' of the menus is higher than expected. Check the ROM.");
            }
        }

        return new(sign, picture, TileGraphics.Size);
    }

    private sealed record Glyph(char Letter, byte[,] Picture, int Width);
}
