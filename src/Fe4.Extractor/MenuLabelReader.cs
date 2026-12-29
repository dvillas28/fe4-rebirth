using System.Text.RegularExpressions;

namespace Fe4.Extractor;

/// <summary>Reads the names that Project Naga's menus show, which are pictures made with the ROM's own letters.</summary>
/// <remarks>
/// A label is found through a 16-byte record: its width in tiles, a three-byte position in the file and data this
/// reader does not need. The last eight bytes hold a name as text, but it is often cut, empty or outdated.
/// The picture has two rows of 8x8 tiles, with two bits per pixel.
/// </remarks>
public sealed class MenuLabelReader
{
    public const int RecordSize = 16;

    private const int FontOffset = 0x128000;
    private const int FontAdvancesOffset = 0x119971;
    private const int FontGlyphsPerRow = 8;
    private const int TileSize = 8;
    private const int BytesPerTile = 16;
    private const int LabelHeight = 16;
    private const int GlyphTiles = 2;
    private const int MaxLabelTiles = 8;

    // Below this, a position in the file and the address the console reads are not the same number.
    private const int FirstLabelOffset = 0x400000;

    private readonly Rom _rom;
    private readonly List<Glyph> _glyphs;

    public MenuLabelReader(Rom rom)
    {
        _rom = rom;
        _glyphs = [.. Names.EnglishLetters.Select(letter => ReadGlyph(letter.Code, letter.Letter))];
    }

    /// <param name="recordOffset">Where the label's record is in the file.</param>
    /// <param name="owner">Whose label it is, for the errors.</param>
    public string Read(int recordOffset, string owner)
    {
        try
        {
            var record = _rom.FileBytes(recordOffset, RecordSize);
            var width = record[0];
            var pictureOffset = record[1] | record[2] << 8 | record[3] << 16;
            if (width is < 1 or > MaxLabelTiles || pictureOffset < FirstLabelOffset)
            {
                throw new RomException($"there is no label of {width} tiles at 0x{pictureOffset:X}.");
            }

            var picture = ReadColumns(pictureOffset, width, width * BytesPerTile);
            var readings = new List<string>();
            FindReadings(picture, 0, default, "", startsSentence: true, canLoseItsEdge: false, readings);
            return readings.Count switch
            {
                1 when readings[0].Trim() == readings[0] && readings[0] != "" => readings[0],
                > 1 => throw new RomException(
                    $"the picture at 0x{pictureOffset:X} can be read as '{readings[0]}' or '{readings[1]}'."),
                _ => throw new RomException(
                    $"the picture at 0x{pictureOffset:X} is empty or has something that is not a known letter."),
            };
        }
        catch (RomException error)
        {
            throw new RomException($"English name of {owner}, record at 0x{recordOffset:X}: {error.Message}");
        }
    }

    /// <summary>Reads a line of a longer text, which can lack the outline after its last letter. Returns "" if it is blank.</summary>
    /// <param name="pictureOffset">Where the row of the picture that has the line is in the file.</param>
    /// <param name="tilesPerRow">Those of the whole picture.</param>
    /// <param name="firstTile">Where the line starts in the row.</param>
    /// <param name="startsSentence">Whether a first letter that can be "I" or "l" is "I".</param>
    public string ReadLine(int pictureOffset, int tilesPerRow, int firstTile, int tiles, bool startsSentence)
    {
        var line = ReadColumns(pictureOffset + firstTile * BytesPerTile, tiles, tilesPerRow * BytesPerTile);
        return ReadLine(line, startsSentence, $"0x{pictureOffset:X}, tile {firstTile}");
    }

    /// <summary>
    /// The same, for a line whose tiles go in pairs, each one with the one below. It can have names in the middle: "l" only starts a word
    /// before a vowel, so before anything else it is "I".
    /// </summary>
    public string ReadColumnPairs(int pictureOffset, int columns, bool startsSentence) => Regex.Replace(
        ReadLine(ReadColumns(pictureOffset, columns, BytesPerTile, GlyphTiles * BytesPerTile), startsSentence, $"0x{pictureOffset:X}"),
        @"(?<!\S)l(?![aeiouy])",
        "I");

    private string ReadLine(Column[] line, bool startsSentence, string place)
    {
        if (line.All(column => column == default))
        {
            return "";
        }

        var readings = new List<string>();
        FindReadings(line, 0, default, "", startsSentence, canLoseItsEdge: true, readings);
        return readings.Count == 1
            ? readings[0].Trim()
            : throw new RomException(
                $"the line at {place}, "
                + (readings.Count == 0
                    ? "has something that is not a known letter."
                    : $"can be read as '{readings[0]}' or '{readings[1]}'."));
    }

    /// <summary>Tries every letter at a position. The last column of each one is also the first of the next.</summary>
    /// <param name="canLoseItsEdge">Whether that last column can be outside of the picture.</param>
    private void FindReadings(
        Column[] picture, int start, Column shared, string text, bool startsSentence, bool canLoseItsEdge, List<string> readings)
    {
        // Two are enough to know that the picture is ambiguous.
        if (readings.Count > 1)
        {
            return;
        }

        if ((ColumnAt(picture, start) == shared || (canLoseItsEdge && start == picture.Length)) && picture.Skip(start + 1).All(column => column == default))
        {
            readings.Add(text);
            return;
        }

        foreach (var glyph in _glyphs)
        {
            // The font draws I and l alike. Use capital I initially and lowercase l elsewhere.
            if (glyph.Letter == (text == "" && startsSentence ? 'l' : 'I'))
            {
                continue;
            }

            var fits = ColumnAt(picture, start) == shared.Under(glyph.Columns[0]);
            for (var i = 1; fits && i < glyph.Advance; i++)
            {
                fits = ColumnAt(picture, start + i) == glyph.Columns[i];
            }

            if (fits)
            {
                FindReadings(
                    picture, start + glyph.Advance, glyph.Columns[glyph.Advance], text + glyph.Letter, startsSentence, canLoseItsEdge, readings);
            }
        }
    }

    private static Column ColumnAt(Column[] picture, int x) => x < picture.Length ? picture[x] : default;

    private Glyph ReadGlyph(int code, char letter)
    {
        var index = code - Names.FirstLetterCode;
        // Letters are 16x16, eight to a row, so the lower half of each is a row of tiles below.
        var tile = index / FontGlyphsPerRow * FontGlyphsPerRow * GlyphTiles * 2 + index % FontGlyphsPerRow * GlyphTiles;
        var columns = ReadColumns(
            FontOffset + tile * BytesPerTile, GlyphTiles, FontGlyphsPerRow * GlyphTiles * BytesPerTile);
        int advance = _rom.FileBytes(FontAdvancesOffset + index, 1)[0];
        return advance >= 1 && advance < columns.Length && columns.Skip(advance + 1).All(column => column == default)
            ? new Glyph(letter, advance, columns)
            : throw new RomException($"The letter '{letter}' of the English font does not fit its width of {advance}.");
    }

    private Column[] ReadColumns(int offset, int tiles, int bytesToLowerHalf, int bytesToNextTile = BytesPerTile)
    {
        var columns = new Column[tiles * TileSize];
        for (var half = 0; half < LabelHeight / TileSize; half++)
        {
            var data = _rom.FileBytes(offset + half * bytesToLowerHalf, (tiles - 1) * bytesToNextTile + BytesPerTile);
            for (var x = 0; x < columns.Length; x++)
            {
                for (var y = 0; y < TileSize; y++)
                {
                    var row = x / TileSize * bytesToNextTile + y * 2;
                    var bit = TileSize - 1 - x % TileSize;
                    var color = (data[row] >> bit & 1) | (data[row + 1] >> bit & 1) << 1;
                    columns[x] = columns[x].With(color, half * TileSize + y);
                }
            }
        }

        return columns;
    }

    private sealed record Glyph(char Letter, int Advance, Column[] Columns);

    /// <summary>A column of 16 pixels, with a bit for each one that is stroke or outline.</summary>
    private readonly record struct Column(int Stroke, int Outline)
    {
        public Column With(int color, int y) => color switch
        {
            0 => this,
            2 => this with { Stroke = Stroke | 1 << y },
            3 => this with { Outline = Outline | 1 << y },
            _ => throw new RomException($"color {color} is not used in letters."),
        };

        /// <summary>Joins two columns in the same place. The stroke covers the outline.</summary>
        public Column Under(Column other)
        {
            var stroke = Stroke | other.Stroke;
            return new Column(stroke, (Outline | other.Outline) & ~stroke);
        }
    }
}
