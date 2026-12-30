using Fe4.Core.Data;

namespace Fe4.Extractor;

/// <param name="Pictures">By the name of their file, without the extension.</param>
public sealed record ExtractedNarrationLetters(NarrationLetterData Data, IReadOnlyDictionary<string, Image> Pictures)
{
    /// <param name="folder">That of the map of the narration.</param>
    public void Save(string folder)
    {
        Data.Save(folder);
        foreach (var (name, image) in Pictures)
        {
            PngWriter.Write(image, WorldMapData.PictureFile(folder, name));
        }
    }
}

/// <summary>Reads the letters that a narration needs, and how far each one goes from the next.</summary>
public sealed class NarrationLetterExtractor(Rom japanese, Rom? english = null)
{
    // Where the original moves a letter closer to the one before. Project Naga takes it out.
    private const int MoveCloser = 0x918686;
    private const int ColorCount = 4;
    private const int BytesPerColor = 2;

    // The first four colors of those of the map, which are the ones of the text.
    private const int Colors = 0x8CDC00;

    private static readonly byte[] MovesCloser = [0x20, 0xBA, 0x86];
    private static readonly byte[] DoesNothing = [0xEA, 0xEA, 0xEA];

    private readonly Dictionary<string, Image> _images = [];

    public ExtractedNarrationLetters Extract(NarrationData narration)
    {
        _images.Clear();
        var texts = narration.Steps.OfType<Narrate>().Select(step => step.Text).ToArray();
        var data = new NarrationLetterData(
            Read(japanese, "letters", LettersOf(texts.SelectMany(text => text.Japanese)), DialogueFont.PlaceOf),
            english is null ? null : Read(english, "letters-english", LettersOf(texts.SelectMany(text => text.English ?? [])), PlaceInEnglish));
        return new ExtractedNarrationLetters(data, new Dictionary<string, Image>(_images));
    }

    private static string LettersOf(IEnumerable<DialogueCue> cues) =>
        string.Concat(cues.OfType<DialogueText>().SelectMany(text => text.Text).Distinct().Order());

    private static (int Page, int Code)? PlaceInEnglish(char letter) =>
        Names.EnglishLetters.Where(known => known.Letter == letter).Select(known => ((int, int)?)(0, known.Code)).FirstOrDefault();

    private LetterSheet Read(Rom rom, string name, string letters, Func<char, (int Page, int Code)?> placeOf)
    {
        var font = new DialogueLetters(rom);
        var places = letters.Select(letter => placeOf(letter)
            ?? throw new RomException($"The letter '{letter}' of the narration is not in the known font. Check DialogueFont.")).ToArray();
        var image = new Image(letters.Length * LetterSheet.Size, LetterSheet.Size);
        var colors = ReadColors();
        var widths = new int[letters.Length];
        for (var i = 0; i < letters.Length; i++)
        {
            (var picture, widths[i]) = font.DrawLetter(places[i].Page, places[i].Code);
            if (widths[i] is < 1 or > LetterSheet.Size)
            {
                throw new RomException($"The letter '{letters[i]}' has the unknown width {widths[i]}. Check the ROM.");
            }

            for (var at = 0; at < picture.Length; at++)
            {
                var (y, x) = Math.DivRem(at, LetterSheet.Size);
                if (picture[y, x] != 0)
                {
                    image[i * LetterSheet.Size + x, y] = colors[picture[y, x]];
                }
            }
        }

        _images.Add(name, image);
        return new LetterSheet(name, letters, widths, ReadCloser(rom, font, letters, places));
    }

    /// <summary>Only the letters of the first page of the font get closer, and only to one of that page.</summary>
    private static string[] ReadCloser(Rom rom, DialogueLetters font, string letters, (int Page, int Code)[] places)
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

        var first = Enumerable.Range(0, letters.Length).Where(i => places[i].Page == 0).ToArray();
        return [
            .. from letter in first
               from next in first
               where font.IsCloserTo(places[letter].Code, places[next].Code)
               select $"{letters[letter]}{letters[next]}",
        ];
    }

    private Rgba[] ReadColors() =>
        [.. Enumerable.Range(0, ColorCount).Select(i => TileGraphics.ReadColor(japanese.Bytes(Colors + i * BytesPerColor, BytesPerColor)))];
}
