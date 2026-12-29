using System.Buffers.Binary;
using Fe4.Core.Data;

namespace Fe4.Extractor;

/// <param name="Pictures">By the name of their file, without the extension.</param>
public sealed record ExtractedWorldMap(WorldMapData Data, IReadOnlyDictionary<string, Image> Pictures)
{
    public void Save(string folder)
    {
        Data.Save(folder);
        foreach (var (name, image) in Pictures)
        {
            PngWriter.Write(image, WorldMapData.PictureFile(folder, name));
        }
    }
}

/// <summary>
/// Reads what the original draws under a narration, but for the portraits. The English ROM only has another map, with its own names: everything
/// else comes from the Japanese one.
/// </summary>
public sealed class WorldMapExtractor(Rom japanese, Rom? english = null)
{
    private const int Tile = TileGraphics.Size;
    private const int Columns = 32;
    private const int BytesPerColor = 2;
    private const int BytesPerEntry = 2;

    // The map is made of squares of two by two tiles, and each square has its tiles from top to bottom and then from left to right.
    private const int SquaresPerRow = NarrationData.MapTiles;
    private const int TilesPerSquare = 4;
    // What gives each thing to the decompressor. The English ROM has other addresses there.
    private const int MapTiles = 0x80B61E;
    private const int MapTilesSize = 0x6000;
    private const int MapPlaces = 0x80B4C6;
    private const int MapPlacesSize = SquaresPerRow * SquaresPerRow * BytesPerEntry;
    private const int MapSquares = 0x80B4E2;
    private const int MapSquaresSize = 0x2400;
    private const int OverlayTiles = 0x80B626;
    private const int OverlayTilesSize = 0x1000;
    private const int LineTiles = 0x80B62E;
    private const int LineTilesSize = 0x100;
    private const int SpriteTiles = 0x80B636;
    private const int SpriteTilesSize = 0x800;
    // What gives the maps of the box and of the lines to the console.
    private const int BoxMap = 0x80B539;
    private const int BoxMapSize = 0x1C0;
    private const int BoxMapPlace = 0x4EA0;
    private const int LineMap = 0x80B554;
    private const int LineMapSize = 0x800;
    private const int LineMapPlace = 0x5800;
    // The map of tiles of the box starts here, with 32 of them in each row.
    private const int BoxLayer = 0x4C00;

    private const int Palettes = 0x8CDC00;
    private const int PaletteCount = 8;
    private const int SpritePalettes = Palettes + PaletteCount * TileGraphics.BytesPerPalette;
    // Those of the lines and of the text have four colors.
    private const int LinePalette = 5;
    private const int ColorsPerSmallPalette = 4;
    private const int LinePeriod = 16;
    // The screen moves the lines that much to the right of the map.
    private const int LinesLeft = 0x8B96D8;

    // The regions and the shadows use the second palette, from these colors on.
    private const int OverlayPalette = 1;
    private const int RegionColor = 1;
    private const int FirstShadowColor = 8;
    private const int ShadowColorCount = 5;
    private const int RegionRoutines = 0x8B8903;
    private const int RegionRows = 21;
    private const int RegionMapSize = 0x800;
    private const int RegionLevels = 0x8B9057;

    private const int MarkerSprites = 0x8B8740;
    private const int StepTile = 0;
    private const int CastleTile = 2;
    private const int MarkerSize = 16;
    private const int ShiningColor = 5;
    private const int ShiningColors = 0x8CDE00;
    private const int MostPieces = 48;
    private const int ShadowRoutines = 0x8B8538;
    private const int ShadowPlacesX = 0x8B85FF;
    private const int ShadowPlacesY = 0x8B865F;
    private const int NoShadow = 0x8B85F0;
    private const int ShadowSize = 32;

    /// <summary>The name of the shadow that each routine loads, and its colors.</summary>
    private static readonly Dictionary<int, (string Name, int Colors)> Shadows = new()
    {
        [0x8B85C4] = ("shadow-red", 0x8CDC30),
        [0x8B8598] = ("shadow-blue", 0x8CDCB0),
    };

    private static readonly Dictionary<int, string> MarkerColors = new() { [1] = "red", [2] = "blue" };

    private const int TopLevels = 0x8B949F;
    private const int BottomLevels = 0x8B95CB;
    private const int BottomLevelCount = 7;
    private const int NoPicture = 0x80;
    private const int BytesPerLevel = 0x1D;
    private const int EdgeLines = 8;
    private const int LinesToWait = 2;
    private const int TopLine = 0x8B9449;
    private const int BottomLine = 0x8B9594;
    private const int LeftEdge = 0x80B580;
    private const int RightEdge = 0x80B584;
    private const int FirstLines = 0x8B913D;
    private const int MapLines = 0x8B9149;
    private const int MoreMapLines = 0x8B9155;

    private const int Arrows = 0x8ADBAF;
    private const int BytesPerArrow = 7;

    // The instructions of the console whose number is read.
    private const byte LoadA = 0xA9;
    private const byte LoadX = 0xA2;
    private const byte CompareA = 0xC9;
    private const byte AndA = 0x29;
    private const byte Subtract = 0xE9;

    private readonly Dictionary<string, Image> _images = [];

    /// <summary>Extracts what a narration needs: the regions that it lights up and the markers that it shows.</summary>
    public ExtractedWorldMap Extract(NarrationData narration)
    {
        _images.Clear();
        var cues = narration.Steps.OfType<Narrate>().SelectMany(step => step.Text.Japanese.Concat(step.Text.English ?? [])).ToArray();
        var regions = narration.Steps.OfType<HighlightRegion>().Select(step => step.Region)
            .Concat(cues.OfType<HighlightCue>().Select(cue => cue.Region)).Distinct().Order();
        var markers = cues.OfType<ShowMarker>().Select(cue => cue.Marker).Distinct().Order();

        var overlay = Overlay();
        var (levels, light) = ReadLight();
        var data = new WorldMapData(
            Pictures: [],
            AddMap("map", japanese),
            english is null ? null : AddMap("map-english", english),
            AddLines(),
            ReadView(),
            [.. regions.Select(region => ReadRegion(region, overlay, levels[^1]))],
            light,
            [.. markers.Select(ReadMarker)],
            ReadMarkerTimes(),
            ReadPortraitFade(),
            ReadBox(overlay));
        return new ExtractedWorldMap(data with { Pictures = [.. _images.Keys] }, new Dictionary<string, Image>(_images));
    }

    private string AddMap(string name, Rom rom)
    {
        var sheet = new TileSheet().Add(0, Decompressor.Decompress(rom, Packed(rom, MapTiles, MapTilesSize, place: 0), MapTilesSize));
        for (var palette = OverlayPalette + 1; palette <= 4; palette++)
        {
            sheet.Color(palette, 0, rom.Bytes(Palettes + palette * TileGraphics.BytesPerPalette, TileGraphics.BytesPerPalette));
        }

        var places = Entries(Decompressor.Decompress(rom, AddressIn(rom, MapPlaces), MapPlacesSize));
        var squares = Entries(Decompressor.Decompress(rom, AddressIn(rom, MapSquares), MapSquaresSize));
        const int columns = SquaresPerRow * 2;
        var entries = new int[columns * columns];
        for (var i = 0; i < entries.Length; i++)
        {
            var (row, column) = Math.DivRem(i, columns);
            var square = places[row / 2 * SquaresPerRow + column / 2];
            if (square >= squares.Length / TilesPerSquare)
            {
                throw new RomException($"The map of the continent has the unknown square {square} at column {column / 2}, row {row / 2}.");
            }

            entries[i] = squares[square * TilesPerSquare + column % 2 * 2 + row % 2];
        }

        return Add(name, sheet.Draw(columns, entries));
    }

    /// <summary>
    /// The lines of the paper. The original moves them with the map, but only by what is left of dividing its place by their period, so they are
    /// still on the paper. They start some pixels after the edge of the map, and here they are turned to start there.
    /// </summary>
    private string AddLines()
    {
        var sheet = new TileSheet().Add(0, WindowExtractor.Deepen(
                Decompressor.Decompress(japanese, Packed(japanese, LineTiles, LineTilesSize, place: 0x4000), LineTilesSize)))
            .Color(LinePalette, 0, japanese.Bytes(Palettes + LinePalette * ColorsPerSmallPalette * BytesPerColor, ColorsPerSmallPalette * BytesPerColor))
            // The empty tiles use this one.
            .Color(0, 0, []);
        var address = Copied(LineMap, LineMapSize, LineMapPlace);
        var drawn = sheet.Draw(Columns, Entries(japanese.Bytes(address, LineMapSize)));
        var left = Number(japanese, LinesLeft, Subtract);
        var lines = new Image(LinePeriod, drawn.Height);
        for (var i = 0; i < drawn.Width * drawn.Height; i++)
        {
            var (y, x) = Math.DivRem(i, drawn.Width);
            if (drawn[x, y] != drawn[x % LinePeriod, y])
            {
                throw new RomException($"The lines of the map of the continent do not repeat every {LinePeriod} pixels.");
            }

            lines[(x + left) % LinePeriod, y] = drawn[x, y];
        }

        return Add("lines", lines);
    }

    private WorldMapView ReadView()
    {
        var (left, right) = (Small(LeftEdge), Small(RightEdge));
        // The lines that the console counts until the map stops, and those where the code that dims the edges starts. That code first waits, and at
        // the bottom it goes on dimming when the map is no longer there.
        var end = MapEnd();
        var top = japanese.Word(TopLine + 2) + LinesToWait;
        var bottom = japanese.Word(BottomLine + 2) + LinesToWait;
        if (left >= right || top + EdgeLines > bottom || end <= bottom || end - bottom >= EdgeLines)
        {
            throw new RomException($"The map of the continent goes from {left} to {right}, and its edges are at the lines {top} and {bottom} of {end}, which is unknown.");
        }

        return new WorldMapView(
            left, top, right - left + 1, end - top, ReadLevels(TopLevels, EdgeLines), ReadLevels(BottomLevels, end - bottom),
            Period(0x8B975B),
            Same(Ticks(0x8B801F, LoadA), Ticks(0x91CC45, LoadA), "goes dark"),
            Ticks(0x828FBA, LoadA));
    }

    /// <summary>
    /// The original dims one line at a time, leaves one in black while it changes to the box, and only then shows it. By then, the box should have
    /// already started.
    /// </summary>
    private int ReadHiddenRows()
    {
        var bottom = japanese.Word(BottomLine + 2) + LinesToWait;
        ReadLevels(BottomLevels, BottomLevelCount);
        return Small(BottomLevels + BottomLevelCount * BytesPerLevel) == NoPicture
            ? bottom + BottomLevelCount + 1 - MapEnd()
            : throw new RomException("The box of the narration appears in an unknown way.");
    }

    /// <summary>The first line without the map, as the console counts them.</summary>
    private int MapEnd() => Small(FirstLines) + Small(MapLines) + Small(MoreMapLines);

    private int[] ReadLevels(int address, int count)
    {
        var levels = new int[count];
        for (var line = 0; line < count; line++)
        {
            levels[line] = Small(address + line * BytesPerLevel);
            if (levels[line] > WorldMapData.Brightest)
            {
                throw new RomException($"The edge of the map of the continent has the unknown brightness {levels[line]}.");
            }
        }

        return levels;
    }

    private TileSheet Overlay() => new TileSheet()
        .Add(0, Decompressor.Decompress(japanese, Packed(japanese, OverlayTiles, OverlayTilesSize, place: 0x3000), OverlayTilesSize))
        // The empty tiles use this one.
        .Color(0, 0, []);

    private (int[] Levels, WorldMapLight Light) ReadLight()
    {
        var count = Same(Ticks(0x8B9048, CompareA), Ticks(0x8B90E1, LoadA) + 1, "lights up a region");
        var levels = Enumerable.Range(0, count).Select(i => japanese.Word(RegionLevels + i * BytesPerColor)).ToArray();
        if (levels.FirstOrDefault(level => level > WorldMapData.MostOfChannel) is var other and not 0)
        {
            throw new RomException($"A region of the map of the continent takes the unknown color ${other:X4}.");
        }

        return (levels, new WorldMapLight(levels, Same(Period(0x8B903B), Period(0x8B90F7), "lights up a region")));
    }

    private WorldMapRegion ReadRegion(MapRegion region, TileSheet overlay, int level)
    {
        const int beforeAddress = 4;
        var routine = RegionRoutines & 0xFF0000 | japanese.Word(RegionRoutines + (int)region * 2);
        var map = Decompressor.Decompress(japanese, AddressIn(japanese, routine + beforeAddress), RegionMapSize);
        var color = new byte[BytesPerColor];
        BinaryPrimitives.WriteUInt16LittleEndian(color, (ushort)level);
        overlay.Color(OverlayPalette, RegionColor, color);
        // The console only gets these rows.
        var picture = overlay.Draw(Columns, TileSheet.Entries(map, Columns, 0, 0, Columns, RegionRows));
        return new WorldMapRegion(region, Add($"region-{char.ToLowerInvariant($"{region}"[0])}{$"{region}"[1..]}", picture));
    }

    private WorldMapMarker ReadMarker(int marker)
    {
        var sprites = Sprite.Read(japanese, MarkerSprites & 0xFF0000 | japanese.Word(MarkerSprites + marker * 2));
        if (sprites.Length >= MostPieces)
        {
            throw new RomException($"The marker {marker} has {sprites.Length} pieces, and the original shows fewer than {MostPieces}.");
        }

        return new WorldMapMarker(
            marker,
            [.. sprites.Select(sprite => new WorldMapPiece(PictureOf(sprite), sprite.X, sprite.Y, (sprite.Entry & 0xC000) == 0xC000))],
            ReadShadow(marker));
    }

    private string PictureOf(Sprite sprite)
    {
        var (tile, palette) = (sprite.Entry & 0x1FF, sprite.Entry >> 10 & 7);
        if (sprite.Size != MarkerSize || tile is not (StepTile or CastleTile) || !MarkerColors.TryGetValue(palette, out var color)
            || (sprite.Entry & 0xC000) is not (0 or 0xC000))
        {
            throw new RomException($"A marker of the map of the continent has the unknown piece ${sprite.Entry:X4}.");
        }

        var name = $"marker-{(tile == StepTile ? "step" : "castle")}-{color}";
        return _images.ContainsKey(name) ? name : Add(name, DrawPiece(tile, palette));
    }

    /// <summary>A piece, with a square for each color if it has the one that shines.</summary>
    private Image DrawPiece(int tile, int palette)
    {
        var sheet = SpriteSheet().Color(palette, 0, japanese.Bytes(SpritePalettes + palette * TileGraphics.BytesPerPalette, TileGraphics.BytesPerPalette));
        var count = ReadShine().Colors;
        var strip = new Image(count * MarkerSize, MarkerSize);
        Image? first = null;
        var isShining = false;
        for (var i = 0; i < count; i++)
        {
            sheet.Color(palette, ShiningColor, japanese.Bytes(ShiningColors + (palette - 1) * count * BytesPerColor + i * BytesPerColor, BytesPerColor));
            var picture = DrawSquare(sheet, tile, palette);
            first ??= picture;
            isShining |= !AreSame(first, picture);
            Sprite.Paste(picture, strip, i * MarkerSize, 0);
        }

        return isShining ? strip : first!;
    }

    private TileSheet SpriteSheet() =>
        new TileSheet().Add(0, Decompressor.Decompress(japanese, Packed(japanese, SpriteTiles, SpriteTilesSize, place: 0x6000), SpriteTilesSize));

    private static Image DrawSquare(TileSheet sheet, int tile, int palette) =>
        sheet.Draw(2, [.. new[] { tile, tile + 1, tile + 16, tile + 17 }.Select(number => number | palette << 10)]);

    private WorldMapShadow? ReadShadow(int marker)
    {
        const int beforeAddress = 4;
        var routine = ShadowRoutines & 0xFF0000 | japanese.Word(ShadowRoutines + marker * 2);
        if (routine == NoShadow)
        {
            return null;
        }

        if (!Shadows.TryGetValue(routine, out var shadow))
        {
            throw new RomException($"The shadow of the marker {marker} is loaded by the unknown routine ${routine:X6}.");
        }

        if (!_images.ContainsKey(shadow.Name))
        {
            var sheet = Overlay().Color(OverlayPalette, FirstShadowColor, japanese.Bytes(shadow.Colors, ShadowColorCount * BytesPerColor));
            var drawn = sheet.Draw(Columns, Entries(Decompressor.Decompress(japanese, AddressIn(japanese, routine + beforeAddress), RegionMapSize)));
            var picture = new Image(ShadowSize, ShadowSize);
            for (var i = 0; i < drawn.Width * drawn.Height; i++)
            {
                var (y, x) = Math.DivRem(i, drawn.Width);
                if (x < ShadowSize && y < ShadowSize)
                {
                    picture[x, y] = drawn[x, y];
                }
                else if (drawn[x, y].Alpha > 0)
                {
                    throw new RomException($"The shadow of a marker is larger than {ShadowSize} pixels.");
                }
            }

            Add(shadow.Name, picture);
        }

        // The original says how much the screen moves over the shadow, so the shadow goes the other way.
        return new WorldMapShadow(shadow.Name, -(short)japanese.Word(ShadowPlacesX + marker * 2), -(short)japanese.Word(ShadowPlacesY + marker * 2));
    }

    /// <summary>How many colors the shining pieces have and how long each one lasts, which are bits of the counter of frames.</summary>
    private (int Colors, int Ticks) ReadShine()
    {
        var bits = Number(japanese, 0x8B8116, AndA);
        var ticks = bits & -bits;
        // The code halves it to get an address of two bytes.
        return ticks == 4 && int.IsPow2(bits + ticks)
            ? ((bits + ticks) / ticks, ticks)
            : throw new RomException($"The markers of the map of the continent shine in the unknown way ${bits:X4}.");
    }

    private WorldMapMarkerTimes ReadMarkerTimes()
    {
        var (colors, ticks) = ReadShine();
        // The place of the colors that change, and how many they are.
        int[] changed = [OverlayPalette * TileGraphics.BytesPerPalette + FirstShadowColor * BytesPerColor, ShadowColorCount];
        if (!changed.SequenceEqual([japanese.Word(0x8B8B83), japanese.Word(0x8B8B81)]) || !changed.SequenceEqual([japanese.Word(0x8B8C32), japanese.Word(0x8B8C34)])
            || Number(japanese, 0x8B871F, CompareA) != MostPieces)
        {
            throw new RomException("The markers of the map of the continent change in an unknown way.");
        }

        return new WorldMapMarkerTimes(
            Period(0x8B8712), colors, ticks,
            Same(Ticks(0x8B8B74, LoadA), Ticks(0x8B8C15, LoadA), "lights up a shadow"),
            Period(0x8B8B6F), Period(0x8B8C0A));
    }

    private WorldMapPortraitFade ReadPortraitFade()
    {
        const int red = 0x8B8FBD;
        const int green = 0x8B8FDD;
        const int blue = 0x8B8FFD;
        // Both numbers count bytes, and the way out ends one step after the last one.
        var count = Same(Ticks(0x8B8C8B, LoadA) + 2, Ticks(0x8B8F0F, CompareA), "fades a portrait") / 2;
        var floors = Enumerable.Range(0, count).Select(i => japanese.Word(red + i * 2)).Reverse().ToArray();
        for (var i = 0; i < count; i++)
        {
            var floor = floors[count - 1 - i];
            if (floor > WorldMapData.MostOfChannel || japanese.Word(green + i * 2) != floor << 5 || japanese.Word(blue + i * 2) != floor << 10)
            {
                throw new RomException($"The portraits of the map of the continent fade in an unknown way in step {i}.");
            }
        }

        return new WorldMapPortraitFade(floors, Period(0x8B8E02), Period(0x8B8F02));
    }

    private WorldMapBox ReadBox(TileSheet overlay)
    {
        var address = Copied(BoxMap, BoxMapSize, BoxMapPlace);
        // Black is also a color of the box, so these are whole.
        for (var palette = 6; palette < PaletteCount; palette++)
        {
            overlay.Color(palette, 0, Colors(palette, TileGraphics.ColorsPerPalette));
        }

        overlay.Color(0, 0, Colors(0, TileGraphics.ColorsPerPalette));
        var drawn = overlay.Draw(Columns, Entries(japanese.Bytes(address, BoxMapSize)));
        var (left, top, right, bottom) = (drawn.Width, drawn.Height, 0, 0);
        for (var i = 0; i < drawn.Width * drawn.Height; i++)
        {
            var (y, x) = Math.DivRem(i, drawn.Width);
            if (drawn[x, y].Alpha > 0)
            {
                (left, top, right, bottom) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x + 1), Math.Max(bottom, y + 1));
            }
        }

        var picture = new Image(right - left, bottom - top);
        for (var i = 0; i < picture.Width * picture.Height; i++)
        {
            var (y, x) = Math.DivRem(i, picture.Width);
            picture[x, y] = drawn[left + x, top + y];
        }

        var place = Number(japanese, 0x8B9246, LoadA);
        var look = Number(japanese, 0x8B9240, LoadA);
        if (look != 0x2100 || (place & 1) != 0)
        {
            throw new RomException($"The text of the narration has the unknown look ${look:X4} or place ${place:X4}.");
        }

        var smallColors = Colors(0, ColorsPerSmallPalette);
        return new WorldMapBox(
            Add("box", picture), left, (BoxMapPlace - BoxLayer) / Columns * Tile + top, ReadHiddenRows(),
            // The column counts bytes of the map of tiles, and the row counts tiles.
            (place & 0xFF) / BytesPerEntry * Tile, (place >> 8) * Tile, 2 * Tile,
            new WindowText("narration", Hex(smallColors[2..]), Hex(smallColors[4..]), Hex(smallColors[6..])),
            Ticks(0x8B91FC, LoadA),
            ReadNext());
    }

    private WorldMapNext ReadNext()
    {
        var sheet = SpriteSheet().Color(0, 0, japanese.Bytes(SpritePalettes, TileGraphics.BytesPerPalette));
        return new WorldMapNext(
            AddArrow("next-bright", Arrows), AddArrow("next-dark", Arrows + BytesPerArrow),
            Number(japanese, 0x8B804E, LoadA), Number(japanese, 0x8B8053, LoadA), Period(0x91826B), Ticks(0x91826E, CompareA));

        string AddArrow(string name, int address)
        {
            var arrow = Sprite.Read(japanese, address);
            return arrow is [{ X: 0, Y: 0, Size: MarkerSize } only] && (only.Entry & ~0x1FF) == 0
                ? Add(name, DrawSquare(sheet, only.Entry, 0))
                : throw new RomException($"The arrow of the narration at ${address:X6} is unknown.");
        }
    }

    private ReadOnlySpan<byte> Colors(int palette, int count) =>
        japanese.Bytes(Palettes + palette * TileGraphics.BytesPerPalette, count * BytesPerColor);

    private static string Hex(ReadOnlySpan<byte> bytes)
    {
        var color = TileGraphics.ReadColor(bytes);
        return $"#{color.Red:x2}{color.Green:x2}{color.Blue:x2}";
    }

    /// <summary>Reads how often something happens, which the original gets from the last bits of its counter of frames.</summary>
    private int Period(int address)
    {
        var bits = Number(japanese, address, AndA);
        return bits < 0x100 && int.IsPow2(bits + 1)
            ? bits + 1
            : throw new RomException($"The map of the continent has the unknown period ${bits:X4} at ${address:X6}.");
    }

    /// <summary>Reads a time or a distance, which cannot be nothing.</summary>
    private int Ticks(int address, byte instruction) =>
        Number(japanese, address, instruction) is var ticks and > 0 and < 256
            ? ticks
            : throw new RomException($"The map of the continent has an unknown time or distance at ${address:X6}.");

    private static int Same(int one, int other, string what) =>
        one == other ? one : throw new RomException($"The original {what} in two different ways on the map of the continent: {one} and {other}.");

    private static int Number(Rom rom, int address, byte instruction) =>
        rom.Byte(address) == instruction
            ? rom.Word(address + 1)
            : throw new RomException($"The map of the continent has another instruction at ${address:X6}: ${rom.Byte(address):X2}.");

    /// <summary>Reads the number of one byte that an instruction has.</summary>
    private int Small(int address) => Number(japanese, address, LoadA) & 0xFF;

    /// <summary>Reads the address that three instructions give to the decompressor.</summary>
    private static int AddressIn(Rom rom, int address)
    {
        const int bank = 5;
        return Number(rom, address, LoadX) | (Number(rom, address + bank, LoadA) & 0xFF) << 16;
    }

    /// <summary>Reads the address of some graphics in what tells the original to load them.</summary>
    private static int Packed(Rom rom, int address, int size, int place) =>
        rom.Word(address) == size && rom.Word(address + 2) == place && rom.Byte(address + 4) == 1
            ? rom.Pointer(address + 5)
            : throw new RomException($"The graphics of the map of the continent are not loaded at ${address:X6}.");

    /// <summary>Reads the address of something that is copied as it is to the console.</summary>
    private int Copied(int address, int size, int place) =>
        japanese.Word(address + 3) == size && japanese.Word(address + 6) == place
            ? japanese.Pointer(address)
            : throw new RomException($"The map of the continent does not copy what is expected at ${address:X6}.");

    private static int[] Entries(ReadOnlySpan<byte> bytes)
    {
        var entries = new int[bytes.Length / BytesPerEntry];
        for (var i = 0; i < entries.Length; i++)
        {
            entries[i] = BinaryPrimitives.ReadUInt16LittleEndian(bytes[(i * BytesPerEntry)..]);
        }

        return entries;
    }

    private static bool AreSame(Image one, Image other) =>
        Enumerable.Range(0, one.Width * one.Height).All(i => one[i % one.Width, i / one.Width] == other[i % one.Width, i / one.Width]);

    private string Add(string name, Image image)
    {
        _images.Add(name, image);
        return name;
    }
}
