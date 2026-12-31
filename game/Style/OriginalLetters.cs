using Fe4.Core.Data;
using Godot;

namespace Fe4.Game.Style;

/// <summary>The letters of the original in each language and size. See <see cref="Play.LabelText"/>, which is who uses them.</summary>
public sealed class OriginalLetters : IDisposable
{
    // How many units of the interface each pixel takes. With the large ones they are as large as those of the windows, and with the
    // small ones a text takes about as much as with the game's own letters.
    private const int Small = 2;
    private const int Large = PixelGrid.PixelSize;

    /// <summary>From this size of the game's own letters on, those of the original are the large ones.</summary>
    private const int LargeText = 30;

    private const int JapaneseTop = 2;

    /// <summary>For the checks: as without the English ROM.</summary>
    internal static bool IsOnlyJapanese { get; set; }

    private readonly OriginalFont[] _small;
    private readonly OriginalFont[] _large;

    /// <summary>Throws an <see cref="IOException"/> or <see cref="InvalidDataException"/> if the files are not usable.</summary>
    /// <param name="folder">Where the extractor left them.</param>
    public OriginalLetters(string folder)
    {
        var data = LetterData.Load(folder);
        // Without it, the Japanese ones would stand lower than the rest.
        int TopOf(LetterSheet sheet) => sheet == data.Japanese ? JapaneseTop : 0;
        LetterSheet[] sheets = data.English is { } english && !IsOnlyJapanese ? [english, data.Japanese] : [data.Japanese];
        _small = [.. sheets.Select(sheet => new OriginalFont(sheet, folder, Small, TopOf(sheet)))];
        _large = [.. sheets.Select(sheet => new OriginalFont(sheet, folder, Large, TopOf(sheet)))];
    }

    /// <summary>How many units of the interface each pixel of the small ones really takes, which depends on the size of the game's window.</summary>
    public float Pixel => _small[0].Unit;

    /// <summary>How many times larger than they should they are, because each pixel takes a whole number of the screen's. Never less than one.</summary>
    public float Growth => Math.Max(1, Pixel / Small);

    public bool IsLarger => Growth > 1.01f;

    /// <summary>The font with all the letters of a text, or null if none has them.</summary>
    /// <param name="size">The one that the text has with the game's own letters.</param>
    public Font? FontFor(string text, int size) =>
        (size < LargeText ? _small : _large).FirstOrDefault(font => font.CanWrite(text))?.Font;

    /// <summary>See <see cref="OriginalFont.Fit"/>.</summary>
    public void Fit(float toScreen)
    {
        foreach (var font in _small.Concat(_large))
        {
            font.Fit(toScreen);
        }
    }

    public void Dispose()
    {
        foreach (var font in _small.Concat(_large))
        {
            font.Dispose();
        }
    }
}
