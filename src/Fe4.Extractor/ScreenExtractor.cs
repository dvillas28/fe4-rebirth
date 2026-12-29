using Fe4.Core.Data;

namespace Fe4.Extractor;

/// <param name="Pictures">By the name of their file, without the extension.</param>
public sealed record ExtractedScreens(ScreenData Data, IReadOnlyDictionary<string, Image> Pictures)
{
    public void Save(string folder)
    {
        Data.Save(folder);
        foreach (var (name, image) in Pictures)
        {
            PngWriter.Write(image, ScreenData.PictureFile(folder, name));
        }
    }
}

/// <summary>
/// Reads the backgrounds, shades and ornaments of the screens that fill the console's and that the prologue shows. Letters and portraits
/// are not in them, and the icons of <see cref="IconExtractor"/> are only the ones that have other colors in these screens.
/// </summary>
public sealed class ScreenExtractor(Rom rom)
{
    private const int Columns = 32;
    private const int Tile = TileGraphics.Size;
    private const int BackgroundPalettes = 8;
    private const int BackgroundColors = BackgroundPalettes * TileGraphics.ColorsPerPalette;

    private const int VisibleRows = ScreenData.Height / Tile;
    private const int WholeMap = 0x800;

    // The frames of the menus of the map, and the colors of the screens made with them.
    private const int Frames = 0xDD72B0;
    private const int FramesSize = 0xC00;
    private const int FirstFrame = 0x300;
    private const int WindowColors = 0xDE0000;

    private const int SheetHeader = 0xDD6730;
    private const int SheetHeaderRows = 11;
    private const int SheetBody = 0xDD69F0;
    private const int SheetBodyRows = 35;
    private const int SheetColors = 0xDE2AC0;
    private const int SheetShade = 0x89923F;
    private const int SheetBodyTop = 10 * Tile;

    private const int BloodFrame = 0xDE1A40;
    private const int BloodWheel = 0xDE1600;
    private const int BloodRows = 17;
    private const int BloodTiles = 0xDD0000;
    private const int BloodTilesSize = 0x2600;
    private const int BloodShade = 0x899265;
    private const int BloodFrameTop = 88;
    private const int BloodWheelTop = 84;
    // In this page, the last line of the header does not show.
    private const int BloodHeaderLines = 87;

    private const int Marks = 0xDE0A00;
    private const int MarksSize = 0xC00;
    private const int FirstMark = 0x140;
    private const int CrestColors = 0xDE2CA0;
    private const int GlintColors = 0xDE2C60;
    private const int CrestPalette = 7;
    private const int GlintPalette = 5;
    private const int Crests = 0x898ED8;
    private static readonly ScreenPoint CrestsCenter = new(0x7E, 0xAC);
    private const int BloodlinesWithCrest = 12;
    private const int GlintX = 0x898F43;
    private const int GlintY = 0x898F5B;
    private static readonly ScreenPoint GlintOffset = new(-1, -4);
    private const int GlintTicks = 0x898FD4;
    private const int GlintPauses = 0x898FEC;
    private const int Glints = 0x899004;
    private const int MajorGlintTicks = 0x899081;
    private const int MajorGlints = 0x899099;
    private const int LoptousGlints = 0x898E6C;
    private const int GlintFrames = 4;
    // These are in the instructions that use them.
    private static readonly ScreenPoint LoptousGlint = new(0x7C, 0xA0);
    private const int LoptousGlintTicks = 0x898E20;
    private const int LoptousGlintPause = 0x898E31;

    private const int UnitsHeader = 0xDE22C0;
    private const int UnitsHeaderRows = 7;
    private const int UnitsRows = 0x80CA25;
    private const int UnitsRowsPeriod = 3;
    private const int UnitsBodyRows = 19;
    private const int UnitsEnd = 0x80CB25;
    private const int UnitsEndRows = 2;
    private const int UnitsGlow = 0x8BB9FC;
    private const int UnitsShade = 0x8BBA80;
    private const int UnitHeight = 16;
    private const int UnitsShown = 11;
    // The table has 44 lines of light, and each step uses 16 of them.
    private const int MostGlowSteps = 44 - UnitHeight + 1;
    private const int GlowSteps = 0x8BB9A8;
    private const int GlowTicks = 0x8BB9B9;
    // The lines above the first unit and what they lose, which are in the code.
    private static readonly (int Lines, int Level)[] UnitsHeaderShade = [(24, 0), (26, 1), (5, 2)];

    private const int ItemsMap = 0xDD3DC0;
    private const int ItemsOrderMap = 0xDD3E96;
    private const int ItemsOrderRows = 11;
    private const int SkillsMap = 0xDD3CE4;
    private const int MenuPaper = 0xDD3F20;
    private const int ListRows = 28;
    private const int ListShade = 0x80D09B;

    private const int DataMap = 0xDD373A;
    private const int ArmyMap = 0xDD3851;
    private const int ArmyRows = 19;
    private const int ArmyTop = 9 * Tile;
    private const int DataShade = 0x80DE57;
    private const int Banners = 0xDD304B;
    private const int BannersSize = 0x800;
    private const int BannerPlaces = 0x80DFA7;
    private const int BannerCount = 14;
    private const int BannerColors = 0xDE01A0;

    private const int CastleTiles = 0xD80000;
    private const int CastleTilesSize = 0x4000;
    private const int CourtyardMap = 0xD77800;
    private const int CourtyardColors = 0x8C9800;
    private const int CourtyardEmblem = 0x9CDCEF;
    private const int EmblemSize = 0x180;
    private const int FirstEmblemTile = 0x200;
    private const int CommandsMap = 0xDA6500;
    private const int CommandsRows = 8;
    private const int CommandsTop = 20 * Tile;
    private const int CommandIconsRow = 1;
    // Going out, guarding, changing class, using a staff or dancing, and giving. Going to town is always possible.
    private static readonly int[] CommandIcons = [9, 13, 17, 21, 25];
    private const int IconTiles = 2;
    private const int PaletteBits = 0x1C00;

    private const int TownTiles = 0xD33EFA;
    private const int TownTilesSize = 0x2000;
    private const int FirstTownTile = 0x100;
    private const int TownMap = 0xD35B40;
    private const int TownColors = 0x8C9A00;
    private const int TownShade = 0x8A9CFE;

    private const int ShopFront = 0xD46691;
    private const int ShopBack = 0xD467EF;
    private const int ShopTilesSize = 0x1000;
    private const int DialogueFrames = 0xDE2CC0;
    private const int DialogueFramesSize = 0x800;
    // The portrait of the keeper goes there, and then an empty tile.
    private const int FirstPortraitTile = 0x200;
    private const int PortraitTiles = 0x41;
    private const int ShopShadeTop = 0x8AB23E;
    private const int FirstDrawingTile = 0x100;
    private const int DrawingTilesSize = 0x2000;
    private static readonly (string Name, int Tiles, int Drawing, int Map, int Colors)[] DrawnShops =
    [
        ("augury", 0xD269F9, 0xD24CA4, 0xD272B9, 0x8CDA00),
        // It opens for anyone, and then says whether that unit can change.
        ("class-change", 0xD240B0, 0xD22C0B, 0xD24914, 0x8CD000),
    ];

    private const int BytesBetweenChannels = 6;

    // The three that have the same map. The instructions that set how dark each one is say red, green and blue apart.
    private static readonly (string Name, int Tiles, int Colors, int Shade)[] Shops =
    [
        ("secondhand", 0xD27F1A, 0x8CD400, 0x8ABEC8),
        ("repair", 0xD2769C, 0x8CD200, 0x8ABEFB),
        ("depot", 0xD30F54, 0x8CD800, 0x8AF1E2),
    ];

    private const int SaveTiles = 0x9C8000;
    private const int SaveTilesSize = 0x4800;
    private const int SaveFrameTiles = 0x9CB90D;
    private const int SaveFrameTilesSize = 0x800;
    private const int SaveMap = 0x9CBBB7;
    private const int SaveColors = 0x9CBFA1;
    private const int SaveColorsSize = 0x200;
    private const int SaveTop = 4;
    private const int FirstSaveSprite = 0x200;
    private const int FirstSaveFrame = 0x100;
    private const int SaveTitle = 0x91E3C0;
    private const int SaveRow = 0x91E39B;
    private const int SaveConfirm = 0x91E3D6;
    private const int SwordFrames = 0x91E4F3;
    private const int SwordPictures = 4;
    private const int SwordOrder = 0x91E4B3;
    private const int SwordOrderLength = 64;

    private const int GameOverTiles = 0xC02B6B;
    private const int GameOverTilesSize = 0xDC0;
    private const int GameOverLetters = 0xC03455;
    private const int GameOverShadow = 0xC03558;
    private const int GameOverColors = 0x87C5C6;
    private const int GameOverColorCount = 64;
    private const int GameOverPlaces = 0x87C6DC;
    private const int MostGameOverPlaces = 64;

    // The pointing marks of the menus, the bag of who drops an item, and the order of the list of units.
    private const int MenuMarks = 0xDE44C0;
    private const int MenuMarksSize = 0x400;
    private const int Cursors = 0xDE40C0;
    private const int CursorsSize = 0x400;
    private const int FirstCursor = 0x80;
    private const int Items = 0xD84000;
    private const int CastleColors = 0x8C9D00;
    private const int ShopColors = 0x8C9700;
    private const int PlainColors = 0xDE0100;
    private const int DropColors = 0xDE0160;
    private const int GreenColors = 0xDE0180;

    private readonly Dictionary<string, Image> _images = [];
    private readonly List<ScreenPicture> _pictures = [];
    private readonly List<Screen> _screens = [];

    public ExtractedScreens Extract()
    {
        _images.Clear();
        _pictures.Clear();
        _screens.Clear();
        ReadSheet();
        var bloodlines = ReadBloodMarks();
        var glow = ReadUnits();
        ReadLists();
        ReadArmies();
        ReadCourtyard();
        ReadTown();
        ReadShops();
        ReadDrawnShops();
        var ticks = ReadSaving();
        var shadow = ReadGameOver();
        ReadMenuMarks();
        return new ExtractedScreens(
            new ScreenData([.. _screens], [.. _pictures], bloodlines, glow, ticks, shadow), new Dictionary<string, Image>(_images));
    }

    private void ReadSheet()
    {
        var sheet = FramesSheet(SheetColors).Add(0, Decompressor.Decompress(rom, BloodTiles, BloodTilesSize));
        AddPicture("sheet-header", sheet, Words(SheetHeader, SheetHeaderRows));
        AddPicture("sheet-body", sheet, Words(SheetBody, SheetBodyRows));
        AddPicture("blood-frame", sheet, Words(BloodFrame, BloodRows));
        AddPicture("blood-wheel", sheet, Words(BloodWheel, BloodRows));
        // The header does not move when the body does, and covers it.
        AddScreen("sheet", ReadBands(SheetShade), Shaded("sheet-body", SheetBodyTop), Shaded("sheet-header", 0));
        AddScreen("blood", ReadBands(BloodShade), Shaded("blood-frame", BloodFrameTop), Shaded("blood-wheel", BloodWheelTop), Shaded("sheet-header", 0) with { Lines = BloodHeaderLines });
    }

    private BloodMark[] ReadBloodMarks()
    {
        var sheet = new TileSheet().Add(FirstMark, rom.Bytes(Marks, MarksSize))
            .Color(CrestPalette, 0, Colors(CrestColors)).Color(GlintPalette, 0, Colors(GlintColors));
        AddStrip("blood-glint", [.. ReadFrames(Glints).Select(Draw)]);
        AddStrip("blood-glint-major", [.. ReadFrames(MajorGlints).Select(Draw)]);
        AddStrip("blood-glint-loptous", [.. ReadFrames(LoptousGlints).Select(Draw)]);

        // Each crest is outside the wheel, next to the glint of its bloodline: on the same side, and in the same order from top to bottom.
        var crests = InOrder(ReadSprites(Crests).Select(crest => crest with { X = crest.X + CrestsCenter.X, Y = crest.Y + CrestsCenter.Y }), crest => crest.X, crest => crest.Y);
        var places = Enumerable.Range(0, BloodlinesWithCrest)
            .Select(i => new ScreenPoint(rom.Word(GlintX + i * 2) + GlintOffset.X, rom.Word(GlintY + i * 2) + GlintOffset.Y)).ToArray();
        var ordered = InOrder(places, place => place.X, place => place.Y);
        if (crests.Length != BloodlinesWithCrest || crests.Count(crest => crest.X < CrestsCenter.X) != ordered.Count(place => place.X < CrestsCenter.X))
        {
            throw new RomException("The page of holy blood does not have a crest for each bloodline.");
        }

        var glint = OffsetOf(ReadFrames(Glints));
        var major = OffsetOf(ReadFrames(MajorGlints));
        var marks = new List<BloodMark>();
        var order = new List<Sprite>();
        for (var i = 0; i < BloodlinesWithCrest; i++)
        {
            var place = places[i];
            var crest = crests[Array.IndexOf(ordered, place)];
            order.Add(crest);
            marks.Add(new BloodMark(
                (HolyBloodline)i,
                new ScreenPoint(crest.X, crest.Y),
                new ScreenPoint(place.X + glint.X, place.Y + glint.Y),
                ReadTicks(GlintTicks + i * 2),
                ReadTicks(GlintPauses + i * 2),
                new ScreenPoint(place.X + major.X, place.Y + major.Y),
                ReadTicks(MajorGlintTicks + i * 2)));
        }

        AddStrip("blood-crests", [.. order.Select(crest => DrawSprites(sheet, [crest]))]);
        marks.Add(new BloodMark(HolyBloodline.Loptous, null, LoptousGlint, ReadTicks(LoptousGlintTicks), ReadTicks(LoptousGlintPause), null, null));
        return [.. marks];

        Image Draw(Sprite[] sprites) => DrawSprites(sheet, sprites);

        Sprite[][] ReadFrames(int address) =>
            [.. Enumerable.Range(0, GlintFrames).Select(i => ReadSprites(address & 0xFF0000 | rom.Word(address + i * 2)))];

        static ScreenPoint OffsetOf(Sprite[][] frames) =>
            frames.All(frame => frame.Length == 1) && frames.Select(frame => (frame[0].X, frame[0].Y)).Distinct().Count() == 1
                ? new ScreenPoint(frames[0][0].X, frames[0][0].Y)
                : throw new RomException("The glint of a bloodline changes of place.");

        static T[] InOrder<T>(IEnumerable<T> marks, Func<T, int> x, Func<T, int> y) =>
            [.. marks.OrderBy(mark => x(mark) < CrestsCenter.X ? 0 : 1).ThenBy(y)];
    }

    private RowGlow ReadUnits()
    {
        var body = Words(UnitsRows, UnitsRowsPeriod);
        int[] map =
        [
            .. Words(UnitsHeader, UnitsHeaderRows),
            .. Enumerable.Range(0, UnitsBodyRows * Columns).Select(i => body[i % body.Length]),
            .. Words(UnitsEnd, UnitsEndRows),
        ];
        AddPicture("units", FramesSheet(WindowColors), map);

        // Each unit has the instruction for the console, a color that does nothing, and the shade. The eleventh is only half visible.
        var bands = UnitsHeaderShade.Select(band => new ShadeBand(band.Lines, band.Level, band.Level, band.Level)).ToList();
        var left = ScreenData.Height - bands.Sum(band => band.Lines);
        for (var i = 0; i < UnitsShown; i++)
        {
            var shade = rom.Bytes(UnitsShade + i * 3, 3);
            if (shade[0] != 0x81 || shade[1] != 0)
            {
                throw new RomException($"The shade of row {i} of the list of units is unknown: ${shade[0]:X2} ${shade[1]:X2}.");
            }

            bands.Add(ReadBand(UnitHeight, left - i * UnitHeight, shade[2], UnitsShade + i * 3));
        }

        AddScreen("units", [.. bands], Shaded("units", 0));

        var steps = rom.Word(GlowSteps);
        if (steps is < 1 or > MostGlowSteps)
        {
            throw new RomException($"The light of the list of units has {steps} steps.");
        }

        return new RowGlow(UnitHeight, steps, ReadTicks(GlowTicks), [.. Enumerable.Range(0, UnitHeight + steps - 1).Select(i => ReadLight(UnitsGlow + i * 3))]);
    }

    /// <summary>Reads whether a line adds or takes, and how much of each channel. The two bytes that say it name all the channels.</summary>
    private LineLight ReadLight(int address)
    {
        var sign = rom.Byte(address) switch
        {
            0x01 => 1,
            0x81 => -1,
            var other => throw new RomException($"The light of a row at ${address:X6} does the unknown ${other:X2}."),
        };
        int?[] channels = [null, null, null];
        foreach (var part in rom.Bytes(address + 1, 2))
        {
            for (var channel = 0; channel < channels.Length; channel++)
            {
                channels[channel] = (part & 0x20 << channel) != 0 ? sign * (part & 0x1F) : channels[channel];
            }
        }

        return channels is [{ } red, { } green, { } blue]
            ? new LineLight(red, green, blue)
            : throw new RomException($"The light of a row at ${address:X6} does not say every channel.");
    }

    private void ReadLists()
    {
        var sheet = FramesSheet(WindowColors);
        var shade = ReadBands(ListShade);
        AddScreenPicture("menu-paper", sheet, Map(MenuPaper, WholeMap));
        AddScreenPicture("items", sheet, Map(ItemsMap, ListRows * Columns * TileSheet.BytesPerEntry));
        AddPicture("items-order", sheet, Map(ItemsOrderMap, ItemsOrderRows * Columns * TileSheet.BytesPerEntry));
        AddScreenPicture("skills", sheet, Map(SkillsMap, ListRows * Columns * TileSheet.BytesPerEntry));
        AddScreen("items", shade, Shaded("menu-paper", 0), Shaded("items", 0));
        AddScreen("items-order", shade, Shaded("menu-paper", 0), Shaded("items", 0), Shaded("items-order", 0));
        AddScreen("skills", shade, Shaded("menu-paper", 0), Shaded("skills", 0));
    }

    private void ReadArmies()
    {
        var sheet = FramesSheet(WindowColors);
        var shade = ReadBands(DataShade);
        AddScreenPicture("armies", sheet, Map(DataMap, ListRows * Columns * TileSheet.BytesPerEntry));
        AddPicture("army", sheet, Map(ArmyMap, ArmyRows * Columns * TileSheet.BytesPerEntry));
        AddScreen("armies", shade, Shaded("armies", 0));
        AddScreen("army", shade, Shaded("armies", 0), Shaded("army", ArmyTop));

        var banners = new TileSheet().Add(0, Decompressor.Decompress(rom, Banners, BannersSize)).Color(0, 0, Colors(BannerColors));
        AddStrip("banners", [.. Enumerable.Range(0, BannerCount).Select(i =>
        {
            var (tile, rest) = Math.DivRem(rom.Word(BannerPlaces + i * 2), TileGraphics.BytesPerTile);
            return rest == 0 && tile % 2 == 0
                ? banners.Draw(2, tile, tile + 1, tile + 16, tile + 17)
                : throw new RomException($"The banner {i} of the armies is in an unknown place.");
        })]);
    }

    private void ReadCourtyard()
    {
        var sheet = new TileSheet().Add(0, rom.Bytes(CastleTiles, CastleTilesSize))
            .Add(FirstEmblemTile, Decompressor.Decompress(rom, CourtyardEmblem, EmblemSize));
        AddColors(sheet, rom.Bytes(CourtyardColors, BackgroundColors * 2));
        AddScreenPicture("courtyard", sheet, Words(CourtyardMap, Columns));
        var commands = Words(CommandsMap, CommandsRows);
        AddPicture("courtyard-commands", sheet, commands);
        var disabled = commands.ToArray();
        foreach (var icon in CommandIcons)
        {
            foreach (var row in Enumerable.Range(CommandIconsRow, IconTiles))
            {
                foreach (var column in Enumerable.Range(icon, IconTiles))
                {
                    // A command that cannot be used takes the first palette.
                    disabled[row * Columns + column] &= ~PaletteBits;
                }
            }
        }

        AddPicture("courtyard-commands-off", sheet, disabled);
        AddScreen("courtyard", [], Plain("courtyard", 0));
        AddScreen("courtyard-commands", [], Plain("courtyard", 0), Plain("courtyard-commands", CommandsTop));
    }

    private void ReadTown()
    {
        var sheet = new TileSheet().Add(0, rom.Bytes(CastleTiles, CastleTilesSize / 2))
            .Add(FirstTownTile, Decompressor.Decompress(rom, TownTiles, TownTilesSize));
        AddColors(sheet, rom.Bytes(TownColors, BackgroundColors * 2));
        AddScreenPicture("town", sheet, Map(TownMap, WholeMap));
        AddScreen("town", ReadBands(TownShade), Shaded("town", 0));
    }

    private void ReadShops()
    {
        var front = Map(ShopFront, WholeMap);
        var back = Map(ShopBack, WholeMap);
        foreach (var (name, tiles, colors, shade) in Shops)
        {
            var sheet = ShopSheet(tiles, colors);
            AddScreenPicture($"{name}-back", sheet, back);
            AddScreenPicture($"{name}-front", sheet, front);
            int[] levels = [.. Enumerable.Range(0, 3).Select(channel => (int)rom.Byte(shade + channel * BytesBetweenChannels))];
            if (levels.Any(level => level > WindowShade.Darkest))
            {
                throw new RomException($"The shade of the screen {name} is unknown: {string.Join(", ", levels)}.");
            }

            // The console counts up to 127 lines at once.
            var top = rom.Byte(ShopShadeTop);
            if (top is 0 or >= 0x80)
            {
                throw new RomException($"The shade of the screen {name} starts in the unknown line {top}.");
            }

            AddScreen(
                name,
                [new ShadeBand(top, 0, 0, 0), new ShadeBand(ScreenData.Height - top, levels[0], levels[1], levels[2])],
                Shaded($"{name}-back", 0),
                Plain($"{name}-front", 0));
        }
    }

    /// <summary>The augury and the class change have a drawing of their own in front, with tiles that the other shops do not have.</summary>
    private void ReadDrawnShops()
    {
        foreach (var (name, tiles, drawing, map, colors) in DrawnShops)
        {
            var sheet = ShopSheet(tiles, colors).Add(FirstDrawingTile, Decompressor.Decompress(rom, drawing, DrawingTilesSize));
            var back = sheet.Draw(Columns, Map(ShopBack, WholeMap)[..(VisibleRows * Columns)]);
            // The background has two pixels without color, where the console shows the first one of the list.
            var behind = new Image(back.Width, back.Height);
            for (var i = 0; i < back.Width * back.Height; i++)
            {
                behind[i % back.Width, i / back.Width] = TileGraphics.ReadColor(rom.Bytes(colors, 2));
            }

            Paste(back, behind, 0, 0);
            AddPicture($"{name}-back", behind);
            AddScreenPicture($"{name}-front", sheet, Map(map, WholeMap));
            AddScreen(name, [], Plain($"{name}-back", 0), Plain($"{name}-front", 0));
        }
    }

    private TileSheet ShopSheet(int tiles, int colors)
    {
        var sheet = new TileSheet().Add(0, Decompressor.Decompress(rom, tiles, ShopTilesSize))
            .Add(FirstFrame, rom.Bytes(DialogueFrames, DialogueFramesSize))
            .Add(FirstPortraitTile, new byte[PortraitTiles * TileGraphics.BytesPerTile]);
        AddColors(sheet, rom.Bytes(colors, BackgroundColors * 2));
        return sheet;
    }

    private int[] ReadSaving()
    {
        var tiles = Decompressor.Decompress(rom, SaveTiles, SaveTilesSize);
        var colors = Decompressor.Decompress(rom, SaveColors, SaveColorsSize);
        var screen = new TileSheet().Add(0, tiles);
        AddColors(screen, colors.AsSpan(0, SaveColorsSize / 2));
        var map = Map(SaveMap, WholeMap);
        AddScreenPicture("save", screen, map[(SaveTop * Columns)..]);
        AddScreen("save", [], Plain("save", 0));

        // The sprites count their tiles from the ones that follow those of the screen.
        var sprites = new TileSheet().Add(0, tiles.AsSpan(FirstSaveSprite * TileGraphics.BytesPerTile))
            .Add(FirstSaveFrame, Decompressor.Decompress(rom, SaveFrameTiles, SaveFrameTilesSize));
        AddColors(sprites, colors.AsSpan(SaveColorsSize / 2));
        const int plain = 1;
        const int auto = 2;
        AddFrame("save-title", SaveTitle, plain);
        AddFrame("save-row", SaveRow, plain);
        // The one where the original saves by itself.
        AddFrame("save-row-auto", SaveRow, auto);
        AddFrame("save-confirm", SaveConfirm, plain);

        AddStrip("save-sword", [.. Enumerable.Range(0, SwordPictures).Select(i => DrawSprites(
            sprites, ReadSprites(SwordFrames & 0xFF0000 | rom.Word(SwordFrames + i * 2), small: 16)))]);

        // Which picture goes in each frame: all of the first, then all of the second, and so on.
        var order = rom.Bytes(SwordOrder, SwordOrderLength).ToArray();
        return order.SequenceEqual(order.Order()) && order.Distinct().SequenceEqual(Enumerable.Range(0, SwordPictures).Select(i => (byte)i))
            ? [.. order.GroupBy(picture => picture).Select(group => group.Count())]
            : throw new RomException("The sword of the screen of saving moves in an unknown way.");

        void AddFrame(string name, int address, int palette) => AddPicture(
            name, DrawSprites(sprites, [.. ReadSprites(address, small: 16, large: 32).Select(sprite => sprite with { Entry = sprite.Entry | palette << 10 })]));
    }

    private ScreenPoint[] ReadGameOver()
    {
        var sheet = new TileSheet().Add(0, Decompressor.Decompress(rom, GameOverTiles, GameOverTilesSize));
        AddColors(sheet, rom.Bytes(GameOverColors, GameOverColorCount * 2));
        AddScreenPicture("game-over-letters", sheet, Map(GameOverLetters, WholeMap));
        AddScreenPicture("game-over-shadow", sheet, Map(GameOverShadow, WholeMap));
        AddScreen("game-over", [], Plain("game-over-shadow", 0), Plain("game-over-letters", 0));

        // How much the screen moves over the shadow, so it goes the other way. It ends with 0.
        var places = new List<ScreenPoint>();
        for (var address = GameOverPlaces; rom.Word(address) != 0; address += 2)
        {
            places.Add(new ScreenPoint(-(sbyte)rom.Byte(address), -(sbyte)rom.Byte(address + 1)));
            if (places.Count > MostGameOverPlaces || places[^1] is not { X: > 0 and < Tile, Y: > 0 and < 2 * Tile })
            {
                throw new RomException($"The shadow of the end of the game moves to an unknown place at ${address:X6}.");
            }
        }

        return places.Count > 0 ? [.. places] : throw new RomException("The shadow of the end of the game does not move.");
    }

    private void ReadMenuMarks()
    {
        const int plain = 0;
        const int drop = 1;
        const int green = 2;
        const int castle = 3;
        const int shop = 4;
        var sheet = new TileSheet().Add(0, rom.Bytes(MenuMarks, MenuMarksSize))
            .Add(FirstCursor, rom.Bytes(Cursors, CursorsSize))
            .Color(plain, 0, Colors(PlainColors)).Color(drop, 0, Colors(DropColors)).Color(green, 0, Colors(GreenColors))
            .Color(castle, 0, Colors(CastleColors)).Color(shop, 0, Colors(ShopColors));
        // Which type of weapon wins over which, more to one side, more below, and the stars of who leads.
        AddMark("mark-advantage", 0x00, 2, 2, plain);
        AddMark("mark-more-left", 0x0A, 2, 2, plain);
        AddMark("mark-more-down", 0x0C, 2, 2, plain);
        AddMark("mark-star", 0x0E, 2, 2, plain);
        AddMark("mark-drop", 0x07, 2, 2, drop);
        AddMark("mark-order", 0x09, 1, 2, green);
        // The hand and the arrow of the icons, and the cursor of the map, with the colors or the look that they only have here.
        AddMark("mark-hand", FirstCursor + 0x02, 2, 2, plain);
        AddMark("mark-hand-shop", FirstCursor + 0x02, 2, 2, shop);
        AddMark("mark-target", FirstCursor + 0x06, 2, 2, castle);
        AddStrip("mark-next-shop", [.. new[] { 0x0A, 0x08 }.Select(tile => DrawMark(FirstCursor + tile, 2, 2, shop))]);
        ReadItems();

        void AddMark(string name, int tile, int columns, int rows, int palette) => AddPicture(name, DrawMark(tile, columns, rows, palette), canRepeat: false);

        Image DrawMark(int tile, int columns, int rows, int palette) =>
            sheet.Draw(columns, [.. from row in Enumerable.Range(0, rows) from column in Enumerable.Range(0, columns) select tile + row * 16 + column | palette << 10]);
    }

    /// <summary>Reads the icons of the items with the colors that they have in the sheet and in the list of units. They go where those of the icons do.</summary>
    private void ReadItems()
    {
        const int columns = 16;
        const int rows = 32;
        var sheet = new TileSheet().Add(0, rom.Bytes(Items, columns * rows * TileGraphics.BytesPerTile)).Color(0, 0, Colors(DropColors));
        AddPicture("items-in-sheet", sheet.Draw(columns, [.. Enumerable.Range(0, columns * rows)]), canRepeat: false);
    }

    private int ReadTicks(int address)
    {
        const int most = 255;
        var ticks = rom.Word(address);
        return ticks is > 0 and <= most ? ticks : throw new RomException($"What moves in a screen has the unknown time {ticks} at ${address:X6}.");
    }

    /// <summary>Reads lines and levels in turns, until 0 lines or the end of the screen.</summary>
    private ShadeBand[] ReadBands(int address)
    {
        var bands = new List<ShadeBand>();
        for (var left = ScreenData.Height; left > 0; address += 2)
        {
            var lines = rom.Byte(address);
            if (lines == 0 && bands.Count > 0)
            {
                // The last one stays until the end.
                bands[^1] = bands[^1] with { Lines = bands[^1].Lines + left };
                break;
            }

            bands.Add(ReadBand(lines, left, rom.Byte(address + 1), address));
            left -= lines;
        }

        return [.. bands];
    }

    /// <param name="left">How many lines of the screen are left. The band can have more.</param>
    private static ShadeBand ReadBand(int lines, int left, byte level, int address)
    {
        // The upper bits say red, green and blue.
        const int channels = 0xE0;
        var amount = level & 0x1F;
        return lines is > 0 and < 0x80 && (level & channels) == channels
            ? new ShadeBand(Math.Min(lines, left), amount, amount, amount)
            : throw new RomException($"The shade at ${address:X6} has the unknown band {lines}, ${level:X2}.");
    }

    private Sprite[] ReadSprites(int address, int small = 8, int large = 16)
    {
        const int most = 32;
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
    private static Image DrawSprites(TileSheet sheet, Sprite[] sprites)
    {
        var (left, top) = (sprites.Min(sprite => sprite.X), sprites.Min(sprite => sprite.Y));
        var whole = new Image(sprites.Max(sprite => sprite.X + sprite.Size) - left, sprites.Max(sprite => sprite.Y + sprite.Size) - top);
        foreach (var sprite in sprites.Reverse())
        {
            if ((sprite.Entry & 0xC000) != 0)
            {
                throw new RomException("A sprite of a screen is turned.");
            }

            var tiles = sprite.Size / Tile;
            var image = sheet.Draw(tiles, [.. Enumerable.Range(0, tiles * tiles).Select(i => sprite.Entry + i / tiles * 16 + i % tiles)]);
            Paste(image, whole, sprite.X - left, sprite.Y - top);
        }

        return whole;
    }

    private static void Paste(Image image, Image onto, int left, int top)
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

    private TileSheet FramesSheet(int colors)
    {
        var sheet = new TileSheet().Add(FirstFrame, rom.Bytes(Frames, FramesSize));
        AddColors(sheet, rom.Bytes(colors, BackgroundColors * 2));
        return sheet;
    }

    private static void AddColors(TileSheet sheet, ReadOnlySpan<byte> colors)
    {
        for (var palette = 0; palette * TileGraphics.BytesPerPalette < colors.Length; palette++)
        {
            sheet.Color(palette, 0, colors.Slice(palette * TileGraphics.BytesPerPalette, TileGraphics.BytesPerPalette));
        }
    }

    private ReadOnlySpan<byte> Colors(int address) => rom.Bytes(address, TileGraphics.BytesPerPalette);

    private int[] Words(int address, int rows) =>
        TileSheet.Entries(rom.Bytes(address, rows * Columns * TileSheet.BytesPerEntry), Columns, 0, 0, Columns, rows);

    /// <param name="size">In bytes.</param>
    private int[] Map(int address, int size)
    {
        var map = Decompressor.Decompress(rom, address, size);
        return TileSheet.Entries(map, Columns, 0, 0, Columns, size / TileSheet.BytesPerEntry / Columns);
    }

    /// <summary>Adds a picture that fills the screen. Below it, the map has rows that do not show.</summary>
    private void AddScreenPicture(string name, TileSheet sheet, int[] map) =>
        AddPicture(name, sheet, map[..(VisibleRows * Columns)]);

    private void AddPicture(string name, TileSheet sheet, int[] map) => AddPicture(name, sheet.Draw(Columns, map));

    private void AddPicture(string name, Image image, bool canRepeat = true)
    {
        _images.Add(name, image);
        _pictures.Add(new ScreenPicture(
            name,
            canRepeat ? RepeatsOf(image.Width, (one, other) => Enumerable.Range(0, image.Height).All(y => image[one, y] == image[other, y])) : [],
            canRepeat ? RepeatsOf(image.Height, (one, other) => Enumerable.Range(0, image.Width).All(x => image[x, one] == image[x, other])) : []));
    }

    /// <summary>Adds pictures of the same size in a row.</summary>
    private void AddStrip(string name, Image[] images)
    {
        var strip = new Image(images.Sum(image => image.Width), images[0].Height);
        for (var i = 0; i < images.Length; i++)
        {
            if ((images[i].Width, images[i].Height) != (images[0].Width, images[0].Height))
            {
                throw new RomException($"The pictures of {name} do not have the same size.");
            }

            Paste(images[i], strip, i * images[0].Width, 0);
        }

        AddPicture(name, strip, canRepeat: false);
    }

    /// <summary>
    /// Finds the parts that can be drawn twice in a row: those whose first tile is the same as the one that follows them. It takes the
    /// shortest that starts in each tile.
    /// </summary>
    private static RepeatedPart[] RepeatsOf(int length, Func<int, int, bool> areEqual)
    {
        var parts = new List<RepeatedPart>();
        for (var start = 0; start + 2 * Tile <= length; start += Tile)
        {
            var size = Tile;
            while (size <= length / 2 && start + size + Tile <= length && !Enumerable.Range(start, Tile).All(line => areEqual(line, line + size)))
            {
                size += Tile;
            }

            if (size > length / 2 || start + size + Tile > length)
            {
                continue;
            }

            if (parts.Count > 0 && parts[^1].Last == start - Tile && parts[^1].Size == size)
            {
                parts[^1] = parts[^1] with { Last = start };
            }
            else
            {
                parts.Add(new RepeatedPart(start, start, size));
            }
        }

        return [.. parts];
    }

    private void AddScreen(string name, ShadeBand[] shade, params ScreenLayer[] layers) => _screens.Add(new Screen(name, layers, shade));

    private static ScreenLayer Shaded(string picture, int y) => new(picture, 0, y, IsShaded: true);

    private static ScreenLayer Plain(string picture, int y) => new(picture, 0, y, IsShaded: false);

    /// <param name="Entry">The tile, palette and flips, as a map has them.</param>
    private sealed record Sprite(int X, int Y, int Size, int Entry);
}
