namespace Fe4.Extractor;

/// <summary>One of the squares that the console draws anywhere on the screen.</summary>
/// <param name="Entry">The tile, palette and flips, as a map has them.</param>
public sealed record Sprite(int X, int Y, int Size, int Entry)
{
    public static Sprite[] Read(Rom rom, int address, int small = 8, int large = 16)
    {
        const int most = 64;
        const int bytesPerSprite = 5;
        var count = rom.Word(address);
        if (count is < 1 or > most)
        {
            throw new RomException($"The list of sprites at ${address:X6} has {count}.");
        }

        return
        [
            .. Enumerable.Range(0, count).Select(i =>
            {
                var place = address + 2 + i * bytesPerSprite;
                var (x, look) = (rom.Word(place), rom.Word(place + 3));
                return new Sprite(
                    (x & 0x1FF ^ 0x100) - 0x100,
                    (sbyte)rom.Byte(place + 2),
                    (x & 0x8000) != 0 ? large : small,
                    // Sprites have their palette one bit lower than maps, and no other thing that matters here.
                    look & 0xC1FF | (look >> 9 & 7) << 10);
            }),
        ];
    }

    /// <summary>Draws a group of sprites, cut to where they are. The first one goes in front.</summary>
    public static Image Draw(TileSheet sheet, Sprite[] sprites)
    {
        var (left, top) = (sprites.Min(sprite => sprite.X), sprites.Min(sprite => sprite.Y));
        var whole = new Image(sprites.Max(sprite => sprite.X + sprite.Size) - left, sprites.Max(sprite => sprite.Y + sprite.Size) - top);
        foreach (var sprite in sprites.Reverse())
        {
            if ((sprite.Entry & 0xC000) != 0)
            {
                throw new RomException("A sprite of a screen is turned.");
            }

            var tiles = sprite.Size / TileGraphics.Size;
            var image = sheet.Draw(tiles, [.. Enumerable.Range(0, tiles * tiles).Select(i => sprite.Entry + i / tiles * 16 + i % tiles)]);
            Paste(image, whole, sprite.X - left, sprite.Y - top);
        }

        return whole;
    }

    public static void Paste(Image image, Image onto, int left, int top)
    {
        for (var i = 0; i < image.Width * image.Height; i++)
        {
            var (y, x) = Math.DivRem(i, image.Width);
            if (image[x, y].Alpha > 0)
            {
                onto[left + x, top + y] = image[x, y];
            }
        }
    }
}
