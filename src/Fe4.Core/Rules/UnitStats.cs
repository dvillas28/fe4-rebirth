using Fe4.Core.Data;

namespace Fe4.Core.Rules;

/// <summary>Works out a unit's stats from its character and its class.</summary>
public static class UnitStats
{
    private const int HighestHp = 80;

    /// <summary>Characters with stats of their own have all their HP in them. For the rest, it grows with the level.</summary>
    public static int MaxHp(CharacterData character, ClassData unitClass) => character.PersonalStats is { } own
        ? Math.Min(own.Hp, HighestHp)
        // The original has no limit here.
        : unitClass.BaseStats.Hp + unitClass.Growths.Hp * character.Level / 100;
}
