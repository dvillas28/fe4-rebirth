using System.Buffers.Binary;
using Fe4.Core.Data;

namespace Fe4.Extractor;

/// <summary>
/// Reads the history of Jugdral that goes up when a new game starts. The Japanese ROM has its text as text, and the English one, as pictures
/// made with its own letters. The rest comes from the Japanese one.
/// </summary>
public sealed class HistoryExtractor(Rom japanese, Rom? english = null)
{
    private const int Tile = TileGraphics.Size;
    private const int Columns = ScreenData.Width / Tile;
    private const int BytesPerColor = 2;
    private const int BytesPerSmallTile = TileGraphics.BytesPerTile / 2;

    // It starts in the screen of saving, and goes on with rows of the same graphics.
    private const int Tiles = 0x9C8000;
    private const int TilesSize = 0x4800;
    private const int FirstMap = 0x9CBBB7;
    private const int CloudMap = 0x9CBB20;
    private const int MapSize = 0x800;
    private const int SaveColors = 0x9CBFA1;
    private const int SaveColorsSize = 0x200;
    private const int PaletteCount = 8;
    private const int FirstMapTop = 4;

    // One entry for each 16 pixels: the row of the paper, the year and the text.
    private const int Entries = 0x91B34C;
    private const int BytesPerEntry = 6;
    private const int EndOfEntries = 0xFFFF;
    private const int MostEntries = 128;
    private const int RowHeight = 2 * Tile;
    private const int PaperRows = 0x91B546;
    private const int PaperRowSize = 2 * Columns * TileSheet.BytesPerEntry;
    private const int PaperRowCount = 10;
    // An entry with this year has the title of the history, in letters of the menus.
    private const int TitleYear = 0xFF;
    private const int YearDigits = 3;

    // The code that looks for the entries: that of the paper, the years and the texts.
    private const int LoadPaper = 0x91B52C;
    private const int LoadPaperRow = 0x91B536;
    private const int LoadYear = 0x91B22A;
    private const int LoadText = 0x91B2F9;

    private const int YearColumn = 0x91B21A;
    private const int TitleColumn = 0x91B27E;
    private const int TitleLetters = 0x91B29C;
    private const int TitleLength = 0x91B2CD;
    private const int TextBank = 0x91B2E7;
    private const int TextColumn = 0x91B30B;
    // Each ROM has its own title and its own letters.
    private const int Title = 0x91B2D3;
    private const int TitleSize = 18;
    private const int EnglishTitle = 0x91FAE0;
    private const int EnglishTitleSize = 22;
    private const int MenuLetters = 0x7E9D88;
    private const int EnglishMenuLetters = 0x44F000;
    private const int FirstTitleLetter = 0x0A;
    private const int TitleBlank = 0x3F;

    // Where the original copies the letters of the title and the years from, and where the menus unpack theirs.
    private const int CopyMenuLetters = 0x91E715;
    private const int UnpackMenuLetters = 0x80B0D4;
    private const int Unpacked = 0x7E8B88;
    private const int UnpackedSize = 0x1800;
    private const int MenuLettersSize = 0x600;
    private const int MenuLettersPerRow = 16;

    private const int TextColors = 0x91BA6C;
    private const int TextColorCount = 4;
    private const int CloudColors = 0x91BA7C;
    private const int CloudPalette = 4;

    // Project Naga reads the texts with its own code, and has a record for each one.
    private const int EnglishText = 0x512000;
    private const int EnglishRecordSize = 16;
    private const int TextMap = 0x7E9B88;
    private const int MostEnglishColumns = 24;

    private const int SetSong = 0x91E709;
    private const int StartTicks = 0x91E73D;
    private const int TextTop = 0x91E745;
    private const int HoldTicks = 0x91E776;
    private const int ScrollMask = 0x91B172;
    private const int PaperTop = 0x91DFA6;
    private const int TextLeft = 0x91DFAE;

    private readonly Dictionary<string, Image> _images = [];

    public (HistoryData Data, IReadOnlyDictionary<string, Image> Pictures) Extract()
    {
        _images.Clear();
        CheckScreen();
        var paper = ReadPaper(out var count);
        _images.Add("history-paper", paper);
        _images.Add("history-clouds", ReadClouds());
        var (columns, rows) = ScreenExtractor.RepeatsOf(paper);
        var original = ReadText(japanese, count, isEnglish: false);
        var translation = english is null ? null : ReadText(english, count, isEnglish: true);
        var mask = japanese.Number(ScrollMask, Instructions.And);
        if (mask != 1)
        {
            throw new RomException($"The history goes up in the unknown frames ${mask:X4}. Check the ROM.");
        }

        // Its file is made from this one.
        var song = japanese.Number(SetSong, Instructions.LoadA);
        if (song != AudioExtractor.HistorySong)
        {
            throw new RomException($"The history has the unknown song {song}. Check the ROM.");
        }

        var data = new HistoryData(
            new ScreenPicture("history-paper", columns, rows), "history-clouds", original, translation,
            song, japanese.Ticks(StartTicks, Instructions.CompareA),
            // It finds the end in the frame in which it would show the last line.
            ScrollTicks: mask + 1, ScrollPixels: count * RowHeight - 1, CloudTicks: 1, japanese.Ticks(HoldTicks, Instructions.LoadA));
        return (data, _images);
    }

    /// <summary>Checks what goes over what, and that all moves up one pixel at a time.</summary>
    private void CheckScreen()
    {
        // The paper, the letters and the sprites show, and the clouds are only taken from the letters.
        japanese.Expect(0x91E728, 0xA9, 0x16, 0x85, 0x96);
        japanese.Expect(0x91DFE0, 0xA9, 0x01, 0x85, 0x97);
        japanese.Expect(0x91DFEC, 0xA9, 0x02, 0x85, 0x9A, 0xA9, 0x84, 0x85, 0x9B);
        // The clouds move in every frame, and the letters and the paper, in those of ScrollMask.
        japanese.Expect(0x91B16B, 0xA5, 0x81, 0x1A, 0x85, 0x81, 0xA5, 0xDB);
        japanese.Expect(0x91B1AC, 0xA5, 0x89, 0x1A, 0x85, 0x89, 0xA5, 0x85, 0x1A, 0x85, 0x85);
        // The letters start as far up as the paper, so they go together.
        if (japanese.SmallNumber(PaperTop, Instructions.LoadA) != FirstMapTop * Tile || japanese.Number(TextTop, Instructions.LoadA) != FirstMapTop * Tile)
        {
            throw new RomException("The history starts at an unknown height. Check the ROM.");
        }
    }

    private Image ReadPaper(out int count)
    {
        var sheet = SaveSheet();
        var colors = Decompressor.Decompress(japanese, SaveColors, SaveColorsSize);
        for (var palette = 1; palette < PaletteCount; palette++)
        {
            // This one gets the colors of the clouds, so the paper cannot use it.
            if (palette != CloudPalette)
            {
                sheet.Color(palette, 0, colors.AsSpan(palette * TileGraphics.BytesPerPalette, TileGraphics.BytesPerPalette));
            }
        }

        // The first one gets those of the text. The empty tiles use it.
        sheet.Color(0, 0, []);
        var map = Words(Decompressor.Decompress(japanese, FirstMap, MapSize))[(FirstMapTop * Columns)..].ToList();
        var (entries, rows) = (japanese.Target(LoadPaper, Instructions.LoadFrom), japanese.Target(LoadPaperRow, Instructions.LoadFrom));
        if (entries != Entries || rows != PaperRows)
        {
            throw new RomException($"The history is at the unknown addresses ${entries:X6} and ${rows:X6}. Check the ROM.");
        }

        for (count = 0; japanese.Word(Entries + count * BytesPerEntry) is var row && row != EndOfEntries; count++)
        {
            if (row >= PaperRowCount || count == MostEntries)
            {
                throw new RomException($"The entry {count} of the history has the unknown row {row} of the paper.");
            }

            map.AddRange(Words(japanese.Bytes(PaperRows + row * PaperRowSize, PaperRowSize)));
        }

        return sheet.Draw(Columns, [.. map]);
    }

    private Image ReadClouds()
    {
        var sheet = SaveSheet().Color(CloudPalette, 0, japanese.Bytes(CloudColors, TileGraphics.BytesPerPalette));
        return sheet.Draw(Columns, Words(Decompressor.Decompress(japanese, CloudMap, MapSize)));
    }

    private TileSheet SaveSheet() => new TileSheet().Add(0, Decompressor.Decompress(japanese, Tiles, TilesSize));

    private HistoryText ReadText(Rom rom, int count, bool isEnglish)
    {
        var picture = isEnglish ? "history-text-english" : "history-text";
        var image = new Image(ScreenData.Width, ScreenData.Height + count * RowHeight);
        var menuLetters = ReadMenuLetters(rom, isEnglish);
        var letters = new DialogueLetters(rom);
        var labels = isEnglish ? new MenuLabelReader(rom) : null;
        var startsSentence = true;
        var lines = new List<HistoryLine>();
        if (rom.Target(LoadYear, Instructions.LoadFrom) != Entries
            || (isEnglish ? rom.Target(LoadText, Instructions.Call) != EnglishText : rom.Target(LoadText, Instructions.LoadFrom) != Entries))
        {
            throw new RomException("The texts of the history are somewhere unknown. Check the ROM.");
        }

        for (var i = 0; i < count; i++)
        {
            var entry = Entries + i * BytesPerEntry;
            var (year, text, top) = (rom.Word(entry + 2), rom.Word(entry + 4), ScreenData.Height + i * RowHeight);
            if (year == TitleYear)
            {
                if (text != 0)
                {
                    throw new RomException($"The entry {i} of the history has a title and a text.");
                }

                lines.Add(DrawTitle(rom, image, menuLetters, top));
                continue;
            }

            if (year != 0)
            {
                DrawYear(rom, image, menuLetters, year, top);
            }

            if (text == 0)
            {
                if (year != 0)
                {
                    throw new RomException($"The entry {i} of the history has the year {year} and no text.");
                }

                continue;
            }

            var bank = (rom.Number(TextBank, Instructions.LoadA) & 0xFF00) << 8;
            var (left, line, words) = isEnglish
                ? ReadEnglishLine(rom, labels!, bank | text, i, startsSentence)
                : (ColumnAt(rom, TextColumn) * Tile, letters.Draw(bank | text), ReadWords(bank | text));
            var x = Draw(image, line, left - rom.SmallNumber(TextLeft, Instructions.LoadA), top, ReadColors(rom));
            lines.Add(new HistoryLine(x, top, year == 0 ? null : year, words));
            startsSentence = words[^1] is '.' or ':';
        }

        _images.Add(picture, image);
        return new HistoryText(picture, [.. lines]);
    }

    /// <summary>The Japanese text without its blanks at the sides, which the place of the line already tells.</summary>
    private string ReadWords(int address)
    {
        var words = string.Concat(new DialogueReader(japanese, english: false).Read(address).Select(cue => cue switch
        {
            DialogueText text => text.Text,
            DialogueCommand { Action: DialogueAction.SpaceOnePixel or DialogueAction.NewLine } => "",
            _ => throw new RomException($"The text of the history at ${address:X6} does something unknown."),
        })).Trim('　');
        return words.Length > 0 ? words : throw new RomException($"The text of the history at ${address:X6} is empty.");
    }

    private static (int Left, byte[,] Line, string Words) ReadEnglishLine(Rom rom, MenuLabelReader labels, int address, int number, bool startsSentence)
    {
        // The size of the picture, where it is, two places of the memory of the console, and an empty text.
        var record = rom.Bytes(address, EnglishRecordSize);
        var (size, picture) = (rom.Word(address), rom.Pointer(address + 2));
        var columns = size / TileGraphics.BytesPerTile;
        // The map has 32 lines, and the first half of them is the second one of the memory.
        var row = TextMap + ((number & 16) == 0 ? MapSize : 0) + number % 16 * PaperRowSize;
        var (column, half) = Math.DivRem(rom.Pointer(address + 7) - row, TileSheet.BytesPerEntry);
        if (size % TileGraphics.BytesPerTile != 0 || columns is < 1 or > MostEnglishColumns || column < 0 || half != 0 || column + columns > Columns
            || !record[10..].SequenceEqual<byte>([0, 0, 0, 0, 1, 1]))
        {
            throw new RomException($"The record of the English history at ${address:X6} is unknown. Check that the ROM is Project Naga.");
        }

        var line = new byte[RowHeight, columns * Tile];
        var tiles = TileGraphics.ReadTiles(WindowExtractor.Deepen(rom.Bytes(picture, size)));
        for (var i = 0; i < tiles.Length; i++)
        {
            // Two tiles for each column, the upper one first.
            Copy(tiles[i], line, i / 2 * Tile, i % 2 * Tile);
        }

        return (column * Tile, line, labels.ReadColumnPairs(picture, columns, startsSentence));
    }

    /// <summary>The title and the numbers of the years: each one is two tiles, one over the other.</summary>
    private static byte[][] ReadMenuLetters(Rom rom, bool isEnglish)
    {
        // A copy to the memory of the graphics: its kind, from where, how much, how and to where.
        rom.Expect(CopyMenuLetters, Instructions.Call, 0xBD, 0xA4, 0x80, 0x02);
        var from = rom.Pointer(CopyMenuLetters + 5).In(isEnglish ? EnglishMenuLetters : MenuLetters);
        rom.Expect(CopyMenuLetters + 8, 0x00, 0x06, 0x80, 0x00, 0x50);
        if (isEnglish)
        {
            return TileGraphics.ReadTiles(WindowExtractor.Deepen(rom.Bytes(from, MenuLettersSize)));
        }

        var all = Decompressor.Decompress(rom, rom.LoadedAddress(UnpackMenuLetters), UnpackedSize);
        return TileGraphics.ReadTiles(WindowExtractor.Deepen(all.AsSpan(from - Unpacked, MenuLettersSize)));
    }

    private HistoryLine DrawTitle(Rom rom, Image image, byte[][] menuLetters, int top)
    {
        var (address, size) = rom == english ? (EnglishTitle, EnglishTitleSize) : (Title, TitleSize);
        if (rom.Number(TitleLength, Instructions.CompareX) != size)
        {
            throw new RomException("The title of the history has an unknown size. Check the ROM.");
        }

        var codes = rom.Bytes(rom.Target(TitleLetters, Instructions.LoadFrom).In(address), size);
        var line = new byte[RowHeight, codes.Length * Tile];
        var words = "";
        for (var i = 0; i < codes.Length; i++)
        {
            var code = codes[i];
            if (code == TitleBlank)
            {
                words += ' ';
                continue;
            }

            if (code is < FirstTitleLetter or >= FirstTitleLetter + 26)
            {
                throw new RomException($"The title of the history has the unknown letter ${code:X2}.");
            }

            words += (char)('A' + code - FirstTitleLetter);
            CopyMenuLetter(menuLetters, code, line, i * Tile);
        }

        var column = ColumnAt(rom, YearColumn) + ColumnAt(rom, TitleColumn);
        var x = Draw(image, line, column * Tile - rom.SmallNumber(TextLeft, Instructions.LoadA), top, ReadColors(rom));
        return new HistoryLine(x, top, Year: null, words);
    }

    private void DrawYear(Rom rom, Image image, byte[][] menuLetters, int year, int top)
    {
        if (year > 999)
        {
            throw new RomException($"The year {year} of the history does not have {YearDigits} digits.");
        }

        var line = new byte[RowHeight, YearDigits * Tile];
        for (var i = 0; i < YearDigits; i++)
        {
            CopyMenuLetter(menuLetters, $"{year:000}"[i] - '0', line, i * Tile);
        }

        Draw(image, line, ColumnAt(rom, YearColumn) * Tile - rom.SmallNumber(TextLeft, Instructions.LoadA), top, ReadColors(rom));
    }

    /// <summary>What the code adds to the start of a row of the map, which has two bytes for each tile.</summary>
    private static int ColumnAt(Rom rom, int address) =>
        Math.DivRem(rom.Number(address, Instructions.Add), TileSheet.BytesPerEntry) is (var column, 0)
            ? column
            : throw new RomException($"A part of the history starts in the middle of a tile at ${address:X6}. Check the ROM.");

    private static void CopyMenuLetter(byte[][] tiles, int code, byte[,] line, int left)
    {
        var tile = code / MenuLettersPerRow * MenuLettersPerRow * 2 + code % MenuLettersPerRow;
        Copy(tiles[tile], line, left, 0);
        Copy(tiles[tile + MenuLettersPerRow], line, left, Tile);
    }

    private static void Copy(byte[] tile, byte[,] line, int left, int top)
    {
        for (var i = 0; i < tile.Length; i++)
        {
            line[top + i / Tile, left + i % Tile] = tile[i];
        }
    }

    private static Rgba[] ReadColors(Rom rom)
    {
        var colors = new Rgba[TextColorCount];
        for (var i = 1; i < colors.Length; i++)
        {
            colors[i] = TileGraphics.ReadColor(rom.Bytes(TextColors + i * BytesPerColor, BytesPerColor));
        }

        return colors;
    }

    /// <returns>Where the first pixel that shows is.</returns>
    private static int Draw(Image image, byte[,] line, int left, int top, Rgba[] colors)
    {
        var first = int.MaxValue;
        for (var y = 0; y < line.GetLength(0); y++)
        {
            for (var x = 0; x < line.GetLength(1); x++)
            {
                if (line[y, x] == 0)
                {
                    continue;
                }

                if (left + x < 0 || left + x >= image.Width)
                {
                    throw new RomException("A line of the history does not fit in the screen.");
                }

                image[left + x, top + y] = colors[line[y, x]];
                first = Math.Min(first, left + x);
            }
        }

        return first < int.MaxValue ? first : throw new RomException("A line of the history is empty.");
    }

    private static int[] Words(ReadOnlySpan<byte> bytes)
    {
        var words = new int[bytes.Length / TileSheet.BytesPerEntry];
        for (var i = 0; i < words.Length; i++)
        {
            words[i] = BinaryPrimitives.ReadUInt16LittleEndian(bytes[(i * TileSheet.BytesPerEntry)..]);
        }

        return words;
    }
}
