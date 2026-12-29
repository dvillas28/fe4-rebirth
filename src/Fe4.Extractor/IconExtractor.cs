using Fe4.Core.Data;

namespace Fe4.Extractor;

public sealed record ExtractedIcons(IconData Data, IReadOnlyDictionary<string, Image> Sheets)
{
    public void Save(string folder)
    {
        Data.Save(folder);
        foreach (var (name, image) in Sheets)
        {
            PngWriter.Write(image, IconData.PictureFile(folder, name));
        }
    }
}

/// <summary>Reads the icons that several windows share. The English ROM has the same ones.</summary>
public sealed class IconExtractor(Rom rom)
{
    private const int GraphicsPerRow = 16;
    private const int TilesPerIcon = IconData.Size / TileGraphics.Size;
    private const int Blank = 0x3FF;

    private const int Items = 0xD84000;
    private const int ItemSlots = 128;
    private const int ItemColors = 0xDD7FB0;
    private const int ItemCount = 138;
    private const int ItemPlaces = 0x8BBED5;

    private const int Skills = 0xDE34C0;
    private const int SkillSlots = 24;
    private const int SkillColors = 0xDE00C0;
    private const int SkillCount = 31;
    private const int SkillPlaces = 0x8992FE;
    private const int None = 0xFFFF;

    private const int WeaponTypes = 0xDE0200;
    private const int WeaponTypeColors = 0xDD7FD0;

    private const int OptionGraphics = 0x80E73B; // The address of the packed ones.
    private const int OptionGraphicsSize = 0x800;
    private const int FirstOption = 0x20;
    private const int OptionColors = 0xDE0140;
    private const int OptionPlaces = 0x89F7CD;
    private const int OptionCount = 9;

    // The pointing hand, and the arrow that asks for a button, which blinks between two pictures.
    private const int Cursors = 0xDE40C0;
    private const int CursorColors = 0x8C9D00;
    // In the conversations with a backdrop, the arrow has eight colors of its own and the last eight of the dialogue window.
    private const int ConversationColors = 0x8C9700;
    private const int DialogueColors = 0xDE6200;
    private const int Hand = 0x02;
    private static readonly int[] NextArrows = [0x0A, 0x08];

    // Next to the names of the terrains: what it adds to avoid, and that it heals.
    private const int Labels = 0x80B102;
    private const int LabelsSize = 0x800;
    private const int LabelColors = 0xDE0000;
    private const int FirstLabel = 0x180;
    private const int Avoid = 0x1DB;
    private const int Recovery = 0x1EA;

    /// <summary>The skills with an icon, by the number that the menus give them.</summary>
    private static readonly Dictionary<int, Skill> KnownSkills = new()
    {
        [2] = Skill.Pavise,
        [3] = Skill.Wrath,
        [4] = Skill.Pursuit,
        [5] = Skill.Adept,
        [6] = Skill.Steal,
        [8] = Skill.Dance,
        [12] = Skill.Charm,
        [14] = Skill.Nihil,
        [15] = Skill.Miracle,
        [16] = Skill.Critical,
        [17] = Skill.Vantage,
        [18] = Skill.Accost,
        [19] = Skill.Astra,
        [20] = Skill.Luna,
        [21] = Skill.Sol,
        [22] = Skill.Holy,
        [23] = Skill.Darkness,
        [24] = Skill.Renewal,
        [25] = Skill.Paragon,
        [28] = Skill.Bargain,
    };

    public ExtractedIcons Extract()
    {
        const int half = TileGraphics.BytesPerPalette / 2;
        var options = Decompressor.Decompress(rom, rom.Pointer(OptionGraphics), OptionGraphicsSize);
        var labels = new TileSheet().Add(FirstLabel, WindowExtractor.Deepen(Decompressor.Decompress(rom, rom.Pointer(Labels), LabelsSize)))
            .Color(0, 0, rom.Bytes(LabelColors, 8));
        return new ExtractedIcons(
            new IconData(ReadItems(), ReadSkills()),
            new Dictionary<string, Image>
            {
                ["items"] = Draw(rom.Bytes(Items, SheetSize(ItemSlots)), 0, ItemColors, [.. Enumerable.Range(0, ItemSlots).Select(Place)]),
                ["skills"] = Draw(rom.Bytes(Skills, SheetSize(SkillSlots)), 0, SkillColors, [.. Enumerable.Range(0, SkillSlots).Select(Place)]),
                ["weapon-types"] = Draw(
                    rom.Bytes(WeaponTypes, SheetSize(16)), 0, WeaponTypeColors, [.. Enum.GetValues<WeaponType>().Select(type => Place((int)type))]),
                ["options"] = Draw(
                    options, FirstOption, OptionColors, [.. Enumerable.Range(0, OptionCount).Select(option => rom.Word(OptionPlaces + option * 2))]),
                ["hand"] = Draw(rom.Bytes(Cursors, SheetSize(8)), 0, CursorColors, [Hand]),
                ["next"] = Draw(rom.Bytes(Cursors, SheetSize(8)), 0, CursorColors, NextArrows),
                ["next-conversation"] = Draw(
                    rom.Bytes(Cursors, SheetSize(8)), 0, [.. rom.Bytes(ConversationColors, half), .. rom.Bytes(DialogueColors + half, half)], NextArrows),
                ["avoid"] = labels.Draw(1, Avoid),
                ["recovery"] = labels.Draw(1, Recovery),
            });
    }

    private int[] ReadItems() =>
    [
        .. Enumerable.Range(0, ItemCount).Select(item =>
        {
            // Where its graphics start: each icon has two tiles in a row, and two in the next one.
            var (tile, rest) = Math.DivRem(rom.Word(ItemPlaces + item * 2), TileGraphics.BytesPerTile);
            return rest == 0 && SlotOf(tile) is { } icon and < ItemSlots
                ? icon
                : throw new RomException($"The icon of item {item} is in the unknown place ${rom.Word(ItemPlaces + item * 2):X4}.");
        }),
    ];

    private SkillIcon[] ReadSkills() =>
    [
        .. Enumerable.Range(0, SkillCount).Select(number =>
        {
            var tile = rom.Word(SkillPlaces + number * 2);
            var isKnown = KnownSkills.TryGetValue(number, out var skill);
            var icon = tile == None ? null : SlotOf(tile);
            return isKnown == (tile != None) && (tile == None || icon < SkillSlots)
                ? (Skill: skill, Icon: icon)
                : throw new RomException($"The icon of skill {number} is in the unknown place ${tile:X4}.");
        })
        .Where(row => row.Icon is not null)
        .Select(row => new SkillIcon(row.Skill, row.Icon!.Value)),
    ];

    /// <summary>Returns the number of the icon that starts in a tile, or null if none does.</summary>
    private static int? SlotOf(int tile)
    {
        var (row, column) = Math.DivRem(tile, GraphicsPerRow);
        return row % TilesPerIcon == 0 && column % TilesPerIcon == 0
            ? row / TilesPerIcon * IconData.Columns + column / TilesPerIcon
            : null;
    }

    private static int Place(int slot) =>
        slot / IconData.Columns * TilesPerIcon * GraphicsPerRow + slot % IconData.Columns * TilesPerIcon;

    private static int SheetSize(int slots) => slots * TilesPerIcon * TilesPerIcon * TileGraphics.BytesPerTile;

    /// <summary>Draws the icons that start in each tile, in rows of <see cref="IconData.Columns"/>.</summary>
    private Image Draw(ReadOnlySpan<byte> graphics, int first, int colors, int[] places) =>
        Draw(graphics, first, rom.Bytes(colors, TileGraphics.BytesPerPalette), places);

    private static Image Draw(ReadOnlySpan<byte> graphics, int first, ReadOnlySpan<byte> colors, int[] places)
    {
        var sheet = new TileSheet().Add(first, graphics).Color(0, 0, colors);
        var columns = Math.Min(places.Length, IconData.Columns) * TilesPerIcon;
        var rows = (places.Length + IconData.Columns - 1) / IconData.Columns * TilesPerIcon;
        var entries = new int[columns * rows];
        for (var i = 0; i < entries.Length; i++)
        {
            var (row, column) = (i / columns, i % columns);
            var icon = row / TilesPerIcon * IconData.Columns + column / TilesPerIcon;
            // An empty place after the last one.
            entries[i] = icon < places.Length
                ? places[icon] + row % TilesPerIcon * GraphicsPerRow + column % TilesPerIcon
                : Blank;
        }

        return sheet.Add(Blank, new byte[TileGraphics.BytesPerTile]).Draw(columns, entries);
    }
}
