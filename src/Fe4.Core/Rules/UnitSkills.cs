using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Rules;

public static class UnitSkills
{
    /// <summary>
    /// Whether a unit has a skill from its character, its class or what it carries. A weapon only gives its skills
    /// while it is equipped.
    /// </summary>
    public static bool Has(BattleUnit unit, Skill skill) =>
        HasOfItsOwn(unit, skill)
        || unit.Inventory.Where((carried, slot) => carried.Item.Skills.Contains(skill)
            && (carried.Item.EquipmentType != EquipmentType.Weapon || slot == unit.EquippedSlot)).Any();

    /// <summary>Whether a unit has a skill from its character or its class. For some skills the original ignores items.</summary>
    public static bool HasOfItsOwn(BattleUnit unit, Skill skill) =>
        unit.Character.Skills.Contains(skill) || unit.Class.Skills.Contains(skill);
}
