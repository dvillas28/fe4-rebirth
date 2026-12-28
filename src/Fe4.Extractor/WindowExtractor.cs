using System.Buffers.Binary;
using Fe4.Core.Data;

namespace Fe4.Extractor;

/// <param name="Pictures">By the name of their file, without the extension.</param>
public sealed record ExtractedWindows(WindowData Data, IReadOnlyDictionary<(string Name, string Color), Image> Pictures)
{
    public void Save(string folder)
    {
        Data.Save(folder);
        foreach (var ((name, color), image) in Pictures)
        {
            PngWriter.Write(image, WindowData.PictureFile(folder, name, color));
        }
    }
}

/// <summary>
/// Reads the borders, backgrounds and colors of the windows over the map, in conversations, in fights and in the options.
/// The English ROM has the same ones.
/// </summary>
public sealed class WindowExtractor(Rom rom)
{
    private const int BytesPerColor = 2;
    private const int Corner = 2;
    private const int Margin = Corner * TileGraphics.Size;

    // The frames of the windows, and where the console has their graphics.
    private const int Frames = 0xDD72B0;
    private const int FramesSize = 0xC00;
    private const int FirstFrame = 0x300;
    private const int FightFrames = 0x80B0A0; // The address of the packed graphics.
    private const int FirstFightFrame = 0x340;
    private const int MenuFrames = 0x80B089;
    private const int FirstMenuFrame = 0x360;
    private const int PackedFramesSize = 0x400;
    private const int DialogueFrames = 0xDE2CC0;
    private const int DialogueFramesSize = 0x800;

    // Each window has 20 tiles for the border and a pattern for the inside, which starts with its size.
    private const int BorderTiles = 20;
    private static readonly (int Fill, int Border) MenuFrame = (0x858A1B, 0x858A47);
    private static readonly (int Fill, int Border) SideFrame = (0x858A95, 0x858AAF);
    private static readonly (int Fill, int Border) CommandFrame = (0x858AFD, 0x858B29);
    private static readonly (int Fill, int Border) FightFrame = (0x858BD3, 0x858C26);
    private static readonly (int Fill, int Border) ExperienceFrame = (0x858C85, 0x858CAB);

    // The windows of the terrain and of the unit are whole.
    private const int TerrainFrame = 0x85C3C5;
    private const int UnitFrame = 0x85C7BF;
    private const int MapWindowColumns = 9;
    private const int MapWindowRows = 5;
    private const int UnitTail = 0x2362;

    // The names of the two in a fight are on a tab of nine tiles.
    private const int FightSize = 0x85CCF7;
    private const int FightTabTop = 0x858BF9;
    private const int FightTabBottom = 0x858C03;
    private const int TabColumns = 9;
    private const int FirstTabTile = 0x2340;

    private const int DialogueMap = 0x858000;
    private const int UpperConversation = 0xDA6800;
    private const int LowerConversation = 0xDA6D00;
    private const int ScreenColumns = 32;
    private const int DialogueColumns = 30;
    private const int DialogueRows = 8;
    private const int DialoguePattern = 4;
    private const int TailUp = 0x328;
    private const int TailDown = 0x32A;
    private const int GraphicsPerRow = 16;

    // The fight that fills the screen. Its list has the packed graphics and maps, with six bytes for each.
    private const int SceneParts = 0x97B5D1;
    private const int ScenePartSize = 6;
    private const int SceneMap = 0xE03A1D;
    private const int SceneMapRows = 15;
    private const int LevelMapRows = 20;
    private const int MessageMapRows = 10;
    private const int NoTile = 0xFF;
    private const int FirstEmblemSlot = 0x80;
    private const int EmblemSlots = 0x1C;

    // Both tables also have the lines that go below the windows.
    private const int SceneShade = 0x98ABFC;
    private const int SceneShadeLines = 80;
    private const int SceneExperienceShade = 0x98AC4C;
    private const int SceneExperienceLines = 32;

    private const int PhaseFill = 0x85ACC2;
    private const int PhaseColors = 0x85B0BF;
    private const int PhaseTextColors = 0x85B127;

    private const int EmblemCount = 14;
    private const int EmblemColumns = 3;
    private const int EmblemRows = 4;
    private const int Emblems = 0x998D84;
    private const int EmblemPalettes = 0x9CEAEE;
    private const int EmblemColorsInMemory = 0x7E8B9A; // From the second one: the first is the black of the windows.
    private const int FirstEmblemColor = 8;
    private const int EmblemColors = 8;
    private const int BelhallaFight = 8;

    private const int OptionsMap = 0x80E743;
    private const int OptionsRows = 28;
    private const int OptionsShade = 0x80E98E;

    private const int WindowColors = 0xDE0000;
    private const int PaletteCount = 8;
    // These are in the instructions that set them, one every six bytes.
    private const int UnitTextColors = 0x80B0A4;
    private const int FirstUnitTextColor = 4;
    private const int InstructionSize = 6;
    private const int UnitColors = 0x85C9B7;
    private const int SideColors = 0x85C51B;
    private const int FirstSideColor = 8;
    private const int DialogueColors = 0xDE6200;
    private const int NumberColors = 0x859B42;
    private const int MessageColors = 0xE000DA;
    private const int ExperienceColors = 0x85D626;
    private const int MapFightColors = 0x85D606; // From the second one: the first is never shown.
    private const int FirstExperienceTextColor = 5;
    private const int FirstGaugeColor = 8;

    // Eight colors for the window of each army, and three for its numbers.
    private const int FightColorCount = 9;
    private const int FightColors = 0x85D6B2;
    private const int FightTextColors = 0x85D7A0;
    private const int ColorsPerFight = 8;

    private const int Gauge = 0x85D66E;
    private const int GaugeSize = 1440;
    private const int GaugeStart = 0x85DA77;
    private const int GaugeStartSteps = 6;
    private const int GaugeMiddle = 0x85DAB2;
    private const int GaugeMiddleSteps = 8;
    private const int GaugeEnd = 0x85DACB;
    private const int GaugeEndSteps = 6;
    // The map lends the colors of a gauge that goes down: the last ones of its first palette.
    private const int FirstFallingColor = 12;

    private static readonly Allegiance[] Sides = Enum.GetValues<Allegiance>();

    private readonly Dictionary<(string Name, string Color), Image> _images = [];
    private readonly List<WindowPicture> _pictures = [];

    public ExtractedWindows Extract()
    {
        _images.Clear();
        _pictures.Clear();
        ReadMenus();
        ReadUnitWindow();
        ReadDialogue();
        ReadMapFight();
        ReadFightScene();
        ReadPhase();
        ReadEmblems();
        ReadOptions();
        return new ExtractedWindows(
            new WindowData([.. _pictures], ReadShades(), ReadTexts(), ReadArmies()), new Dictionary<(string, string), Image>(_images));
    }

    private void ReadMenus()
    {
        if (!rom.Bytes(MenuFrame.Border, BorderTiles * TileSheet.BytesPerEntry).SequenceEqual(rom.Bytes(CommandFrame.Border, BorderTiles * TileSheet.BytesPerEntry))
            || !ReadFill(MenuFrame.Fill).Tiles.SequenceEqual(ReadFill(CommandFrame.Fill).Tiles))
        {
            throw new RomException("The menus of commands do not have the frame of the other menus.");
        }

        var menu = NinePatch(MenuFrame);
        var side = NinePatch(SideFrame);
        // The window of the terrain has the same border, and its own pattern inside.
        var (columns, rows) = (MapWindowColumns - Corner, MapWindowRows - Corner);
        var terrain = NinePatch(
            Words(MenuFrame.Border, BorderTiles),
            (columns, rows, [.. Enumerable.Range(0, columns * rows).Select(i => rom.Word(
                // The pattern of the others starts in the second column and the first row, which the border hides.
                TerrainFrame + (((i / columns + rows - 1) % rows + 1) * MapWindowColumns + i % columns + 1) * TileSheet.BytesPerEntry))]));
        AddMenu(WindowData.Plain, sheet => sheet);
        foreach (var relation in Sides)
        {
            AddMenu(
                NameOf(relation),
                sheet => sheet.Color(0, FirstSideColor, Colors(SideColors + (int)relation * FirstSideColor * BytesPerColor, FirstSideColor)));
        }

        Describe("menu", Margin);
        Describe("terrain", Margin);
        _images[("menu-side", WindowData.Plain)] = MenuSheet().Draw(side.Columns, side.Entries);
        Describe("menu-side", Margin);

        void AddMenu(string color, Func<TileSheet, TileSheet> paint)
        {
            var sheet = paint(MenuSheet());
            _images[("menu", color)] = sheet.Draw(menu.Columns, menu.Entries);
            _images[("terrain", color)] = sheet.Draw(terrain.Columns, terrain.Entries);
        }
    }

    private void ReadUnitWindow()
    {
        var whole = Words(UnitFrame, MapWindowColumns * MapWindowRows);
        // The corners, and one tile of what is between them.
        int[] columns = [0, 1, 2, MapWindowColumns - 2, MapWindowColumns - 1];
        for (var i = 0; i < whole.Length; i++)
        {
            var (row, column) = (i / MapWindowColumns, i % MapWindowColumns);
            var source = column < Corner || column >= MapWindowColumns - Corner ? column : Corner;
            if (whole[i] != whole[row * MapWindowColumns + source])
            {
                throw new RomException($"The window of the unit has an unknown tile in row {row} and column {column}.");
            }
        }

        foreach (var side in Sides)
        {
            var sheet = MenuSheet().Color(0, FirstUnitTextColor, Colors(UnitColors + (int)side * BytesPerColor, 1));
            _images[("unit", NameOf(side))] = sheet.Draw(
                columns.Length, [.. from row in Enumerable.Range(0, MapWindowRows) from column in columns select whole[row * MapWindowColumns + column]]);
            _images[("unit-tail", NameOf(side))] = sheet.Draw(1, UnitTail);
        }

        Describe("unit", Margin);
        Describe("unit-tail");
    }

    private void ReadDialogue()
    {
        var box = ReadDialogueBox(DialogueMap, top: 1, first: FirstFrame);
        if (!box.SequenceEqual(ReadDialogueBox(UpperConversation, top: 1, first: 0))
            || !box.SequenceEqual(ReadDialogueBox(LowerConversation, top: 0, first: 0)))
        {
            throw new RomException("The windows of the conversations are not those of the dialogue over the map.");
        }

        var sheet = new TileSheet().Add(FirstFrame, rom.Bytes(DialogueFrames, DialogueFramesSize))
            .Color(0, 0, Colors(DialogueColors, TileGraphics.ColorsPerPalette));
        AddPlain("dialogue", sheet.Draw(DialoguePattern + 2 * Corner, box), Margin);
        // The one below points up, and the one above points down.
        AddPlain("dialogue-tail-up", sheet.Draw(Corner, Square(TailUp)));
        AddPlain("dialogue-tail-down", sheet.Draw(Corner, Square(TailDown)));
    }

    /// <summary>Returns the corners and one repetition of what is between them.</summary>
    private int[] ReadDialogueBox(int address, int top, int first)
    {
        var map = rom.Bytes(address, ScreenColumns * (top + DialogueRows) * TileSheet.BytesPerEntry);
        var whole = TileSheet.Entries(map, ScreenColumns, left: 1, top, DialogueColumns, DialogueRows);
        var box = new List<int>();
        for (var i = 0; i < whole.Length; i++)
        {
            var (row, column) = (i / DialogueColumns, i % DialogueColumns);
            if (column is < Corner + DialoguePattern or >= DialogueColumns - Corner)
            {
                box.Add(whole[i] + first);
            }
            else if (whole[i] != whole[i - DialoguePattern])
            {
                throw new RomException($"The dialogue window at ${address:X6} does not repeat its pattern in row {row} and column {column}.");
            }
        }

        return [.. box];
    }

    private void ReadMapFight()
    {
        var (columns, rows) = (rom.Byte(FightSize), rom.Byte(FightSize + 1));
        if (columns != TabColumns + Corner + 1 || rows != 2 * Corner)
        {
            throw new RomException($"The windows of a fight on the map have the unknown size {columns}x{rows}.");
        }

        var border = Words(FightFrame.Border, BorderTiles);
        var fill = ReadFill(FightFrame.Fill);
        var inside = Enumerable.Range(1, columns - 2 * Corner).Select(i => fill.Tiles[2 * fill.Columns + (i < fill.Columns - 1 ? i : (i + 1) % fill.Columns)]);
        int[] fight =
        [
            border[0], .. Tab(FightTabTop), .. border[3..5],
            border[5], .. Tab(FightTabBottom), .. border[7..9],
            .. border[11..13], .. inside, .. border[13..15],
            .. border[15..17], .. Enumerable.Repeat(border[17], columns - 2 * Corner), .. border[18..],
        ];
        for (var color = 0; color < FightColorCount; color++)
        {
            _images[("fight", $"{color}")] = FightSheet().Color(0, 1, FightPalette(color)).Draw(columns, fight);
        }

        Describe("fight");
        var experience = NinePatch(ExperienceFrame);
        AddPlain("experience", FightSheet().Color(0, 1, Colors(ExperienceColors, ColorsPerFight)).Draw(experience.Columns, experience.Entries), Margin);

        var gauge = new TileSheet().Add(0, Deepen(Decompressor.Decompress(rom, rom.Pointer(Gauge), GaugeSize)));
        foreach (var (color, address) in new[] { (WindowData.Plain, MapFightColors + FirstGaugeColor * BytesPerColor), ("falling", new MapExtractor(rom).PalettesAddress(chapter: 0) + (FirstFallingColor + 1) * BytesPerColor) })
        {
            gauge.Color(0, 1, Colors(address, 3));
            _images[("gauge-empty", color)] = gauge.Draw(3, rom.Byte(GaugeStart), rom.Byte(GaugeMiddle), rom.Byte(GaugeEnd));
            _images[("gauge-full", color)] = gauge.Draw(
                3, rom.Byte(GaugeStart + GaugeStartSteps), rom.Byte(GaugeMiddle + GaugeMiddleSteps), rom.Byte(GaugeEnd + GaugeEndSteps));
        }

        Describe("gauge-empty");
        Describe("gauge-full");

        int[] Tab(int address) =>
            [.. rom.Bytes(address, TabColumns).ToArray().Select(tile => tile != 0 ? FirstTabTile + tile : throw new RomException("The tab of a fight is too short."))];

        TileSheet FightSheet() => new TileSheet().Add(FirstFightFrame, Decompressor.Decompress(rom, rom.Pointer(FightFrames), PackedFramesSize));
    }

    private void ReadFightScene()
    {
        var map = Decompressor.Decompress(rom, SceneMap, ScreenColumns * SceneMapRows * TileSheet.BytesPerEntry);
        var level = ScenePart(2, ScreenColumns * LevelMapRows * TileSheet.BytesPerEntry);
        var sheet = new TileSheet().Add(0xE0, ScenePart(7, 0x400));
        var levelSheet = new TileSheet().Add(0x20, ScenePart(0, 0x800)).Add(0xC0, ScenePart(1, 0x300)).Add(0xE0, ScenePart(7, 0x400));
        // The emblem goes there afterwards.
        sheet.Add(FirstEmblemSlot, new byte[EmblemSlots * TileGraphics.BytesPerTile]);
        for (var color = 0; color < FightColorCount; color++)
        {
            foreach (var palette in new[] { 6, 7 })
            {
                sheet.Color(palette, 1, FightPalette(color));
                levelSheet.Color(palette, 1, FightPalette(color));
            }

            Add("scene-left", sheet, map, left: 1, top: 0, columns: 15, rows: 10, color);
            Add("scene-right", sheet, map, left: 16, top: 0, columns: 15, rows: 10, color);
            Add("scene-experience", sheet, map, left: 1, top: 10, columns: 31, rows: 4, color);
            Add("scene-level", levelSheet, level, left: 1, top: 0, columns: 30, rows: 10, color);
        }

        Describe("scene-left");
        Describe("scene-right");
        Describe("scene-experience");
        Describe("scene-level");

        var message = new TileSheet().Add(0xE0, ScenePart(4, 0x200)).Add(NoTile, new byte[TileGraphics.BytesPerTile]).Color(0, 1, Colors(MessageColors, TileGraphics.ColorsPerPalette - 1));
        AddPlain("scene-message", message.Draw(23, TileSheet.Entries(
            ScenePart(5, ScreenColumns * MessageMapRows * TileSheet.BytesPerEntry), ScreenColumns, left: 8, top: 1, columns: 23, rows: 8)));

        void Add(string name, TileSheet tiles, byte[] entries, int left, int top, int columns, int rows, int color) =>
            _images[(name, $"{color}")] = tiles.Draw(columns, TileSheet.Entries(entries, ScreenColumns, left, top, columns, rows));

        byte[] ScenePart(int number, int size) => Decompressor.Decompress(rom, rom.Pointer(SceneParts + number * ScenePartSize), size);
    }

    private void ReadPhase()
    {
        var fill = ReadFill(PhaseFill);
        foreach (var side in Sides)
        {
            var colors = PhaseColors & 0xFF0000 | rom.Word(PhaseColors + (int)side * 2);
            _images[("phase", NameOf(side))] = new TileSheet().Add(FirstFrame, rom.Bytes(Frames, FramesSize))
                .Color(0, FirstSideColor, Colors(colors, FirstSideColor))
                .Draw(fill.Columns, fill.Tiles);
        }

        Describe("phase");
    }

    private void ReadEmblems()
    {
        var palettes = Decompressor.Decompress(rom, EmblemPalettes, 16 * TileGraphics.BytesPerPalette);
        for (var number = 0; number < EmblemCount; number++)
        {
            var emblem = Emblems + number * 6;
            var colors = rom.Pointer(emblem + 3) - EmblemColorsInMemory;
            if (colors != number * TileGraphics.BytesPerPalette)
            {
                throw new RomException($"The colors of the emblem {number} are in an unknown place.");
            }

            _images[("emblem", $"{number}")] = new TileSheet()
                .Add(0, Decompressor.Decompress(rom, rom.Pointer(emblem), EmblemColumns * EmblemRows * TileGraphics.BytesPerTile))
                // One pixel of the emblem of Belhalla has the gold of the edge of the window.
                .Color(0, 1, FightPalette(BelhallaFight)[..BytesPerColor])
                .Color(0, FirstEmblemColor, palettes.AsSpan(colors + FirstEmblemColor * BytesPerColor, EmblemColors * BytesPerColor))
                .Draw(EmblemColumns, [.. Enumerable.Range(0, EmblemColumns * EmblemRows)]);
        }

        Describe("emblem");
    }

    private void ReadOptions()
    {
        var sheet = new TileSheet().Add(FirstFrame, rom.Bytes(Frames, FramesSize));
        for (var palette = 0; palette < PaletteCount; palette++)
        {
            sheet.Color(palette, 0, Colors(WindowColors + palette * TileGraphics.BytesPerPalette, TileGraphics.ColorsPerPalette));
        }

        var map = Decompressor.Decompress(rom, rom.Pointer(OptionsMap), ScreenColumns * OptionsRows * TileSheet.BytesPerEntry);
        AddPlain("options", sheet.Draw(ScreenColumns, TileSheet.Entries(map, ScreenColumns, 0, 0, ScreenColumns, OptionsRows)));
    }

    /// <summary>The steps and heights of these shades are part of the original's code, not of its tables.</summary>
    private WindowShade[] ReadShades()
    {
        var options = new List<int>();
        for (var address = OptionsShade; rom.Byte(address) != 0; address += 2)
        {
            options.AddRange(Enumerable.Repeat(Level(rom.Byte(address + 1)), rom.Byte(address)));
        }

        var scene = Levels(SceneShade, SceneShadeLines);
        return options.Count == OptionsRows * TileGraphics.Size
            ? [
                new("castle-name", Shade(lines: 32, steps: 15)),
                // It starts one line above the window, and is longer than it.
                new("fight", Shade(lines: 48, steps: 20)[1..33]),
                // This is the one of the healing when a turn starts. The experience asks for 32 lines in 14 steps, and its first 24 are the same.
                new("experience", Shade(lines: 24, steps: 10)),
                // What a fight on the map leaves: an item, gold or a broken weapon, in the window of the experience.
                new("fight-notice", Shade(lines: 32, steps: 16)),
                new("options", [.. options]),
                new("scene-status", scene),
                // The original starts it one line before the window, and the last value stays.
                new("scene-level", [.. scene[1..], scene[^1]]),
                new("scene-experience", Levels(SceneExperienceShade, SceneExperienceLines)),
            ]
            : throw new RomException($"The shade of the options has {options.Count} lines instead of {OptionsRows * TileGraphics.Size}.");
    }

    /// <summary>Goes one level darker in each step. What is left of the division makes some of them a line longer.</summary>
    private static int[] Shade(int lines, int steps)
    {
        const int longer = 10;
        var (height, rest) = Math.DivRem(lines, steps);
        var levels = new List<int>();
        for (var (step, owed) = (0, 0); step < steps; step++)
        {
            owed += rest;
            var isLonger = owed >= longer;
            owed -= isLonger ? longer : 0;
            levels.AddRange(Enumerable.Repeat(step, height + (isLonger ? 1 : 0)));
        }

        // What the steps do not cover is not darkened.
        return [.. levels.Concat(Enumerable.Repeat(0, lines)).Take(lines)];
    }

    private int[] Levels(int address, int lines) => [.. rom.Bytes(address, lines).ToArray().Select(value => Level(value))];

    /// <summary>The console sets the three channels at once with the upper bits.</summary>
    private static int Level(int value) => (value & 0xE0) == 0xE0
        ? value & WindowShade.Darkest
        : throw new RomException($"A window is darkened with the unknown value ${value:X2}.");

    private WindowText[] ReadTexts() =>
    [
        ReadText("menu", WindowColors + BytesPerColor),
        new("unit", Hex(UnitTextColors + InstructionSize), Hex(UnitTextColors + 2 * InstructionSize), Hex(UnitTextColors + 3 * InstructionSize)),
        ReadText("number", NumberColors),
        ReadText("dialogue", DialogueColors + BytesPerColor),
        ReadText("experience", MapFightColors + (FirstExperienceTextColor - 1) * BytesPerColor),
        .. Enumerable.Range(0, FightColorCount).Select(color => ReadText(
            $"fight-{color}", (FightTextColors & 0xFF0000 | rom.Word(FightTextColors + color * 2)) + BytesPerColor)),
        .. Sides.Select(side => ReadText(
            $"phase-{NameOf(side)}", (PhaseTextColors & 0xFF0000 | rom.Word(PhaseTextColors + (int)side * 2)) + BytesPerColor)),
    ];

    private WindowText ReadText(string name, int address) =>
        new(name, Hex(address), Hex(address + BytesPerColor), Hex(address + 2 * BytesPerColor));

    private string Hex(int address)
    {
        var color = TileGraphics.ReadColor(rom.Bytes(address, BytesPerColor));
        return $"#{color.Red:x2}{color.Green:x2}{color.Blue:x2}";
    }

    private ArmyColors[] ReadArmies() =>
    [
        .. new ChapterExtractor(rom).PrologueArmyAddresses().Select(army => new ArmyColors(rom.Byte(army + 1), rom.Byte(army + 2)))
            .Select(army => army.Fight < FightColorCount && army.Emblem < EmblemCount
                ? army
                : throw new RomException($"An army has the unknown color {army.Fight} or emblem {army.Emblem}.")),
    ];

    private TileSheet MenuSheet()
    {
        var sheet = new TileSheet().Add(FirstMenuFrame, Decompressor.Decompress(rom, rom.Pointer(MenuFrames), PackedFramesSize))
            .Color(0, 0, Colors(WindowColors, TileGraphics.ColorsPerPalette));
        for (var i = 0; i < 4; i++)
        {
            sheet.Color(0, FirstUnitTextColor + i, Colors(UnitTextColors + i * InstructionSize, 1));
        }

        return sheet;
    }

    // The list has a color before the eight, which the original does not use.
    private ReadOnlySpan<byte> FightPalette(int color) =>
        Colors((FightColors & 0xFF0000 | rom.Word(FightColors + color * 2)) + BytesPerColor, ColorsPerFight);

    private (int Columns, int[] Entries) NinePatch((int Fill, int Border) frame) =>
        NinePatch(Words(frame.Border, BorderTiles), ReadFill(frame.Fill));

    /// <summary>Puts the border around one repetition of the pattern.</summary>
    private static (int Columns, int[] Entries) NinePatch(int[] border, (int Columns, int Rows, int[] Tiles) fill)
    {
        var (columns, rows) = (fill.Columns + 2 * Corner, fill.Rows + 2 * Corner);
        var entries = new int[columns * rows];
        for (var i = 0; i < entries.Length; i++)
        {
            var (row, column) = (i / columns, i % columns);
            // Counted from the corners: 0 and 1, then what is between them, and then 3 and 4.
            var (x, y) = (Part(column, columns), Part(row, rows));
            entries[i] = (y, x) switch
            {
                (0, _) => border[x],
                (1, 0) => border[5],
                (1, 1) => border[6],
                (1, 3) => border[7],
                (1, 4) => border[8],
                (2, 0) => border[9],
                (2, 4) => border[10],
                (3, 0) => border[11],
                (3, 1) => border[12],
                (3, 3) => border[13],
                (3, 4) => border[14],
                (4, _) => border[15 + x],
                // The first column of the window is all border, and the pattern starts in the next one.
                _ => fill.Tiles[row % fill.Rows * fill.Columns + (column - 1) % fill.Columns],
            };
        }

        return (columns, entries);

        static int Part(int position, int count) =>
            position < Corner ? position : position < count - Corner ? Corner : position - count + 2 * Corner + 1;
    }

    private (int Columns, int Rows, int[] Tiles) ReadFill(int address)
    {
        var (columns, rows) = (rom.Byte(address), rom.Byte(address + 1));
        return columns is > 0 and <= 8 && rows is > 0 and <= 8
            ? (columns, rows, Words(address + 2, columns * rows))
            : throw new RomException($"The pattern at ${address:X6} has the unknown size {columns}x{rows}.");
    }

    private int[] Words(int address, int count) => TileSheet.Entries(rom.Bytes(address, count * 2), count, 0, 0, count, 1);

    private ReadOnlySpan<byte> Colors(int address, int count) => rom.Bytes(address, count * BytesPerColor);

    private static int[] Square(int tile) => [tile, tile + 1, tile + GraphicsPerRow, tile + GraphicsPerRow + 1];

    /// <summary>Adds two empty bits to each pixel of graphics of two, so that they are read like the rest.</summary>
    internal static byte[] Deepen(ReadOnlySpan<byte> graphics)
    {
        const int half = TileGraphics.BytesPerTile / 2;
        var deep = new byte[graphics.Length * 2];
        for (var i = 0; i < graphics.Length; i += half)
        {
            graphics.Slice(i, half).CopyTo(deep.AsSpan(i * 2));
        }

        return deep;
    }

    private void AddPlain(string name, Image image, int margin = 0)
    {
        _images[(name, WindowData.Plain)] = image;
        Describe(name, margin);
    }

    private void Describe(string name, int margin = 0) =>
        _pictures.Add(new WindowPicture(name, margin, [.. _images.Keys.Where(key => key.Name == name).Select(key => key.Color)]));

    private static string NameOf(Allegiance side) => side.ToString().ToLowerInvariant();
}
