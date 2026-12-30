namespace Fe4.Game.Opening;

/// <summary>A picture with the five bits that the console has for each channel, to change its colors exactly as it does.</summary>
public sealed class ConsolePicture
{
    /// <summary>The most that a channel can have.</summary>
    public const int Most = 31;

    /// <summary>The most light that the whole screen can have.</summary>
    public const int Brightest = 15;

    /// <summary>How many bytes each pixel takes, both in what is given and in what is painted.</summary>
    public const int Channels = 4;

    private const int Colors = 3;

    private readonly byte[] _pixels;

    /// <param name="pixels">Red, green, blue and alpha, by lines.</param>
    public ConsolePicture(int width, byte[] pixels)
    {
        (Width, Height) = (width, pixels.Length / Channels / width);
        _pixels = [.. pixels];
        for (var i = 0; i < _pixels.Length; i++)
        {
            // The extractor repeats the upper bits to fill the byte.
            _pixels[i] >>= i % Channels == Colors ? 0 : 3;
        }
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>The three channels of a pixel, or nothing if it is out of the picture or has no color.</summary>
    public ReadOnlySpan<byte> At(int x, int y)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height)
        {
            return [];
        }

        var pixel = _pixels.AsSpan((y * Width + x) * Channels, Channels);
        return pixel[Colors] == 0 ? [] : pixel[..Colors];
    }

    /// <summary>All the pixels of a line, with the alpha of each one after its three channels, or nothing if it is out of the picture.</summary>
    public ReadOnlySpan<byte> Line(int y) => y < 0 || y >= Height ? [] : _pixels.AsSpan(y * Width * Channels, Width * Channels);

    /// <summary>The same in a picture that repeats downwards.</summary>
    public ReadOnlySpan<byte> LineAround(int y) => Line(Wrap(y, Height));

    /// <summary>The same as <see cref="At"/> in a picture that repeats in both directions.</summary>
    public ReadOnlySpan<byte> Around(int x, int y) => At(Wrap(x, Width), Wrap(y, Height));

    /// <summary>What a channel of the screen has with less light, in the 8 bits of today.</summary>
    public static byte Lit(int value, int brightness)
    {
        var level = value * brightness / Brightest;
        return (byte)(level << 3 | level >> 2);
    }

    private static int Wrap(int value, int size) => (value % size + size) % size;
}
