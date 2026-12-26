using Fe4.Core.Data;

namespace Fe4.Extractor;

/// <summary>Reads what the original says that each item and each skill does.</summary>
/// <remarks>
/// In Japanese it is text, padded with spaces to break the lines. In Project Naga it is a picture with a line in each half
/// for items, and one in each row for skills, whose first row is the name.
/// </remarks>
public sealed class DescriptionExtractor(Rom japanese, Rom? english = null)
{
    private const int ItemCount = 138;
    private const int ItemRecords = 0x507000;
    private const int PictureTiles = 16;
    private const int ItemLineTiles = 8;

    private const int SkillCount = 31;
    private const int SkillTexts = 0x89ABF9;
    // The original has here the names of the skills. Project Naga has the pictures.
    private const int SkillPictures = 0x89AC56;
    private const int SkillRows = 4;
    private const int BytesPerRow = PictureTiles * 2 * 16;

    /// <summary>The skills with a description, by the number that the menus give them. The rest have none.</summary>
    private static readonly Dictionary<int, Skill> DescribedSkills = new()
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
        [24] = Skill.Renewal,
        [25] = Skill.Paragon,
        [28] = Skill.Bargain,
    };

    private readonly OffsetTable _itemTexts = new(japanese, 0x83E2E8, ItemCount);
    private readonly MenuLabelReader? _pictures = english is null ? null : new MenuLabelReader(english);

    /// <param name="nameId">The name in the item's record, counted from 0. Its description has the same number.</param>
    /// <returns>Null if the item has none.</returns>
    public string? OfItem(int nameId) => Tidy(Names.Japanese(japanese, _itemTexts[nameId])) is { Length: > 0 } text ? text : null;

    /// <summary>Returns null without the English ROM, or if the item has none.</summary>
    /// <param name="nameId">As in <see cref="OfItem"/>.</param>
    public string? EnglishOfItem(int id, int nameId)
    {
        if (_pictures is null)
        {
            return null;
        }

        var record = english!.FileBytes(
            nameId is >= 0 and < ItemCount
                ? ItemRecords + nameId * MenuLabelReader.RecordSize
                : throw new RomException($"English description of item {id}: there is no name {nameId} among {ItemCount}."),
            MenuLabelReader.RecordSize);
        var tiles = record[0];
        var picture = record[1] | record[2] << 8 | record[3] << 16;
        if (tiles is not (PictureTiles or PictureTiles * 3))
        {
            throw new RomException($"English description of item {id}: a picture of {tiles} tiles at 0x{picture:X} is not known.");
        }

        var lines = new List<string>();
        for (var i = 0; i < tiles / ItemLineTiles; i++)
        {
            var (row, half) = (i / 2, i % 2);
            lines.Add(ReadLine(
                picture + row * BytesPerRow, half * ItemLineTiles, ItemLineTiles, lines, $"English description of item {id}"));
        }

        return Join(lines) is { Length: > 0 } text ? text : null;
    }

    public SkillDescriptions OfSkills() => new(
        [
            .. Enumerable.Range(0, SkillCount).Select(number =>
            {
                var text = japanese.Pointer(SkillTexts + number * 3);
                var isDescribed = DescribedSkills.TryGetValue(number, out var skill);
                return isDescribed == (text != 0)
                    ? (IsDescribed: isDescribed, Skill: skill, Number: number, Text: text)
                    : throw new RomException(
                        $"Skill {number} at ${SkillTexts + number * 3:X6} {(isDescribed ? "has no description" : "has a description, but it is not known which skill it is")}.");
            })
            .Where(row => row.IsDescribed)
            .Select(row => new SkillDescription(
                row.Skill, Tidy(Names.Japanese(japanese, row.Text)), EnglishOfSkill(row.Skill, row.Number))),
        ]);

    private string? EnglishOfSkill(Skill skill, int number)
    {
        if (_pictures is null)
        {
            return null;
        }

        var owner = $"English description of {skill}";
        var picture = english!.Pointer(SkillPictures + number * 3);
        var name = ReadLine(picture, 0, PictureTiles, [], owner);
        if (name != $"{skill}")
        {
            throw new RomException($"{owner}: the picture at 0x{picture:X} is of '{name}'.");
        }

        var lines = new List<string>();
        for (var row = 1; row < SkillRows; row++)
        {
            lines.Add(ReadLine(picture + row * BytesPerRow, 0, PictureTiles, lines, owner));
        }

        return Join(lines) is { Length: > 0 } text ? text : throw new RomException($"{owner}: the picture at 0x{picture:X} is empty.");
    }

    private string ReadLine(int row, int firstTile, int tiles, List<string> before, string owner)
    {
        var startsSentence = before.FindLast(line => line != "")?.EndsWith('.') ?? true;
        try
        {
            return _pictures!.ReadLine(row, PictureTiles, firstTile, tiles, startsSentence);
        }
        catch (RomException error)
        {
            throw new RomException($"{owner}: {error.Message}");
        }
    }

    /// <summary>Joins the lines in one. Project Naga repeats a line of the Berserk staff by mistake, so it is left out.</summary>
    private static string Join(List<string> lines) =>
        string.Join(' ', lines.Where((line, i) => line != "" && (i == 0 || line != lines[i - 1])));

    /// <summary>Leaves only one space where the original pads a line.</summary>
    private static string Tidy(string text) =>
        string.Join('　', text.Split('　', StringSplitOptions.RemoveEmptyEntries));
}
