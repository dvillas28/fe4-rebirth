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

    /// <summary>The tiles that have something and where they start, or null if there are none.</summary>
    public (Image Picture, int X, int Y)? Cut()
    {
        const int tile = TileGraphics.Size;
        var (left, top, right, bottom) = (width, height, 0, 0);
        for (var i = 0; i < _pixels.Length; i++)
        {
            var (y, x) = Math.DivRem(i, width);
            if (_pixels[i].Alpha > 0)
            {
                (left, top) = (Math.Min(left, x / tile * tile), Math.Min(top, y / tile * tile));
                (right, bottom) = (Math.Max(right, (x / tile + 1) * tile), Math.Max(bottom, (y / tile + 1) * tile));
            }
        }

        if (right == 0)
        {
            return null;
        }

        var cut = new Image(right - left, bottom - top);
        for (var i = 0; i < cut.Width * cut.Height; i++)
        {
            var (y, x) = Math.DivRem(i, cut.Width);
            cut[x, y] = this[left + x, top + y];
        }

        return (cut, left, top);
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
