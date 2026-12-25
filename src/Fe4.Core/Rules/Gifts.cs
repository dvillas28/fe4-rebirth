using System.Collections.Immutable;
using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Rules;

/// <summary>Who can give its gold to whom.</summary>
public static class Gifts
{
    /// <summary>Returns those to whom a unit can give its gold inside the castle where both are.</summary>
    public static ImmutableArray<BattleUnit> TargetsInside(BattleState state, BattleUnit unit) => Castles.CanActInside(state, unit)
        ? [.. state.UnitsInside.Where(other => other.InsideCastle == unit.InsideCastle && CanGive(unit, other))]
        : [];

    /// <summary>Returns how much of a unit's gold another can take.</summary>
    public static int AmountFor(BattleUnit unit, BattleUnit target) => Math.Min(unit.Gold, TurnStart.MostGold - target.Gold);

    /// <summary>Whether a unit could give its gold to another if they were together.</summary>
    internal static bool CanGive(BattleUnit unit, BattleUnit target) =>
        target.Id != unit.Id && IsFor(unit, target) && AmountFor(unit, target) > 0;

    /// <summary>
    /// Whether a unit wants to give anything to another. The player's only give to whom they love, or to anyone of their army if
    /// they can steal.
    /// </summary>
    internal static bool IsFor(BattleUnit unit, BattleUnit target) => unit.Army == ChapterData.PlayerArmy
        && target.Army == unit.Army
        && (IsThief(unit) || (unit.LoverId is { } lover && target.Character.Id == lover));

    internal static bool IsThief(BattleUnit unit) => UnitSkills.HasOfItsOwn(unit, Skill.Steal);
}
