using System.Buffers.Binary;
using System.Collections.Immutable;
using Fe4.Core.Data;

namespace Fe4.Extractor;

/// <param name="Pictures">In the order of <paramref name="Data"/>, with the frames one below the other.</param>
public sealed record ExtractedBackdrops(BackdropData Data, ImmutableArray<Image> Pictures)
{
    public void Save(string folder)
    {
        Data.Save(folder);
        for (var i = 0; i < Pictures.Length; i++)
        {
            PngWriter.Write(Pictures[i], BackdropData.PictureFile(folder, i));
        }
    }
}

/// <summary>Reads the pictures behind conversations, with what the original draws in front of them, such as leaves and pillars.</summary>
public sealed class BackdropExtractor(Rom rom)
{
    // The fountain, the gate, the alley, the throne, the hallway and the cloister.
    private const int PictureCount = 6;
    private const int Pictures = 0x8ABACF;

    private const int Columns = BackdropData.Width / TileGraphics.Size;
    private const int Rows = BackdropData.Height / TileGraphics.Size;
    private const int BytesPerEntry = 2;

    // What goes in front fills the screen, but only has something in the rows of the picture.
    private const int FrontRows = 32;
    private const int FirstRow = 9;

    // Where the console has the tiles of what goes in front.
    private const int FrontTiles = 512;
    private const int MostFrontTiles = 256;
    private const int PaletteCount = 8;

    private const int BytesPerColor = 2;
    private const int End = 0xFFFF;

    // How many colors the original has for each one that changes.
    private const int MovingColors = 32;

    // The water of the fountain takes three colors in a row, and each time starts from the next one. The torches of the
    // hallway have a list for each of their four colors.
    private static readonly Dictionary<int, Movement> Movements = new()
    {
        [0] = new(Frames: 0x8AE0C7, Colors: 0x8CA000, ColorCount: 3, BytesBetweenColors: BytesPerColor, FirstColor: 0x38),
        [4] = new(Frames: 0x8AE12F, Colors: 0x8CCB00, ColorCount: 4, MovingColors * BytesPerColor, FirstColor: 0x43),
    };

    public ExtractedBackdrops Extract()
    {
        var drawn = Enumerable.Range(0, PictureCount).Select(Read).ToArray();
        return new ExtractedBackdrops(
            new BackdropData([.. drawn.Select(picture => picture.Data)]), [.. drawn.Select(picture => picture.Image)]);
    }

    private (BackdropPicture Data, Image Image) Read(int number)
    {
        // Five addresses: the tiles in front, those of the picture, the colors, and where the tiles in front and the others go.
        var parts = rom.Pointer(Pictures + number * 3);
        var tiles = new Dictionary<int, byte[]>();
        AddTiles(rom.Pointer(parts + 3), 0, FrontTiles);
        AddTiles(rom.Pointer(parts), FrontTiles, MostFrontTiles);
        var colors = rom.Bytes(rom.Pointer(parts + 6), PaletteCount * TileGraphics.BytesPerPalette).ToArray();
        var front = Decompressor.Decompress(rom, rom.Pointer(parts + 9), Columns * FrontRows * BytesPerEntry);
        var back = Decompressor.Decompress(rom, rom.Pointer(parts + 12), Columns * Rows * BytesPerEntry);

        var movement = Movements.GetValueOrDefault(number);
        var frames = movement is null ? [] : ReadFrames(number, movement);
        var image = new Image(BackdropData.Width, BackdropData.Height * Math.Max(1, frames.Length));
        for (var pixel = 0; pixel < image.Width * image.Height; pixel++)
        {
            // Behind everything the original has black.
            image[pixel % image.Width, pixel / image.Width] = new Rgba(0, 0, 0, byte.MaxValue);
        }

        for (var frame = 0; frame < Math.Max(1, frames.Length); frame++)
        {
            for (var i = 0; i < movement?.ColorCount; i++)
            {
                BinaryPrimitives.WriteUInt16LittleEndian(
                    colors.AsSpan((movement.FirstColor + i) * BytesPerColor),
                    (ushort)rom.Word(movement.Colors + i * movement.BytesBetweenColors + frames[frame].Colors * BytesPerColor));
            }

            Draw(back, firstRow: 0, frame);
            Draw(front, FirstRow, frame);
        }

        return (new BackdropPicture(Math.Max(1, frames.Length), frames.Length > 0 ? frames[0].Ticks : 1), image);

        void AddTiles(int address, int first, int most)
        {
            var graphics = TileGraphics.ReadTiles(Decompressor.DecompressUpTo(rom, address, most * TileGraphics.BytesPerTile));
            for (var i = 0; i < graphics.Length; i++)
            {
                tiles[first + i] = graphics[i];
            }
        }

        void Draw(byte[] layer, int firstRow, int frame)
        {
            for (var i = 0; i < Columns * Rows; i++)
            {
                int entry = BinaryPrimitives.ReadUInt16LittleEndian(layer.AsSpan((firstRow * Columns + i) * BytesPerEntry));
                if (!tiles.TryGetValue(entry & 0x3FF, out var tile))
                {
                    throw new RomException($"Backdrop {number} uses tile {entry & 0x3FF}, which it does not have.");
                }

                var palette = TileGraphics.ReadPalette(colors.AsSpan((entry >> 10 & 7) * TileGraphics.BytesPerPalette));
                var (flipX, flipY) = ((entry & 0x4000) != 0 ? 7 : 0, (entry & 0x8000) != 0 ? 7 : 0);
                for (var pixel = 0; pixel < tile.Length; pixel++)
                {
                    if (palette[tile[pixel]] is { Alpha: > 0 } color)
                    {
                        image[
                            i % Columns * TileGraphics.Size + (pixel % TileGraphics.Size ^ flipX),
                            frame * BackdropData.Height + i / Columns * TileGraphics.Size + (pixel / TileGraphics.Size ^ flipY)] = color;
                    }
                }
            }
        }
    }

    /// <summary>Returns which colors each frame has and how long it lasts.</summary>
    private (int Colors, int Ticks)[] ReadFrames(int number, Movement movement)
    {
        var frames = new List<(int Colors, int Ticks)>();
        for (var address = movement.Frames; rom.Word(address) != End; address += 4)
        {
            // The original counts down to 0, which is one tick more.
            frames.Add((rom.Word(address + 2), rom.Word(address) + 1));
        }

        return frames.Count > 0
            && frames.All(frame => frame.Colors + movement.ColorCount <= MovingColors && frame.Ticks == frames[0].Ticks)
            ? [.. frames]
            : throw new RomException($"Backdrop {number} moves in an unknown way.");
    }

    /// <summary>The colors of a picture that change to make it move.</summary>
    /// <param name="Frames">Where the ROM has which colors each frame uses and how long it lasts.</param>
    /// <param name="FirstColor">The place of the first one that changes, among all of the picture.</param>
    private sealed record Movement(int Frames, int Colors, int ColorCount, int BytesBetweenColors, int FirstColor);
}
