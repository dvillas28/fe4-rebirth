using System.Buffers.Binary;
using Fe4.Core.Data;

namespace Fe4.Extractor;

/// <summary>
/// Reads the card with the name of a chapter. The names are drawn, and the English ROM has its own, in two lines. The rest comes from the
/// Japanese one.
/// </summary>
public sealed class CardExtractor(Rom japanese, Rom? english = null)
{
    public const int ChapterCount = 12;

    private const int Tile = TileGraphics.Size;
    private const int Columns = ScreenData.Width / Tile;
    private const int BytesPerRow = Columns * TileSheet.BytesPerEntry;
    private const int BytesPerColor = 2;
    private const byte ToVideoMemory = 2;
    private const byte InOrder = 0x80;
    // Those that the cards ask for. The last chapter does not change the music.
    private static readonly int[] Songs = [0, 0x26, 0x55, 0x56, 0x63, 0x66, 0x6B, 0x7A, 0x81];

    // What is unpacked and copied: the size, where it goes in the memory of the graphics, a kind, and from where.
    private const int LettersCopy = 0x80F42B;
    private const int TextureCopy = 0x80F433;
    private const int TextureMapCopy = 0x80F43B;
    private const int Letters = 0xDD3FA6;
    private const int EnglishLetters = 0x4314F0;
    private const int Texture = 0xDD20A0;
    private const int TextureMap = 0xDD2D90;
    private const int CopyKind = 1;
    private const int LettersInMemory = 0;
    private const int TextureInMemory = 0x4000;
    private const int TextureMapInMemory = 0x6000;
    private const int MostGraphics = 0x8000;
    private const int WholeMap = 0x800;

    // The maps of all the names go together, and a routine for each chapter copies its own.
    private const int UnpackMaps = 0x80F3DD;
    private const int UnpackedMaps = 0x80F3E7;
    private const int Maps = 0xDD629E;
    private const int EnglishMaps = 0x425A10;
    private const int ChapterRoutines = 0x80F413;
    private const int LettersMap = 0x5000;
    private const int MostRows = 8;
    private const int EmptyTile = 0x80F3C9;

    private const int LoadColors = 0x80F3B1;
    private const int LoadLastColors = 0x80F3BE;
    // Two bytes before them, because the code counts down from the end.
    private const int BeforeColors = 0xDD7EAE;
    private const int LettersPalette = 4;
    private const int TexturePalette = 6;
    private const int TextureCopyPalette = 7;

    // The tables that tell the console how far to the side each line of the texture and of the letters is.
    private const int PlainLines = 0x91F964;
    private const int WaveOffsets = 0x91F988;
    private const int WaveSize = 0x91F994;
    private const int StillLines = 0x91F9E4;
    private const int SlideOffsets = 0x91FA04;
    private const int SlideTableEnd = 0x91FA0F;
    private const int BytesPerLine = 3;
    // The console counts these lines with seven bits. The eighth one, and a zero, mean something else.
    private const int LinesBeforeWaves = 93;
    private const int LinesBeforeSlides = 96;
    // Those of the Japanese name. After them, the tables have something else.
    private const int MovingLines = 3 * Tile;
    private const int OffsetsBank = 0x910000;
    private const int Waves = 0x91F9AD;
    private const int Slides = 0x91FA27;

    private const int LoadSong = 0x91F7AD;
    private const int LoadHold = 0x91F842;
    private const int ChapterSongs = 0x91F7B7;
    private const int ChapterHolds = 0x91F872;
    private const int BrightenTicks = 0x91F7D3;
    private const int DarkenTicks = 0x91F8A3;
    private const int LettersTicksIn = 0x91F791;
    private const int LettersTicksOut = 0x91F8C8;
    private const int LettersStepsIn = 0x91F798;
    private const int LettersStepsOut = 0x91F856;

    private readonly Dictionary<string, Image> _images = [];

    public (CardData Data, IReadOnlyDictionary<string, Image> Pictures) Extract(params int[] chapters)
    {
        _images.Clear();
        CheckScreen();
        _images.Add("card-texture", ReadTexture());
        var palette = Colors(0, 1);
        var background = BinaryPrimitives.ReadUInt16LittleEndian(palette);
        var data = new CardData(
            "card-texture", TextureTicks: 2, new TitleColor(background & 0x1F, background >> 5 & 0x1F, background >> 10 & 0x1F),
            ReadLines(), ReadFadeIn(), ReadFadeOut(), [.. chapters.Select(ReadChapter)]);
        return (data, _images);
    }

    /// <summary>Checks what goes over what, and that the letters move one pixel closer in each frame.</summary>
    private void CheckScreen()
    {
        // Only the letters show, and the texture is added to them.
        japanese.Expect(0x80F4FB, 0xA9, 0x01, 0x85, 0x96, 0xA9, 0x02, 0x85, 0x97);
        japanese.Expect(0x80F52B, 0xA9, 0x02, 0x85, 0x9A, 0xA9, 0x01, 0x85, 0x9B);
        // One line that comes from the right, and one from the left.
        japanese.Expect(0x91FA60, 0xE8, 0xBF, 0x8F, 0x83, 0x7F, 0xF0, 0x05, 0x3A);
        japanese.Expect(0x91FA6F, 0xBF, 0x8F, 0x83, 0x7F, 0xF0, 0x05, 0x1A);
        // The texture goes up by half of the count of frames.
        japanese.Expect(0x91F953, 0xA5, 0xDB, 0x4A, 0x85, 0x85);
        // The tables change where the texture and the letters are from side to side, and not their height.
        japanese.Expect(0x80F375, 0x0F, 0x02);
        japanese.Expect(0x80F388, 0x0D, 0x02);
        // In each table, the first lines have no offset, and the others have their own, one by one.
        japanese.Expect(0x91F96C, 0xA9, 0x00, 0x00);
        japanese.Expect(0x91F97B, 0xA9, 0x01);
        japanese.Expect(0x91F9ED, 0xA9, 0x00, 0x00);
        japanese.Expect(0x91F9FB, 0xA9, 0x01);
        // Which colors fade: those of the letters, and the following palette, that nothing uses.
        japanese.Expect(0x91FA9A, 0x18, 0x22, 0xE1, 0x8E, 0x9F, 0x00, 0xD0, 0x20, 0x00, LettersPalette * TileGraphics.BytesPerPalette, 0x00);
    }

    private ChapterCard ReadChapter(int chapter)
    {
        if (chapter is < 0 or >= ChapterCount)
        {
            throw new RomException($"The chapter {chapter} has no card. There are {ChapterCount}, from 0.");
        }

        var song = japanese.Word(japanese.Target(LoadSong, Instructions.LoadFrom).In(ChapterSongs) + chapter * 2);
        var hold = japanese.Word(japanese.Target(LoadHold, Instructions.CompareWith).In(ChapterHolds) + chapter * 2);
        if (!Songs.Contains(song))
        {
            throw new RomException($"The card of the chapter {chapter} has the unknown song {song}.");
        }

        return hold is > 0 and < 1024
            ? new ChapterCard(
                chapter, song == 0 ? null : song, hold, ReadName(japanese, chapter, ""), english is null ? null : ReadName(english, chapter, "-english"))
            : throw new RomException($"The card of the chapter {chapter} stays for the unknown time {hold}.");
    }

    private TitlePart ReadName(Rom rom, int chapter, string suffix)
    {
        var sheet = new TileSheet().Add(0, ReadCopy(rom, LettersCopy, rom == english ? EnglishLetters : Letters, LettersInMemory))
            .Color(LettersPalette, 0, Colors(LettersPalette, TileGraphics.ColorsPerPalette))
            // The empty tiles use this one.
            .Color(0, 0, []);
        // One goes around the name. Without colors, it cannot have anything.
        sheet.Draw(1, rom.Number(EmptyTile, Instructions.LoadA));
        var routine = ChapterRoutines & 0xFF0000 | rom.Word(ChapterRoutines + chapter * 2);
        rom.Expect(routine, Instructions.Call, 0xBD, 0xA4, 0x80, ToVideoMemory);
        var (from, size, to) = (rom.Pointer(routine + 5), rom.Word(routine + 8), rom.Word(routine + 11));
        var (first, row) = (from - rom.LoadedAddress(UnpackedMaps), Math.DivRem(to - LettersMap, Columns));
        if (rom.Byte(routine + 10) != InOrder || size == 0 || size % BytesPerRow != 0 || size / BytesPerRow > MostRows || first != chapter * size || row.Remainder != 0
            || row.Quotient < 0 || (row.Quotient + size / BytesPerRow) * Tile > ScreenData.Height)
        {
            throw new RomException($"The name of the chapter {chapter} is copied in an unknown way at ${routine:X6}.");
        }

        var maps = Decompressor.Decompress(rom, rom.LoadedAddress(UnpackMaps).In(rom == english ? EnglishMaps : Maps), ChapterCount * size);
        var image = sheet.Draw(Columns, TileSheet.Entries(maps.AsSpan(first, size), Columns, 0, 0, Columns, size / BytesPerRow));
        var (cut, x, y) = image.Cut() ?? throw new RomException($"The name of the chapter {chapter} is empty.");
        var name = $"card-{chapter}{suffix}";
        _images.Add(name, cut);
        return new TitlePart(name, x, row.Quotient * Tile + y);
    }

    private Image ReadTexture()
    {
        var sheet = new TileSheet().Add(0, ReadCopy(japanese, TextureCopy, Texture, TextureInMemory));
        foreach (var palette in new[] { TexturePalette, TextureCopyPalette })
        {
            sheet.Color(palette, 0, Colors(TexturePalette, TileGraphics.ColorsPerPalette));
        }

        // The last palette is a copy of the one before.
        if (japanese.Target(LoadLastColors, Instructions.LoadFrom) - japanese.Target(LoadColors, Instructions.LoadFrom) != TexturePalette * TileGraphics.BytesPerPalette)
        {
            throw new RomException("The texture of the card has unknown colors. Check the ROM.");
        }

        var map = ReadCopy(japanese, TextureMapCopy, TextureMap, TextureMapInMemory);
        return map.Length == WholeMap
            ? sheet.Draw(Columns, TileSheet.Entries(map, Columns, 0, 0, Columns, Columns))
            : throw new RomException("The texture of the card has an unknown size. Check the ROM.");
    }

    /// <summary>
    /// After the last line of a table, the console goes on with its value. The original adds the wave to what its memory had there, so what it
    /// shows is different in some of the lines. This is what the ROM says.
    /// </summary>
    private CardLine[] ReadLines()
    {
        var (plain, still) = (japanese.SmallNumber(PlainLines, Instructions.LoadA), japanese.SmallNumber(StillLines, Instructions.LoadA));
        // The table of the letters has the lines that are still before the others.
        if (japanese.Number(WaveSize, Instructions.CompareY) != MovingLines * TileSheet.BytesPerEntry
            || japanese.Number(SlideTableEnd, Instructions.CompareX) != (1 + MovingLines) * BytesPerLine)
        {
            throw new RomException("A table of the lines of the card has an unknown size. Check the ROM.");
        }

        if (plain != LinesBeforeWaves || still != LinesBeforeSlides)
        {
            throw new RomException($"The lines of the card move from the unknown lines {plain} and {still}. Check the ROM.");
        }

        var waves = Offsets((OffsetsBank | japanese.Number(WaveOffsets, Instructions.AddFromY)).In(Waves));
        var slides = Offsets((OffsetsBank | japanese.Number(SlideOffsets, Instructions.LoadFromY)).In(Slides));
        return
        [
            .. Enumerable.Range(0, ScreenData.Height).Select(line => new CardLine(
                At(waves, line - plain),
                // It says where the screen is over the letters, so they go to the other side.
                -At(slides, line - still))),
        ];

        int[] Offsets(int address) => [.. Enumerable.Range(0, MovingLines).Select(i => (int)(short)japanese.Word(address + i * 2))];

        static int At(int[] offsets, int line) => line < 0 ? 0 : offsets[Math.Min(line, offsets.Length - 1)];
    }

    /// <summary>
    /// The letters start black, and in each step their channels get closer to their value by what is left, divided by the steps that are left. The
    /// console leaves out the fraction, so nothing happens until the last steps, and then each one brings all of them one closer.
    /// </summary>
    private CardFade ReadFadeIn()
    {
        var (ticks, steps) = (japanese.Ticks(LettersTicksIn, Instructions.LoadA), japanese.Ticks(LettersStepsIn, Instructions.LoadA));
        var brighten = japanese.Ticks(BrightenTicks, Instructions.CompareA);
        // There is one more step to get there, and another one to find that it has ended.
        var frames = ticks * (steps + 3);
        return frames >= OpeningData.Brightest * brighten
            ? new CardFade(
                [.. Enumerable.Range(0, frames).Select(frame => Math.Min(frame / brighten, OpeningData.Brightest))],
                [.. Enumerable.Range(0, frames).Select(frame => Math.Clamp(steps - StepAt(frame, ticks), 0, WindowShade.Darkest))])
            : throw new RomException("The card stays before it appears completely. Check the ROM.");
    }

    /// <summary>To go dark, the same division takes one from each channel in each step.</summary>
    private CardFade ReadFadeOut()
    {
        var (ticks, steps) = (japanese.Ticks(LettersTicksOut, Instructions.CompareA), japanese.Ticks(LettersStepsOut, Instructions.LoadA));
        var darken = japanese.Ticks(DarkenTicks, Instructions.CompareA);
        var frames = OpeningData.Brightest * darken;
        return steps > 2 * WindowShade.Darkest
            ? new CardFade(
                [.. Enumerable.Range(0, frames).Select(frame => OpeningData.Brightest - frame / darken)],
                [.. Enumerable.Range(0, frames).Select(frame => Math.Clamp(StepAt(frame, ticks), 0, WindowShade.Darkest))])
            : throw new RomException("The letters of the card go dark in an unknown way. Check the ROM.");
    }

    /// <summary>The step that the colors have reached, from 0. The first one comes after its time.</summary>
    private static int StepAt(int frame, int ticks) => Math.Max(0, frame / ticks - 1);

    private static byte[] ReadCopy(Rom rom, int address, int source, int destination)
    {
        var (size, to, kind, from) = (rom.Word(address), rom.Word(address + 2), rom.Byte(address + 4), rom.Pointer(address + 5));
        return size is > 0 and <= MostGraphics && to == destination && kind == CopyKind
            ? Decompressor.Decompress(rom, from.In(source), size)
            : throw new RomException($"The graphics of the card are copied in an unknown way at ${address:X6}. Check the ROM.");
    }

    private ReadOnlySpan<byte> Colors(int palette, int count) => japanese.Bytes(
        japanese.Target(LoadColors, Instructions.LoadFrom).In(BeforeColors) + BytesPerColor + palette * TileGraphics.BytesPerPalette, count * BytesPerColor);
}
