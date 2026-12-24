using System.Collections.Immutable;
using Fe4.Core.Data;

namespace Fe4.Extractor;

/// <summary>The sprites of the map, with a picture for each one.</summary>
/// <param name="Pictures">In the order of the sprites in <paramref name="Data"/>, with the player's colors.</param>
public sealed record ExtractedMapSprites(MapSpriteData Data, IReadOnlyList<Image> Pictures, Image Cursor)
{
    public void Save(string folder)
    {
        Data.Save(folder);
        PngWriter.Write(Cursor, Path.Combine(folder, "cursor.png"));
        foreach (var (sprite, picture) in Data.Sprites.Zip(Pictures))
        {
            PngWriter.Write(picture, Path.Combine(folder, $"{sprite.Name}.png"));
        }
    }
}

/// <summary>Reads the sprites units have on the map, and which one each class uses.</summary>
public sealed class MapSpriteExtractor(Rom rom)
{
    private const int ClassCount = 72;
    private const int ClassRules = 0x83805E;
    private const int BytesPerRule = 5;
    private const int MaxRules = 16;
    private const int AnyGender = 0xFF;
    private const int TallFlag = 0x8000;

    private const int StandingTicks = 16;
    private const int WalkDelays = 0x88CBE8;

    private const int WalkOffsetSets = 0x88D488;
    private const int WalkOffsets = 0x88D4C6;
    private const int WalkOffsetSetCount = 3;
    private const int BytesPerWalkOffsetSet = MapSpriteData.Facings * MapSpriteData.WalkingFrames * 2;

    // Own, enemy, allied and neutral come first. Two that units do not use separate them from the gray one.
    private const int Palettes = 0x8C9520;
    private const int PlayerPalette = 0;
    private const int GrayPalette = 6;

    // Units on foot. One of the walking pieces repeats another and covers the same place.
    private static readonly Shape Short = new(
        "short",
        new MapSpriteCell(Size: 24, X: -4, Y: -8),
        Walking: 0x88D365,
        WalkingCount: 65,
        WalkingPieces: [new(0, 0), new(8, 0), new(8, 8), new(16, 8), new(16, 0), new(0, 8), new(8, 8), new(8, 16), new(16, 16), new(0, 16)],
        Standing: 0xD70000,
        StandingCount: 63,
        StandingPieces: [new(4, 8), new(12, 8), new(4, 16), new(12, 16)]);

    // Mounted and flying units.
    private static readonly Shape Tall = new(
        "tall",
        new MapSpriteCell(Size: 32, X: -8, Y: -16),
        Walking: 0x88D428,
        WalkingCount: 32,
        WalkingPieces:
        [
            new(0, 0), new(8, 0), new(16, 0), new(24, 0), new(0, 16), new(8, 16), new(16, 16), new(24, 16),
            new(0, 8), new(8, 8), new(16, 8), new(24, 8), new(0, 24), new(8, 24), new(16, 24), new(24, 24),
        ],
        Standing: 0xDA0000,
        StandingCount: 31,
        StandingPieces: [new(8, 16), new(16, 16), new(8, 24), new(16, 24), new(8, 8), new(16, 8)]);

    public ExtractedMapSprites Extract()
    {
        var rules = Enumerable.Range(0, ClassCount).Select(ReadRules).ToArray();

        // Two sprites are empty, and no class uses them.
        var numbers = rules.SelectMany(list => list).Select(rule => rule.Sprite).Distinct()
            .OrderBy(number => number)
            .ToArray();
        var sprites = numbers.Select(ReadSprite).ToArray();
        var pixels = sprites.Zip(numbers, (sprite, number) => ReadPixels(sprite, number)).ToArray();

        var used = pixels.SelectMany(sprite => sprite.Cast<byte>()).Distinct()
            .Where(color => color != 0)
            .Order()
            .ToArray();
        var player = ReadPalette(PlayerPalette);
        if (used.Select(color => player[color]).Distinct().Count() != used.Length)
        {
            throw new RomException("The map sprites use two of the player's colors that are the same.");
        }

        var data = new MapSpriteData(
            Short.Cell,
            Tall.Cell,
            new FrameSequence([0, 1, 2, 1], StandingTicks),
            new FrameSequence([0, 1, 2, 3], ReadWalkingTicks(numbers)),
            [.. Enumerable.Range(0, WalkOffsetSetCount).Select(ReadWalkOffsets)],
            new MapSpriteColors(
                Player: Colors(PlayerPalette, used),
                Enemy: Colors(1, used),
                Allied: Colors(2, used),
                Neutral: Colors(3, used),
                Gray: Colors(GrayPalette, used)),
            MapCursorExtractor.Data,
            sprites,
            [.. rules.Select(list => list.Select(rule => rule.ToData()).ToArray())]);
        data.Validate();
        return new ExtractedMapSprites(
            data, [.. pixels.Select(sprite => Draw(sprite, player))], new MapCursorExtractor(rom).Extract());
    }

    private Rule[] ReadRules(int classId)
    {
        // Knight Lord has no last rule of its own, and goes on to the ones of the next class.
        var address = new OffsetTable(rom, ClassRules, ClassCount)[classId];
        var rules = new List<Rule>();
        while (rules.Count < MaxRules)
        {
            var character = rom.Word(address);
            int gender = rom.Byte(address + 2);
            var sprite = rom.Word(address + 3);
            if (gender is not ((int)Gender.Male or (int)Gender.Female or AnyGender)
                || (gender == AnyGender && character != 0)
                || NumberOf(sprite) >= ShapeOf(sprite).WalkingCount)
            {
                throw new RomException($"Class {classId} has an unknown rule for its map sprite.");
            }

            rules.Add(new Rule(
                sprite,
                gender == AnyGender ? null : (Gender)gender,
                character == 0 ? null : character));
            if (gender == AnyGender)
            {
                return [.. rules];
            }

            address += BytesPerRule;
        }

        throw new RomException($"The rules for the map sprite of class {classId} do not end.");
    }

    private MapSprite ReadSprite(int sprite)
    {
        int? offsets = null;
        if (sprite >= TallFlag)
        {
            var start = rom.Word(WalkOffsetSets + NumberOf(sprite) * 2);
            offsets = start / BytesPerWalkOffsetSet;
            if (start % BytesPerWalkOffsetSet != 0 || offsets >= WalkOffsetSetCount)
            {
                throw new RomException($"The map sprite {NameOf(sprite)} has unknown walk offsets.");
            }
        }

        return new MapSprite(
            NameOf(sprite), sprite >= TallFlag, NumberOf(sprite) < ShapeOf(sprite).StandingCount, offsets);
    }

    /// <summary>Returns the color numbers of the whole picture, by row and then by column.</summary>
    private byte[,] ReadPixels(MapSprite sprite, int id)
    {
        var shape = ShapeOf(id);
        var number = NumberOf(id);
        var size = shape.Cell.Size;
        var pixels = new byte[MapSpriteData.Rows * size, MapSpriteData.Columns * size];

        if (sprite.HasStandingFrames)
        {
            var length = MapSpriteData.StandingFrames * shape.StandingPieces.Length * TileGraphics.BytesPerTile;
            var pieces = TileGraphics.ReadTiles(rom.Bytes(shape.Standing + number * length, length));
            Place(pieces, shape.StandingPieces, size, firstRow: 0);
        }

        var address = shape.Walking + number * 3;
        var frames = MapSpriteData.Facings * MapSpriteData.WalkingFrames;
        var walking = Decompressor.Decompress(
            rom,
            rom.Word(address) | rom.Byte(address + 2) << 16,
            frames * shape.WalkingPieces.Length * TileGraphics.BytesPerTile);
        Place(TileGraphics.ReadTiles(walking), shape.WalkingPieces, size, firstRow: 1);

        if (!pixels.Cast<byte>().Any(color => color != 0))
        {
            throw new RomException($"A class uses the map sprite {sprite.Name}, which is empty.");
        }

        return pixels;

        void Place(byte[][] pieces, ImmutableArray<Point> places, int cell, int firstRow)
        {
            for (var i = 0; i < pieces.Length; i++)
            {
                var frame = i / places.Length;
                var left = frame % MapSpriteData.Columns * cell + places[i % places.Length].X;
                var top = (firstRow + frame / MapSpriteData.Columns) * cell + places[i % places.Length].Y;
                for (var pixel = 0; pixel < pieces[i].Length; pixel++)
                {
                    pixels[top + pixel / TileGraphics.Size, left + pixel % TileGraphics.Size] = pieces[i][pixel];
                }
            }
        }
    }

    private int ReadWalkingTicks(int[] sprites)
    {
        var delays = sprites.Select(sprite => rom.Byte(WalkDelays + NumberOf(sprite))).Distinct().ToArray();
        if (delays.Length != 1)
        {
            throw new RomException("The map sprites do not all walk at the same speed.");
        }

        // The frame changes on the tick after the count reaches zero.
        return delays[0] + 1;
    }

    private MapSpriteWalkOffsets ReadWalkOffsets(int set)
    {
        return new MapSpriteWalkOffsets(Rows(0), Rows(1));

        int[][] Rows(int axis) =>
        [
            .. Enumerable.Range(0, MapSpriteData.Facings).Select(facing => Enumerable.Range(0, MapSpriteData.WalkingFrames)
                .Select(frame => (int)rom.Byte(
                    WalkOffsets + set * BytesPerWalkOffsetSet + (facing * MapSpriteData.WalkingFrames + frame) * 2 + axis))
                .ToArray()),
        ];
    }

    private Rgba[] ReadPalette(int number) => TileGraphics.ReadPalette(
        rom.Bytes(Palettes + number * TileGraphics.BytesPerPalette, TileGraphics.BytesPerPalette));

    private string[] Colors(int palette, byte[] used)
    {
        var colors = ReadPalette(palette);
        return [.. used.Select(color => colors[color]).Select(color => $"#{color.Red:x2}{color.Green:x2}{color.Blue:x2}")];
    }

    private static Image Draw(byte[,] pixels, Rgba[] colors)
    {
        var image = new Image(pixels.GetLength(1), pixels.GetLength(0));
        for (var y = 0; y < image.Height; y++)
        {
            for (var x = 0; x < image.Width; x++)
            {
                image[x, y] = colors[pixels[y, x]];
            }
        }

        return image;
    }

    private static Shape ShapeOf(int sprite) => sprite >= TallFlag ? Tall : Short;

    private static int NumberOf(int sprite) => sprite & ~TallFlag;

    private static string NameOf(int sprite) => $"{ShapeOf(sprite).Name}-{NumberOf(sprite):D2}";

    private readonly record struct Point(int X, int Y);

    private sealed record Rule(int Sprite, Gender? Gender, int? Character)
    {
        public MapSpriteRule ToData() => new(NameOf(Sprite), Gender, Character);
    }

    /// <summary>How the original stores one of the two kinds of sprite, and where each 8x8 piece goes in a cell.</summary>
    /// <param name="Walking">Pointers to compressed frames.</param>
    /// <param name="Standing">Frames one after the other.</param>
    private sealed record Shape(
        string Name,
        MapSpriteCell Cell,
        int Walking,
        int WalkingCount,
        ImmutableArray<Point> WalkingPieces,
        int Standing,
        int StandingCount,
        ImmutableArray<Point> StandingPieces);
}
