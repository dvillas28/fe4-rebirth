using Fe4.Core.Data;

namespace Fe4.Extractor;

/// <summary>Characters, classes and items each give the same skills different bits.</summary>
internal static class SkillBits
{
    private static readonly Dictionary<int, Skill> Personal = new()
    {
        [0] = Skill.Wrath,
        [1] = Skill.Pursuit,
        [2] = Skill.Adept,
        [3] = Skill.Dismount,
        [4] = Skill.Charm,
        [5] = Skill.PrisonerOfWar,
        [6] = Skill.Nihil,
        [7] = Skill.Miracle,
        [8] = Skill.Critical,
        [9] = Skill.Vantage,
        [10] = Skill.Accost,
        [11] = Skill.Astra,
        [12] = Skill.Luna,
        [13] = Skill.Sol,
        [14] = Skill.Holy,
        [15] = Skill.Darkness,
        [16] = Skill.Renewal,
        [17] = Skill.Paragon,
        [18] = Skill.Escape,
        [19] = Skill.Recover,
        [20] = Skill.Bargain,
        [21] = Skill.Return,
    };

    private static readonly Dictionary<int, Skill> Class = new()
    {
        [0] = Skill.Canto,
        [1] = Skill.Pavise,
        [2] = Skill.Wrath,
        [3] = Skill.Pursuit,
        [4] = Skill.Adept,
        [5] = Skill.Steal,
        [7] = Skill.Dance,
        [9] = Skill.Unused,
        [10] = Skill.Dismount,
        [11] = Skill.Charm,
        [12] = Skill.Critical,
    };

    private static readonly Dictionary<int, Skill> Item = new()
    {
        [0] = Skill.Steal,
        [3] = Skill.Miracle,
        [4] = Skill.Critical,
        [5] = Skill.Renewal,
        [6] = Skill.Paragon,
        [7] = Skill.Escape,
        [8] = Skill.Recover,
        [9] = Skill.Bargain,
        [10] = Skill.Return,
        [11] = Skill.Pursuit,
        [12] = Skill.Canto,
    };

    public static List<Skill> OfCharacter(int bits) => Decode(bits, Personal, "character");

    public static List<Skill> OfClass(int bits) => Decode(bits, Class, "class");

    public static List<Skill> OfItem(int bits) => Decode(bits, Item, "item");

    private static List<Skill> Decode(int bits, Dictionary<int, Skill> names, string owner)
    {
        var skills = new List<Skill>();
        for (var bit = 0; bits >> bit != 0; bit++)
        {
            if ((bits >> bit & 1) == 0)
            {
                continue;
            }

            skills.Add(names.TryGetValue(bit, out var skill)
                ? skill
                : throw new RomException($"Unknown {owner} skill bit {bit}."));
        }

        return skills;
    }
}
