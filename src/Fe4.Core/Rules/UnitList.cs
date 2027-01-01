using System.Collections.Immutable;
using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Rules;

/// <summary>What the list of units can be sorted by.</summary>
public enum UnitListKey
{
    /// <summary>The order in which they joined.</summary>
    Joined,
    Class,
    Level,
    Experience,
    Hp,
    MaxHp,
    Weapon,
    Might,
    Hit,
    Avoid,
    Strength,
    Magic,
    Skill,
    Speed,
    Luck,
    Defense,
    Resistance,
    Movement,
    Gold,
    Arena,
    TalkTarget,

    /// <summary>How well it handles <see cref="UnitListSort.Type"/>.</summary>
    Rank,

    /// <summary>How many it has.</summary>
    Skills,
}

/// <param name="Type">Only for <see cref="UnitListKey.Rank"/>.</param>
/// <param name="IsReversed">
/// Normally numbers go from the highest, and the rest in the original's order. Here they go the other way around.
/// </param>
public readonly record struct UnitListSort(UnitListKey Key, WeaponType? Type = null, bool IsReversed = false);

/// <summary>A unit in the list. The rest of what it shows is in its sheet, so both always say the same.</summary>
public sealed record UnitListRow(
    UnitSheet Sheet, int MaxHp, int Strength, int Magic, int Skill, int Speed, int Luck, int Defense, int Resistance, int Movement)
{
    // As in the original, which then warns that it is about to gain a level.
    private const int AlmostALevel = 90;

    public BattleUnit Unit => Sheet.Unit;

    // Until the arena is playable everyone is at its first fight.
    public int ArenaLevel => 1;

    public bool IsNearLevel => Unit.Experience >= AlmostALevel;
}

/// <summary>The player's units, as the original lists them.</summary>
/// <param name="Sort">The last one that the player chose.</param>
public sealed record UnitList(ImmutableArray<UnitListRow> Rows, UnitListSort Sort)
{
    /// <summary>Returns all of them, wherever they are and whether or not they have acted. Those that are captive are not here.</summary>
    /// <param name="before">How it was the last time, whose order decides among equals. Null for the first time.</param>
    public static UnitList Of(
        BattleState state, BattleForecaster forecaster, HolyBloodData holyBlood, IReadOnlyList<ItemData> items, UnitList? before = null)
    {
        var places = before?.Rows.Select((row, place) => (row.Unit.Id, place)).ToDictionary(pair => pair.Id, pair => pair.place) ?? [];
        var rows = state.AllUnits
            .Where(unit => unit.Army == ChapterData.PlayerArmy && unit.Status != UnitStatus.Captive)
            // Those that came since then go last.
            .OrderBy(unit => places.GetValueOrDefault(unit.Id, int.MaxValue))
            .ThenBy(unit => unit.Id)
            .Select(unit => RowOf(UnitSheet.Of(state, unit.Id, forecaster, holyBlood), holyBlood));
        return new UnitList([.. rows], default).SortedBy(before?.Sort ?? default, items);
    }

    /// <summary>Returns it in another order. Equals stay as they were, so sorting twice sorts by both.</summary>
    public UnitList SortedBy(UnitListSort sort, IReadOnlyList<ItemData> items)
    {
        if (sort.Key == UnitListKey.Level)
        {
            // The original sorts the same level by experience.
            return new UnitList(SortedBy(sort with { Key = UnitListKey.Experience }, items).By(row => -row.Unit.Level, sort.IsReversed), sort);
        }

        return new UnitList(
            By(
                sort.Key switch
                {
                    UnitListKey.Joined => row => row.Unit.Id,
                    UnitListKey.Class => row => row.Unit.Class.Id,
                    UnitListKey.Experience => row => -row.Unit.Experience,
                    UnitListKey.Hp => row => -row.Unit.Hp,
                    UnitListKey.MaxHp => row => -row.MaxHp,
                    UnitListKey.Weapon => row => row.Sheet.Weapon is { } weapon ? PlaceOf(weapon, items) : double.MaxValue,
                    // Without a weapon they are 0.
                    UnitListKey.Might => row => -row.Sheet.Numbers.Might,
                    UnitListKey.Hit => row => -row.Sheet.Numbers.Hit,
                    UnitListKey.Avoid => row => -row.Sheet.Numbers.Avoid,
                    UnitListKey.Strength => row => -row.Strength,
                    UnitListKey.Magic => row => -row.Magic,
                    UnitListKey.Skill => row => -row.Skill,
                    UnitListKey.Speed => row => -row.Speed,
                    UnitListKey.Luck => row => -row.Luck,
                    UnitListKey.Defense => row => -row.Defense,
                    UnitListKey.Resistance => row => -row.Resistance,
                    UnitListKey.Movement => row => -row.Movement,
                    UnitListKey.Gold => row => -row.Unit.Gold,
                    UnitListKey.Arena => row => -row.ArenaLevel,
                    UnitListKey.TalkTarget => row => row.Sheet.TalkTargetId ?? double.MaxValue,
                    UnitListKey.Rank when sort.Type is { } type => row => row.Sheet.Ranks[type] is var rank && rank == WeaponRank.Holy ? -1 : (int)rank,
                    UnitListKey.Skills => row => -row.Sheet.Skills.Length,
                    _ => throw new ArgumentOutOfRangeException(nameof(sort), sort, "It cannot be sorted by that."),
                },
                sort.IsReversed),
            sort);
    }

    /// <summary>
    /// Where a weapon is in the original's order of items. It is that of their numbers, but the broken holy weapons, which have the last
    /// ones, go before the other broken ones of their type.
    /// </summary>
    public static double PlaceOf(ItemData weapon, IReadOnlyList<ItemData> items)
    {
        if (weapon is not { Durability: 0, Rank: WeaponRank.Holy })
        {
            return weapon.Id;
        }

        var broken = items.Where(item => item.Durability == 0 && item.Rank != WeaponRank.Holy && item.Weapon?.Type == weapon.Weapon?.Type);
        return broken.Select(item => item.Id - 0.5).DefaultIfEmpty(weapon.Id).Min();
    }

    private ImmutableArray<UnitListRow> By(Func<UnitListRow, double> place, bool isReversed) =>
        [.. isReversed ? Rows.OrderByDescending(place) : Rows.OrderBy(place)];

    private static UnitListRow RowOf(UnitSheet sheet, HolyBloodData holyBlood) => new(
        sheet,
        UnitStats.MaxHp(sheet.Unit),
        UnitStats.Strength(sheet.Unit, holyBlood).Total,
        UnitStats.Magic(sheet.Unit, holyBlood).Total,
        UnitStats.Skill(sheet.Unit, holyBlood).Total,
        UnitStats.Speed(sheet.Unit, holyBlood).Total,
        UnitStats.Luck(sheet.Unit) ?? 0,
        UnitStats.Defense(sheet.Unit, holyBlood).Total,
        UnitStats.Resistance(sheet.Unit, holyBlood).Total,
        UnitStats.Movement(sheet.Unit).Total);
}
