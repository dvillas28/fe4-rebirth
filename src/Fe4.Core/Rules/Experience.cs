using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Rules;

/// <summary>What a unit learns by fighting or helping others, and the levels it gains with it.</summary>
internal static class Experience
{
    private const int ForStriking = 10;
    private const int ForDefeating = 30;
    private const int Most = 100;
    private const int PerLevel = 100;
    private const int HighestLevel = 30;
    private const int HighestHp = 80;
    private const int HighestStat = 15;
    private const int HighestLuck = 30;

    /// <summary>What a strike that hits is worth. In a fight only the last one counts.</summary>
    public static int Of(BattleUnit striker, BattleUnit target, bool isDefeat)
    {
        var difference = target.Level - striker.Level;
        return Math.Clamp(isDefeat ? ForDefeating + 2 * difference : ForStriking + difference, 0, Most);
    }

    /// <summary>Returns the unit after it learns. Only the player's units that are still alive learn.</summary>
    /// <param name="worth">Before <see cref="Skill.Paragon"/>, which doubles it.</param>
    public static BattleUnit Give(
        BattleUnit unit, int worth, HolyBloodData holyBlood, IRandomNumbers random, ICollection<BattleEvent> events)
    {
        if (unit.Army != ChapterData.PlayerArmy
            || unit.Character.Kind is not (CharacterKind.Static or CharacterKind.Child)
            || unit.Hp == 0
            || unit.Level >= HighestLevel)
        {
            return unit;
        }

        var gained = Math.Min(UnitSkills.Has(unit, Skill.Paragon) ? worth * 2 : worth, Most);
        if (gained == 0)
        {
            return unit;
        }

        var total = unit.Experience + gained;
        if (total < PerLevel)
        {
            events.Add(new ExperienceGained(unit.Id, gained));
            return unit with { Experience = total };
        }

        var level = unit.Level + 1;
        // Nothing is left over in the last level.
        var left = level < HighestLevel ? total - PerLevel : 0;
        events.Add(new ExperienceGained(unit.Id, PerLevel + left - unit.Experience));
        return GainLevel(unit with { Level = level, Experience = left }, holyBlood, random, events);
    }

    private static BattleUnit GainLevel(
        BattleUnit unit, HolyBloodData holyBlood, IRandomNumbers random, ICollection<BattleEvent> events)
    {
        if (unit is not { PersonalStats: { } stats, Character.PersonalGrowths: { } growths })
        {
            throw new InvalidOperationException(
                $"Character {unit.Character.Id} has no stats or growth rates of its own, so it cannot gain a level. "
                + "Run the extractor again, as the README says.");
        }

        // The original rolls them in this order, which is not the one in which it keeps them.
        var hp = Gain(own => own.Hp, HighestHp);
        var strength = Gain(own => own.Strength, HighestStat);
        var magic = Gain(own => own.Magic, HighestStat);
        var skill = Gain(own => own.Skill, HighestStat);
        var speed = Gain(own => own.Speed, HighestStat);
        var luck = Gain(own => own.Luck, HighestLuck);
        var defense = Gain(own => own.Defense, HighestStat);
        var resistance = Gain(own => own.Resistance, HighestStat);

        events.Add(new LevelGained(
            unit.Id, unit.Level, new Stats(hp, strength, magic, skill, speed, defense, resistance, luck)));
        return unit with
        {
            PersonalStats = new Stats(
                stats.Hp + hp,
                stats.Strength + strength,
                stats.Magic + magic,
                stats.Skill + skill,
                stats.Speed + speed,
                stats.Defense + defense,
                stats.Resistance + resistance,
                stats.Luck + luck),
        };

        // A number is used even if the result is known.
        int Gain(Func<Stats, int> stat, int highest)
        {
            var growth = stat(growths) + unit.Character.HolyBlood.Sum(
                blood => stat(holyBlood.Of(blood.Bloodline).Growths) * (blood.IsMajor ? 2 : 1));
            // 100 is only taken once, so no growth rate gives more than 2.
            var sure = growth >= 100 ? 1 : 0;
            var points = sure + (random.Next() < growth - sure * 100 ? 1 : 0);
            return Math.Clamp(highest - stat(stats), 0, points);
        }
    }
}
