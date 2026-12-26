namespace Fe4.Extractor.Tests;

/// <summary>A made-up ROM with a font where every letter has its own shape, except "I" and "l", as in the real one.</summary>
internal sealed class SyntheticLabelRom
{
    public const int RecordOffset = 0x500000;
    public const int PictureOffset = 0x508000;
    public const int LettersPerLabel = 15;

    private const int Size = 0x510000;
    private const int FontOffset = 0x128000;
    private const int AdvancesOffset = 0x119971;
    private const int FirstCode = 0x10;
    private const int SpaceCode = 0xBF;
    private const int Advance = 4;
    private const int Outline = 3;
    private const int Stroke = 2;

    public byte[] Image { get; } = new byte[Size];

    public SyntheticLabelRom()
    {
        for (var code = FirstCode; code <= SpaceCode; code++)
        {
            Image[AdvancesOffset + code - FirstCode] = Advance;
            if (code != SpaceCode)
            {
                DrawLetter(code, shape: code);
            }
        }
    }

    public static int CodeOf(char letter) => letter switch
    {
        >= 'A' and <= 'Z' => FirstCode + letter - 'A',
        >= 'a' and <= 'z' => 0x2A + letter - 'a',
        '.' => 0x44,
        '\'' => 0x48,
        'á' => 0x89,
        'é' => 0x91,
        'ö' => 0x9E,
        ' ' => SpaceCode,
        _ => throw new ArgumentOutOfRangeException(nameof(letter)),
    };

    /// <summary>Makes one letter look like another.</summary>
    public void Repeat(char letter, char shape) => DrawLetter(CodeOf(letter), CodeOf(shape));

    /// <summary>Draws a name as the label of the first record, in as few tiles as it needs.</summary>
    public SyntheticLabelRom WithLabel(string name) => WithLabel([.. name.Select(CodeOf)]);

    public SyntheticLabelRom WithLabel(params int[] codes)
    {
        var width = (codes.Length * Advance + 1 + 7) / 8;
        WriteRecord(width, PictureOffset);
        Draw(PictureOffset, width, 0, codes);
        return this;
    }

    /// <summary>Draws a line of a description in a part of a picture.</summary>
    /// <param name="row">Where its row of the picture is.</param>
    public void DrawLine(int row, int tilesPerRow, int firstTile, string text) =>
        Draw(row, tilesPerRow, firstTile, [.. text.Select(CodeOf)]);

    private void Draw(int row, int tilesPerRow, int firstTile, int[] codes)
    {
        for (var i = 0; i < codes.Length; i++)
        {
            if (codes[i] != SpaceCode)
            {
                DrawShape(codes[i], (x, y, color) => SetPixel(
                    row + (y / 8 * tilesPerRow + firstTile + (i * Advance + x) / 8) * 16, (i * Advance + x) % 8, y % 8, color));
            }
        }
    }

    public void WriteRecord(int width, int pictureOffset)
    {
        Image[RecordOffset] = (byte)width;
        Image[RecordOffset + 1] = (byte)pictureOffset;
        Image[RecordOffset + 2] = (byte)(pictureOffset >> 8);
        Image[RecordOffset + 3] = (byte)(pictureOffset >> 16);
    }

    public string Read() => new MenuLabelReader(new Rom(Image)).Read(RecordOffset, "item 7");

    private void DrawLetter(int code, int shape)
    {
        var index = code - FirstCode;
        var offset = FontOffset + index / 8 * 0x200 + index % 8 * 0x20;
        DrawShape(shape, (x, y, color) => SetPixel(offset + y / 8 * 0x100 + x / 8 * 16, x % 8, y % 8, color));
    }

    /// <summary>An outline on both sides, with the code's bits as strokes between them.</summary>
    private static void DrawShape(int code, Action<int, int, int> draw)
    {
        var strokes = code == CodeOf('I') ? CodeOf('l') : code;
        for (var y = 0; y < 16; y++)
        {
            draw(0, y, Outline);
            draw(Advance, y, Outline);
            draw(1, y, y < 8 && (strokes >> y & 1) != 0 ? Stroke : Outline);
        }
    }

    private void SetPixel(int tileOffset, int x, int y, int color)
    {
        for (var plane = 0; plane < 2; plane++)
        {
            var mask = (byte)(0x80 >> x);
            var offset = tileOffset + y * 2 + plane;
            Image[offset] = (byte)((color >> plane & 1) != 0 ? Image[offset] | mask : Image[offset] & ~mask);
        }
    }
}
