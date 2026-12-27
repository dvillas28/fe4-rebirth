using System.Collections.Immutable;
using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Rules;

/// <summary>An item in a unit's sheet.</summary>
/// <param name="CanUse">See <see cref="Equipment.IsUseful"/>.</param>
/// <param name="IsDrop">Whether the player gets it by defeating the unit.</param>
/// <param name="UsesLeft">Null if it never wears out, or if it is not for the player to know.</param>
/// <param name="Kills">Null if it is not for the player to know.</param>
public sealed record SheetItem(InventoryItem Carried, bool IsEquipped, bool CanUse, bool IsDrop, int? UsesLeft, int? Kills);

/// <summary>A skill in a unit's sheet.</summary>
/// <param name="IsPersonal">Whether it is of the character, and not of its class.</param>
public sealed record SheetSkill(Skill Skill, bool IsPersonal);

/// <summary>All that the player can know of a unit. As in the original, there is less of those of other armies.</summary>
/// <param name="IsOwn">Whether it is the player's.</param>
/// <param name="Weapon">The one it has equipped, or null if it has none.</param>
/// <param name="Numbers">See <see cref="BattleForecaster.NumbersOf"/>.</param>
/// <param name="Ranks">See <see cref="WeaponRanks"/>.</param>
/// <param name="CommanderId">The character that commands it. Null if nobody does.</param>
/// <param name="LeadershipStars">Its own. 0 if someone commands it.</param>
/// <param name="Experience">Null if it is not for the player to know, like the next two.</param>
/// <param name="LoverId">Also null if it loves nobody.</param>
/// <param name="TalkTargetId">Also null if there is nobody to talk to, or if whoever it was is not free.</param>
/// <param name="StatusTurnsLeft">Null if its status does not end by itself.</param>
public sealed record UnitSheet(
    BattleUnit Unit,
    bool IsOwn,
    ImmutableArray<SheetItem> Items,
    ImmutableArray<SheetSkill> Skills,
    ItemData? Weapon,
    WeaponNumbers Numbers,
    ImmutableSortedDictionary<WeaponType, WeaponRank> Ranks,
    int? CommanderId,
    int LeadershipStars,
    int? Experience,
    int? LoverId,
    int? TalkTargetId,
    int? StatusTurnsLeft)
{
    /// <summary>In the original's order. It never shows the other ones.</summary>
    private static readonly ImmutableArray<Skill> ShownSkills =
    [
        Skill.Pavise, Skill.Wrath, Skill.Pursuit, Skill.Adept, Skill.Steal, Skill.Dance, Skill.Charm, Skill.Nihil, Skill.Miracle,
        Skill.Critical, Skill.Vantage, Skill.Accost, Skill.Astra, Skill.Luna, Skill.Sol, Skill.Holy, Skill.Darkness, Skill.Renewal,
        Skill.Paragon, Skill.Bargain,
    ];

    public static UnitSheet Of(BattleState state, int unitId, BattleForecaster forecaster, HolyBloodData holyBlood)
    {
        var unit = state.Unit(unitId);
        var isOwn = unit.Army == ChapterData.PlayerArmy;
        var drop = DropSlotOf(state, unit);
        var commander = BattleForecaster.CommanderOf(state, unit);
        return new UnitSheet(
            unit,
            isOwn,
            [
                .. unit.Inventory.Select((carried, slot) => new SheetItem(
                    carried,
                    slot == unit.EquippedSlot,
                    Equipment.IsUseful(unit, carried.Item, holyBlood),
                    slot == drop,
                    isOwn ? carried.UsesLeft : null,
                    isOwn ? carried.Kills : null)),
            ],
            [
                .. ShownSkills.Where(skill => UnitSkills.HasOfItsOwn(unit, skill))
                    .Select(skill => new SheetSkill(skill, unit.Character.Skills.Contains(skill))),
            ],
            unit.EquippedWeapon,
            forecaster.NumbersOf(unit),
            Enum.GetValues<WeaponType>().ToImmutableSortedDictionary(
                type => type, type => WeaponRanks.Of(unit.Class, unit.Character.HolyBlood, type, holyBlood)),
            commander,
            commander is null ? unit.Character.LeadershipStars ?? 0 : 0,
            isOwn ? unit.Experience : null,
            isOwn ? unit.LoverId : null,
            isOwn ? TalkTargetOf(state, unit) : null,
            unit.Status is UnitStatus.Healthy or UnitStatus.Captive ? null : unit.StatusTurnsLeft);
    }

    /// <summary>
    /// Returns the next of the player's units after one of them, or the one before with -1, and around at the ends. Captives do
    /// not count. Null if there is no other, or if the unit is not the player's.
    /// </summary>
    public static int? NextTo(BattleState state, int unitId, int step)
    {
        if (state.Unit(unitId).Army != ChapterData.PlayerArmy)
        {
            return null;
        }

        var units = state.AllUnits
            .Where(unit => unit.Id == unitId || (unit.Army == ChapterData.PlayerArmy && unit.Status != UnitStatus.Captive))
            .OrderBy(unit => unit.Character.GenerationId ?? int.MaxValue)
            .Select(unit => unit.Id)
            .ToArray();
        var next = (Array.IndexOf(units, unitId) + step + units.Length) % units.Length;
        return units[next] == unitId ? null : units[next];
    }

    private static int? DropSlotOf(BattleState state, BattleUnit unit)
    {
        if (unit.Army == ChapterData.PlayerArmy
            || unit.Character is not { DropId: { } drop, DropItemId: { } item }
            || state.TakenDrops.Contains(drop))
        {
            return null;
        }

        var slot = unit.Inventory.ToList().FindIndex(carried => (carried.Unbroken ?? carried.Item).Id == item);
        return slot < 0 ? null : slot;
    }

    private static int? TalkTargetOf(BattleState state, BattleUnit unit) => state.AllUnits.Any(
        other => other.Army == ChapterData.PlayerArmy
            && other.Character.Id == unit.TalkTargetId
            && other.Status != UnitStatus.Captive)
        ? unit.TalkTargetId
        : null;
}
