using Fe4.Core.Data;
using Fe4.Game.Map;
using Godot;

namespace Fe4.Game.Style;

/// <summary>
/// The letters of the original as a font of Godot, so that they are written as any other text. Each of their pixels takes a whole
/// number of the screen's, whatever the size of the game's window is, and all of their colors come from who writes: that of the text
/// for the stroke, and that of its edge for what surrounds it.
/// </summary>
/// <remarks>It has a single size, because pixels cannot grow little by little. There is a font for each one that the game uses.</remarks>
public sealed class OriginalFont : IDisposable
{
    // Godot takes any size of outline as this one in a font of pictures.
    private const int WithEdge = 1;

    // Of the 16 lines of a letter, the text stands on this one, and what is below the last one is only an edge.
    internal const int Baseline = 12;
    private const int LineHeight = 15;

    // How much of the color of the stroke has what smooths it. The rest is of the edge, as in the windows of the original.
    private const float Soft = 0.35f;

    private static readonly Vector2I Letters = new(LetterSheet.Size, 0);
    private static readonly Vector2I Edges = new(LetterSheet.Size, WithEdge);

    private readonly LetterSheet _sheet;
    private readonly float _pixel;
    private float _unit;

    /// <param name="folder">Where the extractor left the picture.</param>
    /// <param name="pixel">How many units of the interface each pixel takes, but for the rounding.</param>
    public OriginalFont(LetterSheet sheet, string folder, float pixel)
    {
        using var extracted = PictureFile.LoadImage(
            LetterData.PictureFile(folder, sheet.Picture), new Vector2I(LetterSheet.Columns, sheet.Rows) * LetterSheet.Size);
        extracted.Convert(Image.Format.Rgba8);
        _pixel = pixel;
        (_sheet, var picture) = SignLetters.AddTo(sheet, extracted);
        using var strokes = Paint(picture, value => value switch { 255 => 1, 0 => 0, _ => Soft });
        using var edges = Paint(picture, _ => 1);
        picture.Dispose();
        Font.FixedSize = LetterSheet.Size;
        Font.FixedSizeScaleMode = TextServer.FixedSizeScaleMode.Disable;
        Font.Antialiasing = TextServer.FontAntialiasing.None;
        Font.SubpixelPositioning = TextServer.SubpixelPositioning.OneQuarter;
        Font.SetTextureImage(0, Letters, 0, strokes);
        Font.SetTextureImage(0, Edges, 0, edges);
    }

    public FontFile Font { get; } = new();

    /// <summary>Whether it has all the letters of a text.</summary>
    public bool CanWrite(string text) => text.All(letter => char.IsControl(letter) || IndexOf(letter) >= 0);

    /// <summary>Makes the letters of the size that goes with a window of the game.</summary>
    /// <param name="toScreen">How many pixels of the screen each unit of the interface takes.</param>
    public void Fit(float toScreen)
    {
        var unit = Math.Max(1, Mathf.RoundToInt(_pixel * toScreen)) / toScreen;
        if (unit == _unit)
        {
            return;
        }

        _unit = unit;
        Font.SetCacheAscent(0, LetterSheet.Size, Baseline * unit);
        Font.SetCacheDescent(0, LetterSheet.Size, (LineHeight - Baseline) * unit);
        for (var letter = ' '; letter < '\uffff'; letter++)
        {
            if (IndexOf(letter) is var index and >= 0)
            {
                Add(letter, index);
            }
        }
    }

    public void Dispose() => Font.Dispose();

    private void Add(char letter, int index)
    {
        var (row, column) = Math.DivRem(index, LetterSheet.Columns);
        var place = new Rect2(new Vector2(column, row) * LetterSheet.Size, new Vector2(LetterSheet.Size, LetterSheet.Size));
        Font.SetGlyphAdvance(0, LetterSheet.Size, letter, new Vector2(_sheet.Widths[index] * _unit, 0));
        foreach (var size in new[] { Letters, Edges })
        {
            Font.SetGlyphOffset(0, size, letter, new Vector2(0, -Baseline * _unit));
            Font.SetGlyphSize(0, size, letter, place.Size * _unit);
            Font.SetGlyphUVRect(0, size, letter, place);
            Font.SetGlyphTextureIdx(0, size, letter, 0);
        }
    }

    private int IndexOf(char letter) => _sheet.Letters.IndexOf(letter) is var index and >= 0 ? index : _sheet.Letters.IndexOf(Wide(letter));

    /// <summary>The same letter as the Japanese texts write it.</summary>
    private static char Wide(char letter) => letter switch
    {
        ' ' => '　',
        '。' => '｡',
        '、' => '､',
        '「' => '｢',
        '」' => '｣',
        '・' => '･',
        > ' ' and <= '~' => (char)(letter - '!' + '！'),
        _ => letter,
    };

    private static Image Paint(Image picture, Func<byte, float> seen)
    {
        var painted = Image.CreateEmpty(picture.GetWidth(), picture.GetHeight(), false, Image.Format.Rgba8);
        for (var y = 0; y < picture.GetHeight(); y++)
        {
            for (var x = 0; x < picture.GetWidth(); x++)
            {
                var color = picture.GetPixel(x, y);
                painted.SetPixel(x, y, new Color(1, 1, 1, color.A == 0 ? 0 : seen((byte)color.R8)));
            }
        }

        return painted;
    }
}
