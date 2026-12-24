namespace Fe4.Extractor;

public readonly record struct Rgba(byte Red, byte Green, byte Blue, byte Alpha);

/// <summary>A picture in memory. It starts transparent.</summary>
public sealed class Image(int width, int height)
{
    private readonly Rgba[] _pixels = new Rgba[width * height];

    public int Width => width;

    public int Height => height;

    public Rgba this[int x, int y]
    {
        get => _pixels[IndexOf(x, y)];
        set => _pixels[IndexOf(x, y)] = value;
    }

    private int IndexOf(int x, int y)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(x);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(x, width);
        ArgumentOutOfRangeException.ThrowIfNegative(y);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(y, height);
        return y * width + x;
    }
}
