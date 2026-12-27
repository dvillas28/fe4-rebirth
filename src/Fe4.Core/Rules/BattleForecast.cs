using System.Collections.Immutable;
using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Rules;

/// <summary>What the player sees before attacking. Nothing in it depends on chance.</summary>
/// <param name="Distance">The tiles between both. 1 in an assault, whatever the map says.</param>
public sealed record BattleForecast(int Distance, FighterForecast Attacker, FighterForecast Defender)
{
    /// <summary>Returns the HP a fighter would keep if the other landed all its attacks, without critical hits or skills.</summary>
    /// <param name="unit">One of the two, as it is before the fight.</param>
    public int HpLeft(BattleUnit unit)
    {
        var other = unit.Id == Attacker.UnitId ? Defender
            : unit.Id == Defender.UnitId ? Attacker
            : throw new ArgumentException($"Unit {unit.Id} is not in this fight.", nameof(unit));
        return Math.Max(0, unit.Hp - other.Damage * other.Attacks);
    }
}

/// <summary>What one side of a fight can do to the other.</summary>
/// <param name="WeaponSlot">The place in the inventory of the weapon it fights with. Null if it has none.</param>
/// <param name="Weapon">
/// The item its numbers come from. Not the one in the slot if that is a magic sword used from afar. Null if it has none.
/// </param>
/// <param name="AttackSpeed">It can be negative.</param>
/// <param name="Hit">Before taking away the other's avoid. <see cref="HitChance"/> is the one to show.</param>
/// <param name="Avoid">It can be negative.</param>
/// <param name="HitChance">From 0 to 100.</param>
/// <param name="CriticalChance">Counted over 100. It can be higher.</param>
/// <param name="Defense">Its defense or its resistance, whichever the other's weapon goes against.</param>
/// <param name="Damage">What each normal hit takes. 0 if it has no weapon.</param>
/// <param name="StrikesPerTurn">0 if it cannot strike, 2 with a brave weapon.</param>
/// <param name="FollowsUp">Whether it strikes again after both had their turn.</param>
public sealed record FighterForecast(
    int UnitId,
    int? WeaponSlot,
    ItemData? Weapon,
    int AttackSpeed,
    int Hit,
    int Avoid,
    int HitChance,
    int CriticalChance,
    int Might,
    int Defense,
    int Damage,
    int StrikesPerTurn,
    bool FollowsUp)
{
    public int Attacks => StrikesPerTurn * (FollowsUp ? 2 : 1);
}

/// <summary>What a weapon gives a unit before knowing against whom. The original shows it when choosing one.</summary>
/// <param name="Hit">Without what others around add.</param>
/// <param name="Avoid">Without what others around add. It can be negative.</param>
public sealed record WeaponNumbers(int Might, int Hit, int Avoid);

/// <summary>Works out the forecast of a fight, as the original does.</summary>
/// <param name="items">Every item, because the magic swords turn into others from afar.</param>
public sealed class BattleForecaster(
    CombatData combat, TerrainData terrain, HolyBloodData holyBlood, IReadOnlyList<ItemData> items)
{
    private const int SigurdId = 1;
    private const int SeliphId = 25;

    private const int AssaultDistance = 1;
    private const int RangedDistance = 2;
    private const int AuraDistance = 3;
    private const int TriangleBonus = 20;
    private const int CharmBonus = 10;
    private const int LoverBonus = 10;

    /// <summary>The kills from which a weapon deals critical hits. Each one above adds a point.</summary>
    private const int KillsForCritical = 50;
    private const int CertainChance = 100;
    private const int HighestDamage = 80;

    private readonly ImmutableDictionary<int, ItemData> _items = items.ToImmutableDictionary(item => item.Id);

    /// <summary>Returns what would happen if a unit attacked another from where both are.</summary>
    /// <param name="slot">The place in the attacker's inventory of the weapon to use, counted from 0.</param>
    /// <param name="isAssault">Whether it fights between a castle and its gate.</param>
    public BattleForecast Of(BattleState state, int attackerId, int slot, int defenderId, bool isAssault = false)
    {
        var (attacker, defender) = (state.Unit(attackerId), state.Unit(defenderId));
        ArgumentOutOfRangeException.ThrowIfNegative(slot);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(slot, attacker.Inventory.Length);
        if (attacker.Inventory[slot].Item.EquipmentType != EquipmentType.Weapon)
        {
            throw new ArgumentException($"The item in place {slot} of unit {attackerId} is not a weapon.", nameof(slot));
        }

        // The original brings the attacker a tile closer in an assault.
        var distance = isAssault ? AssaultDistance : DistanceBetween(attacker, defender);
        var attacking = Arm(attacker, slot, distance);
        var defending = Arm(defender, DefendingSlot(defender, distance), distance);

        var first = Prepare(state, attacking, defending, distance);
        var second = Prepare(state, defending, attacking, distance);
        first = first with
        {
            Critical = WithPartners(first.Critical, state, attacker, defender),
        };
        if (attacking.Carried!.Weapon!.Trait == WeaponTrait.Uncounterable)
        {
            second = second with { Strikes = 0 };
        }

        return new BattleForecast(distance, Finish(first, second), Finish(second, first));
    }

    /// <summary>Returns what a unit would have with a weapon of its inventory, with the terrain where it is.</summary>
    /// <param name="slot">The place in its inventory, counted from 0.</param>
    public WeaponNumbers WeaponNumbersOf(BattleState state, int unitId, int slot)
    {
        var unit = state.Unit(unitId);
        ArgumentOutOfRangeException.ThrowIfNegative(slot);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(slot, unit.Inventory.Length);
        if (unit.Inventory[slot].Item is not { EquipmentType: EquipmentType.Weapon, Weapon: { } weapon })
        {
            throw new ArgumentException($"The item in place {slot} of unit {unitId} is not a weapon.", nameof(slot));
        }

        // Up close, a magic sword is still a sword.
        var own = Arm(unit, slot, AssaultDistance);
        return new WeaponNumbers(weapon.Might + StrengthFor(own, weapon), HitOf(own), AvoidOf(state, own));
    }

    /// <summary>
    /// Returns what a unit has with what it has equipped, wherever it is: the terrain does not count. Without a weapon it only
    /// has avoid.
    /// </summary>
    public WeaponNumbers NumbersOf(BattleUnit unit)
    {
        var own = Arm(unit, unit.EquippedSlot, AssaultDistance);
        var might = own.Used?.Weapon is { } weapon ? weapon.Might + StrengthFor(own, weapon) : 0;
        return new WeaponNumbers(might, HitOf(own), AvoidOf(own));
    }

    private static int DistanceBetween(BattleUnit one, BattleUnit other) => one.Position.DistanceTo(other.Position);

    /// <summary>
    /// The player's units answer with what they have equipped. The rest choose the first weapon that reaches, even one
    /// they could not equip.
    /// </summary>
    private static int? DefendingSlot(BattleUnit unit, int distance)
    {
        if (unit.Army != ChapterData.PlayerArmy)
        {
            for (var slot = 0; slot < unit.Inventory.Length; slot++)
            {
                if (unit.Inventory[slot].Item is { EquipmentType: EquipmentType.Weapon, Weapon: { } weapon }
                    && distance >= weapon.MinRange && distance <= weapon.MaxRange)
                {
                    return slot;
                }
            }
        }

        return unit.EquippedSlot;
    }

    private Fighter Arm(BattleUnit unit, int? slot, int distance)
    {
        if (slot is not { } place)
        {
            return new Fighter(unit, null, null, null, unit with { EquippedSlot = null });
        }

        var carried = unit.Inventory[place].Item;
        var used = carried;
        if (distance >= RangedDistance
            && carried.Weapon is
            {
                Trait: WeaponTrait.RangedMagicSword or WeaponTrait.PermanentMagicSword,
                AdditionalInfo: var tome,
            })
        {
            used = _items.TryGetValue(tome, out var item) && item.Weapon is not null
                ? item
                : throw new InvalidOperationException(
                    $"Item {carried.Id} becomes item {tome} from afar, which is not a weapon. Run the extractor again, as the README says.");
        }

        return new Fighter(unit, place, carried, used, Holding(used));

        BattleUnit Holding(ItemData item) => unit with
        {
            EquippedSlot = place,
            Inventory = unit.Inventory.SetItem(place, unit.Inventory[place] with { Item = item }),
        };
    }

    private Numbers Prepare(BattleState state, Fighter own, Fighter other, int distance)
    {
        var unit = own.Unit;
        var support = SupportFor(state, unit);
        if (own.Used is { Weapon: { } mine } && other.Used is { Weapon: { } theirs }
            && combat.HasAdvantage(mine.Type, theirs.Type))
        {
            support += TriangleBonus;
        }

        return new Numbers(
            own,
            AttackSpeedOf(own),
            HitOf(own) + support,
            AvoidOf(state, own) + support,
            CriticalOf(own, other),
            MightOf(own, other),
            DefenseOf(own, other),
            StrikesOf(own, distance));
    }

    private int AttackSpeedOf(Fighter own) =>
        UnitStats.Speed(own.Holding, holyBlood).Total - (own.Used?.Weapon?.Weight ?? 0);

    private int HitOf(Fighter own) => own.Used?.Weapon is { } weapon
        ? Math.Max(0, weapon.Accuracy + 2 * UnitStats.Skill(own.Holding, holyBlood).Total)
        : 0;

    /// <summary>Without the terrain.</summary>
    private int AvoidOf(Fighter own) => 2 * AttackSpeedOf(own) + (UnitStats.Luck(own.Unit) ?? 0);

    private int AvoidOf(BattleState state, Fighter own) => AvoidOf(own)
        + terrain.AvoidOf(state.Map.TerrainAt(own.Unit.Position), own.Unit.Class.TerrainAvoidTable);

    private int StrengthFor(Fighter own, WeaponData weapon) => IsMagic(weapon.Type)
        ? UnitStats.Magic(own.Holding, holyBlood).Total
        : UnitStats.Strength(own.Holding, holyBlood).Total;

    private static FighterForecast Finish(Numbers own, Numbers other) => new(
        own.Fighter.Unit.Id,
        own.Fighter.Slot,
        own.Fighter.Used,
        own.AttackSpeed,
        own.Hit,
        own.Avoid,
        Math.Clamp(own.Hit - other.Avoid, 0, CertainChance),
        own.Critical,
        own.Might,
        own.Defense,
        own.Fighter.Used is null ? 0 : Math.Clamp(own.Might - other.Defense, 1, HighestDamage),
        own.Strikes,
        own.Strikes > 0 && own.AttackSpeed > other.AttackSpeed && UnitSkills.Has(own.Fighter.Unit, Skill.Pursuit));

    private int CriticalOf(Fighter own, Fighter other)
    {
        if (own.Slot is not { } slot)
        {
            return 0;
        }

        // Against a weakness, what the sword becomes from afar does not matter.
        if (own.Unit.Status != UnitStatus.Sleep
            && own.Carried!.Weapon!.EffectiveAgainst.Intersect(combat.ClassWeaknesses[other.Unit.Class.Id]).Any())
        {
            return CertainChance;
        }

        var skill = UnitStats.Skill(own.Holding, holyBlood).Total;
        var kills = own.Unit.Inventory[slot].Kills;
        if (kills >= KillsForCritical && own.Unit.Character.Kind is CharacterKind.Static or CharacterKind.Child)
        {
            return skill + kills - KillsForCritical;
        }

        return own.Unit.Character.Skills.Contains(Skill.Critical)
            || own.Unit.Class.Skills.Contains(Skill.Critical)
            || own.Used!.Skills.Contains(Skill.Critical)
                ? skill
                : 0;
    }

    private int MightOf(Fighter own, Fighter other)
    {
        if (own.Used?.Weapon is not { } weapon)
        {
            return 0;
        }

        var might = weapon.Might + StrengthFor(own, weapon);
        var isHalved = other.Carried?.Weapon?.Trait == WeaponTrait.HalveAttack
            && !(own.Carried!.Weapon!.Trait == WeaponTrait.NegateHalveAttack
                && own.Carried.Weapon.AdditionalInfo == other.Carried.Id);
        return isHalved ? might / 2 : might;
    }

    /// <summary>Its bonus is that of the weapon it carries, even if it fights as another.</summary>
    private int DefenseOf(Fighter own, Fighter other)
    {
        var unit = own.Unit with { EquippedSlot = own.Slot };
        return other.Used?.Weapon is { } weapon && IsMagic(weapon.Type)
            ? UnitStats.Resistance(unit, holyBlood).Total
            : UnitStats.Defense(unit, holyBlood).Total;
    }

    private static int StrikesOf(Fighter own, int distance)
    {
        if (own.Carried?.Weapon is not { } carried || own.Used?.Weapon is not { } used)
        {
            return 0;
        }

        var reaches = distance >= used.MinRange && distance <= used.MaxRange;
        var isPrevented = own.Unit.Status == UnitStatus.Sleep
            || (own.Unit.Status == UnitStatus.Silence && IsMagic(carried.Type));
        return !reaches || isPrevented ? 0 : carried.Trait == WeaponTrait.Brave ? 2 : 1;
    }

    /// <summary>What a unit's leader, its lover and those with Charm add to its hit and its avoid.</summary>
    private int SupportFor(BattleState state, BattleUnit unit)
    {
        var commander = CommanderOf(state, unit);
        var support = IsLord(unit) || unit.IsLeader ? LeadershipOf(unit) : 0;
        foreach (var other in state.Units)
        {
            if (DistanceBetween(unit, other) is < 1 or > AuraDistance
                || state.RelationBetween(unit, other) == Allegiance.Enemy)
            {
                continue;
            }

            support += UnitSkills.Has(other, Skill.Charm) ? CharmBonus : 0;
            support += other.Character.Id == unit.LoverId ? LoverBonus : 0;
            support += other.Character.Id == commander ? LeadershipOf(other) : 0;
        }

        return support;
    }

    /// <summary>Returns the character whose stars help a unit, or null if nobody's do.</summary>
    internal static int? CommanderOf(BattleState state, BattleUnit unit)
    {
        if (unit.IsLeader || (unit.Army == ChapterData.PlayerArmy && IsLord(unit)))
        {
            return null;
        }

        // The leader may be inside a castle.
        return state.AllUnits.FirstOrDefault(other => other.Army == unit.Army
            && (unit.Army == ChapterData.PlayerArmy ? IsLord(other) : other.IsLeader && other.Ai == unit.Ai))?.Character.Id;
    }

    private int LeadershipOf(BattleUnit unit) => combat.LeadershipBonuses[unit.Character.LeadershipStars ?? 0];

    private static bool IsLord(BattleUnit unit) => unit.Character.Id is SigurdId or SeliphId;

    /// <summary>Adds what the attacker gets from those of its own army next to it or to the enemy. Only one counts.</summary>
    private int WithPartners(int critical, BattleState state, BattleUnit attacker, BattleUnit defender)
    {
        var id = attacker.Character.Id;
        var bonus = 0;
        if (DistanceBetween(attacker, defender) < RangedDistance
            && combat.TriangleAttacks.Any(trio => trio.Contains(id) && trio.All(member => member == id || IsNextTo(defender, member))))
        {
            bonus = combat.CriticalBonuses.TriangleAttack;
        }
        else if (attacker.LoverId is { } lover && IsNextTo(attacker, lover))
        {
            bonus = combat.CriticalBonuses.Lover;
        }
        else if (combat.Siblings.Any(pair => pair.Contains(id) && pair.All(member => member == id || IsNextTo(attacker, member))))
        {
            bonus = combat.CriticalBonuses.Sibling;
        }

        return bonus == 0 ? critical : Math.Min(critical + bonus, CertainChance);

        bool IsNextTo(BattleUnit unit, int character) => state.Units.Any(other =>
            other.Character.Id == character && other.Army == attacker.Army && DistanceBetween(unit, other) == 1);
    }

    private static bool IsMagic(WeaponType type) => type >= WeaponType.Staff;

    /// <param name="Carried">The item in its slot.</param>
    /// <param name="Used">What that item is at the distance of the fight.</param>
    /// <param name="Holding">The unit as if it had the used item equipped, which can change its stats.</param>
    private sealed record Fighter(BattleUnit Unit, int? Slot, ItemData? Carried, ItemData? Used, BattleUnit Holding);

    private sealed record Numbers(
        Fighter Fighter, int AttackSpeed, int Hit, int Avoid, int Critical, int Might, int Defense, int Strikes);
}
