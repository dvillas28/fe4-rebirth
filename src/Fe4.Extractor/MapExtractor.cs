using System.Buffers.Binary;
using Fe4.Core.Data;

namespace Fe4.Extractor;

/// <summary>A chapter's map with the pictures of its tiles.</summary>
/// <param name="Tiles">All the tiles, 32 to a row.</param>
/// <param name="AnimatedTiles">A row for each animated tile and a column for each frame.</param>
public sealed record ExtractedMap(MapData Data, Image Tiles, Image AnimatedTiles)
{
    public void Save(string folder)
    {
        Data.Save(folder);
        PngWriter.Write(Tiles, Path.Combine(folder, "tiles.png"));
        PngWriter.Write(AnimatedTiles, Path.Combine(folder, "animated-tiles.png"));
    }
}

/// <summary>Reads the chapter maps, from the prologue (0) to the final chapter (11).</summary>
public sealed class MapExtractor(Rom rom)
{
    public const int ChapterCount = 12;
    public const int TileSize = 16;
    public const int TilesPerRow = 32;

    private const int ChapterMaps = 0x889FC3;
    private const int WidthMode = 4; // Rows of 64 positions, the only mode the game uses.
    private const int LayoutSide = 64;

    // A tile is four pieces of 8x8. The first tiles belong to the chapter; the rest are shared.
    private const int PiecesPerTile = 4;
    private const int BytesPerTile = PiecesPerTile * 2;
    private const int ChapterTileBytes = 256 * BytesPerTile;
    private const int SharedTileBytes = (MapData.TileCount - 256) * BytesPerTile;
    private const int SharedTiles = 0xD95000;

    // Pieces: 640 shared ones and then 128 of the chapter. Two groups of the shared ones move.
    private const int SharedPieces = 0xD90000;
    private const int SharedPieceBytes = 640 * TileGraphics.BytesPerTile;
    private const int ChapterPieceBytes = 128 * TileGraphics.BytesPerTile;

    // The original changes the second group one tick after the first. Here they change together.
    private const int FrameCount = 32;
    private const int TicksPerFrame = 8;
    private static readonly MovingPieces[] Moving =
    [
        new(Address: 0xDB0000, First: 192, Count: 64, Frames: 16),
        new(Address: 0xDC0000, First: 160, Count: 32, Frames: 32),
    ];

    // The map loads palettes 1 to 7. Palette 0 belongs to the menus.
    private const int PaletteCount = 8;

    /// <summary>Returns where the palettes that the map loads are, from the second one.</summary>
    internal int PalettesAddress(int chapter) => Pointer(Pointer(ChapterMaps + chapter * 3) + 9);

    public ExtractedMap Extract(int chapter)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(chapter);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(chapter, ChapterCount);

        var map = Pointer(ChapterMaps + chapter * 3);
        if (rom.Word(map + 12) != WidthMode || rom.Word(map + 16) != 0 || rom.Word(map + 18) != 0)
        {
            throw new RomException($"The map of chapter {chapter} has an unknown format.");
        }

        var width = SizeInTiles(rom.Word(map + 20), chapter);
        var height = SizeInTiles(rom.Word(map + 22), chapter);
        var layout = Decompressor.Decompress(rom, Pointer(map), LayoutSide * LayoutSide * 2);
        var tiles = ReadTiles(Pointer(map + 3));
        var palettes = ReadPalettes(Pointer(map + 9));
        var frames = ReadFrames(Pointer(map + 6));

        var animated = Enumerable.Range(0, tiles.Length)
            .Where(tile => tiles[tile].Any(piece => palettes[piece.Palette] is not null && Moves(piece, frames)))
            .ToArray();
        var data = new MapData(
            width,
            height,
            Grid(width, height, layout, entry => entry & 0x3FF),
            Grid(width, height, layout, entry => entry >> 10),
            [.. Decompressor.Decompress(rom, Pointer(map + 24), MapData.TileCount)],
            new TileAnimation(FrameCount, TicksPerFrame, animated));
        data.Validate();

        var withoutColors = data.Tiles.SelectMany(row => row)
            .FirstOrDefault(tile => tiles[tile].Any(piece => palettes[piece.Palette] is null), -1);
        if (withoutColors >= 0)
        {
            throw new RomException($"The map of chapter {chapter} uses tile {withoutColors}, which has no palette.");
        }

        return new ExtractedMap(data, DrawTiles(tiles, frames[0], palettes), DrawAnimation(animated, tiles, frames, palettes));
    }

    private int Pointer(int address) => rom.Word(address) | rom.Byte(address + 2) << 16;

    private static int SizeInTiles(int pixels, int chapter) =>
        pixels % TileSize == 0 && pixels / TileSize is > 0 and <= LayoutSide
            ? pixels / TileSize
            : throw new RomException($"The map of chapter {chapter} has a side of {pixels} pixels.");

    private static int[][] Grid(int width, int height, byte[] layout, Func<int, int> select) =>
    [
        .. Enumerable.Range(0, height).Select(y => Enumerable.Range(0, width)
            .Select(x => select(WordAt(layout, y * LayoutSide + x)))
            .ToArray()),
    ];

    private Piece[][] ReadTiles(int address)
    {
        byte[] data =
        [
            .. Decompressor.Decompress(rom, address, ChapterTileBytes),
            .. rom.Bytes(SharedTiles, SharedTileBytes),
        ];
        return
        [
            .. Enumerable.Range(0, MapData.TileCount).Select(tile => Enumerable.Range(0, PiecesPerTile)
                .Select(piece => new Piece(WordAt(data, tile * PiecesPerTile + piece)))
                .ToArray()),
        ];
    }

    private Rgba[]?[] ReadPalettes(int address)
    {
        var palettes = new Rgba[]?[PaletteCount];
        for (var i = 1; i < palettes.Length; i++)
        {
            var bytes = rom.Bytes(address + (i - 1) * TileGraphics.BytesPerPalette, TileGraphics.BytesPerPalette);
            palettes[i] = TileGraphics.ReadPalette(bytes);
        }

        return palettes;
    }

    /// <summary>Returns every piece as it looks in each frame.</summary>
    private byte[][][] ReadFrames(int chapterPieces)
    {
        byte[][] still =
        [
            .. TileGraphics.ReadTiles(rom.Bytes(SharedPieces, SharedPieceBytes)),
            .. TileGraphics.ReadTiles(Decompressor.Decompress(rom, chapterPieces, ChapterPieceBytes)),
        ];
        var frames = new byte[FrameCount][][];
        for (var frame = 0; frame < FrameCount; frame++)
        {
            frames[frame] = [.. still];
            foreach (var group in Moving)
            {
                var size = group.Count * TileGraphics.BytesPerTile;
                var pieces = TileGraphics.ReadTiles(rom.Bytes(group.Address + frame % group.Frames * size, size));
                pieces.CopyTo(frames[frame], group.First);
            }
        }

        return frames;
    }

    /// <summary>Some of the pieces in the moving groups look the same in every frame.</summary>
    private static bool Moves(Piece piece, byte[][][] frames) =>
        Moving.Any(group => group.Includes(piece.Number))
        && frames.Any(pieces => !pieces[piece.Number].SequenceEqual(frames[0][piece.Number]));

    private static Image DrawTiles(Piece[][] tiles, byte[][] pieces, Rgba[]?[] palettes)
    {
        var image = new Image(TilesPerRow * TileSize, tiles.Length / TilesPerRow * TileSize);
        for (var i = 0; i < tiles.Length; i++)
        {
            Draw(image, i % TilesPerRow, i / TilesPerRow, tiles[i], pieces, palettes);
        }

        return image;
    }

    private static Image DrawAnimation(int[] animated, Piece[][] tiles, byte[][][] frames, Rgba[]?[] palettes)
    {
        var image = new Image(frames.Length * TileSize, animated.Length * TileSize);
        for (var row = 0; row < animated.Length; row++)
        {
            for (var frame = 0; frame < frames.Length; frame++)
            {
                Draw(image, frame, row, tiles[animated[row]], frames[frame], palettes);
            }
        }

        return image;
    }

    private static void Draw(Image image, int column, int row, Piece[] tile, byte[][] pieces, Rgba[]?[] palettes)
    {
        for (var i = 0; i < tile.Length; i++)
        {
            var piece = tile[i];
            if (piece.Number >= pieces.Length)
            {
                throw new RomException($"A tile uses piece {piece.Number}, but there are only {pieces.Length}.");
            }

            // A tile without a palette stays transparent.
            if (palettes[piece.Palette] is not { } colors)
            {
                continue;
            }

            // The pieces go down the left side and then down the right one.
            var left = column * TileSize + i / 2 * TileGraphics.Size;
            var top = row * TileSize + i % 2 * TileGraphics.Size;
            for (var y = 0; y < TileGraphics.Size; y++)
            {
                for (var x = 0; x < TileGraphics.Size; x++)
                {
                    var fromX = piece.IsFlippedHorizontally ? TileGraphics.Size - 1 - x : x;
                    var fromY = piece.IsFlippedVertically ? TileGraphics.Size - 1 - y : y;
                    image[left + x, top + y] = colors[pieces[piece.Number][fromY * TileGraphics.Size + fromX]];
                }
            }
        }
    }

    private static int WordAt(byte[] data, int index) =>
        BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(index * 2));

    /// <summary>An 8x8 graphic as a tile places it.</summary>
    private readonly record struct Piece(int Entry)
    {
        public int Number => Entry & 0x3FF;

        public int Palette => Entry >> 10 & 7;

        public bool IsFlippedHorizontally => (Entry & 0x4000) != 0;

        public bool IsFlippedVertically => (Entry & 0x8000) != 0;
    }

    private sealed record MovingPieces(int Address, int First, int Count, int Frames)
    {
        public bool Includes(int piece) => piece >= First && piece < First + Count;
    }
}
