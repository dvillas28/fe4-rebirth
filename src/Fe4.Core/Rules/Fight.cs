using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Rules;

/// <summary>
/// Decides a fight strike by strike, as the original does. The order of the rolls matters: it is what makes the same
/// luck end the same.
/// </summary>
internal sealed class Fight
{
    private const int SkillStrikes = 5;
    private const int SkillBonus = 20;
    private const int AdeptBonus = 20;
    private const int LeastHpForAccost = 25;
    private const int MostEntriesForAccost = 40;
    private const int MiracleHp = 10;
    private const int MostDamage = 80;
    private const int CertainChance = 100;
    private const int StatusResistance = 30;
    private const int LeastStatusTurns = 4;
    private const int StatusTurnOptions = 3;
    private const int MostKills = 100;
    private const int MostGold = 50000;

    /// <summary>In the order they are tried. Only the first that works counts.</summary>
    private static readonly Skill[] SwordSkills = [Skill.Astra, Skill.Luna, Skill.Sol, Skill.Holy, Skill.Darkness];

    private readonly HolyBloodData _holyBlood;
    private readonly IReadOnlyDictionary<int, ItemData> _items;
    private readonly IRandomNumbers _random;
    private readonly List<BattleEvent> _events;
    private readonly BattleForecast _forecast;
    private readonly Side _attacker;
    private readonly Side _defender;

    /// <summary>The player's side comes first in what the original checks for both, whoever attacks.</summary>
    private readonly Side[] _sides;

    /// <summary>Of the side whose turn it is to strike: Astra, Luna or Sol.</summary>
    private Skill? _activeSkill;

    /// <summary>The entries that the original's list of strikes would have. A long fight stops by it.</summary>
    private int _entries;

    /// <param name="state">With the attacker where it fights from and its weapon equipped.</param>
    public Fight(
        BattleState state,
        BattleForecast forecast,
        HolyBloodData holyBlood,
        IReadOnlyDictionary<int, ItemData> items,
        IRandomNumbers random,
        List<BattleEvent> events)
    {
        (_forecast, _holyBlood, _items, _random, _events) = (forecast, holyBlood, items, random, events);
        _attacker = new Side(state.Unit(forecast.Attacker.UnitId), forecast.Attacker);
        _defender = new Side(state.Unit(forecast.Defender.UnitId), forecast.Defender);
        if (_attacker.Trait == WeaponTrait.Uncounterable)
        {
            _defender.CanUseWeapon = false;
        }

        _sides = IsWithPlayer(_attacker) || !IsWithPlayer(_defender) ? [_attacker, _defender] : [_defender, _attacker];

        bool IsWithPlayer(Side side) =>
            state.Armies[ChapterData.PlayerArmy].Relations[side.Unit.Army] is Allegiance.Own or Allegiance.Allied;
    }

    /// <summary>
    /// Fights to the end and returns both units, and what each learned: the worth of its last strike that hit. The one
    /// that was defeated has no HP.
    /// </summary>
    public (BattleUnit Attacker, BattleUnit Defender, int AttackerWorth, int DefenderWorth) Resolve()
    {
        _events.Add(new FightStarted(_forecast));
        Side? next = _sides.FirstOrDefault(HasVantage) ?? _attacker;
        foreach (var side in _sides.Where(side => side.Unit.Status == UnitStatus.Silence && side.Carried?.Weapon?.Type >= WeaponType.Staff))
        {
            side.CanUseWeapon = false;
        }

        while (next is not null)
        {
            if (TakesTurn(next) || TakesTurn(Other(next)))
            {
                break;
            }

            Side[] byInitiative = [_attacker, _defender];
            if (byInitiative.FirstOrDefault(FollowsUp) is { } faster && TakesTurn(faster))
            {
                break;
            }

            next = _entries < MostEntriesForAccost ? byInitiative.FirstOrDefault(Accosts) : null;
        }

        return (_attacker.Unit, _defender.Unit, _attacker.Worth, _defender.Worth);
    }

    private Side Other(Side side) => side == _attacker ? _defender : _attacker;

    private static bool HasVantage(Side side) =>
        side.IsArmed && UnitSkills.HasOfItsOwn(side.Unit, Skill.Vantage) && side.Unit.Hp <= side.MaxHp / 2;

    private bool FollowsUp(Side side) =>
        side.IsArmed && side.Has(Skill.Pursuit) && side.Numbers.AttackSpeed > Other(side).Numbers.AttackSpeed;

    private bool Accosts(Side side)
    {
        if (!side.IsArmed || !Reaches(side) || !side.Has(Skill.Accost) || side.Unit.Hp < LeastHpForAccost)
        {
            return false;
        }

        return Happens(side.Unit.Hp / 2 + side.Numbers.AttackSpeed - Other(side).Numbers.AttackSpeed);
    }

    /// <summary>Gives a side its strikes, and returns whether one of them ended the fight.</summary>
    private bool TakesTurn(Side side)
    {
        TrySwordSkills(side);
        for (var left = CountStrikes(side); left > 0; left--)
        {
            if (!Reaches(side) || side.Unit.Status == UnitStatus.Sleep || !side.CanUseWeapon)
            {
                return false;
            }

            Strike(side, Other(side));
            if (Other(side).Unit.Hp == 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Both sides try theirs every time, but Astra, Luna and Sol are lost if it is not one's turn.</summary>
    private void TrySwordSkills(Side striker)
    {
        _activeSkill = null;
        foreach (var side in _sides)
        {
            side.SkillBonus = 0;
            if (!side.IsArmed
                || !Reaches(side)
                || side.Carried!.Weapon!.Type != WeaponType.Sword
                || UnitSkills.HasOfItsOwn(Other(side).Unit, Skill.Nihil))
            {
                continue;
            }

            foreach (var skill in SwordSkills.Where(skill => UnitSkills.HasOfItsOwn(side.Unit, skill)))
            {
                if (!Rolls(UnitStats.Skill(side.Unit, _holyBlood).Total))
                {
                    continue;
                }

                if (skill is Skill.Holy or Skill.Darkness)
                {
                    side.SkillBonus = SkillBonus;
                    Activate(side, skill);
                }
                else if (side == striker)
                {
                    _activeSkill = skill;
                    Activate(side, skill);
                }

                break;
            }
        }

        void Activate(Side side, Skill skill)
        {
            _events.Add(new SkillActivated(side.Unit.Id, skill));
            _entries++;
        }
    }

    private int CountStrikes(Side side)
    {
        if (!side.IsArmed)
        {
            return 1;
        }

        var strikes = 1;
        if (_activeSkill == Skill.Astra)
        {
            strikes = SkillStrikes;
        }
        // It is tried even if the weapon does not reach. The original hangs if the chance is negative.
        else if (side.Has(Skill.Adept) && Happens(side.Numbers.AttackSpeed + AdeptBonus))
        {
            return 2;
        }

        return side.Trait == WeaponTrait.Brave ? strikes * 2 : strikes;
    }

    private void Strike(Side striker, Side target)
    {
        // What the strike causes happens before its damage, but is told after it.
        var aftermath = new List<BattleEvent>();
        _entries++;
        if (!Hits(striker, target))
        {
            Report(StrikeResult.Missed, 0);
            return;
        }

        var trait = striker.Trait;
        // The Earth Sword always drains, also from up close.
        var drains = trait is WeaponTrait.LifeSteal or WeaponTrait.PermanentMagicSword;
        if (!drains && trait != WeaponTrait.Hel && target.Has(Skill.Pavise) && Rolls(target.Unit.Level))
        {
            _entries++;
            Report(StrikeResult.Blocked, 0);
            return;
        }

        var hpBefore = target.Unit.Hp;
        WearOut(striker, aftermath);
        var foundNoGold = striker.Has(Skill.Steal) && FindsNoGold(striker, target, aftermath);
        if (trait == WeaponTrait.Hel)
        {
            // It teaches nothing.
            target.Unit = target.Unit with { Hp = 1 };
            Report(StrikeResult.Hit, hpBefore - 1);
            return;
        }

        // After looking for gold in vain, the original takes the target's Wrath and HP for the striker's.
        var angry = foundNoGold ? target : striker;
        if (UnitSkills.HasOfItsOwn(angry.Unit, Skill.Wrath) && angry.Unit.Hp <= striker.MaxHp / 2 + 1)
        {
            striker.Critical = CertainChance;
        }

        var isCritical = !target.Has(Skill.Nihil) && striker.Critical > 0 && Rolls(striker.Critical);
        var attack = (striker.Numbers.Might + striker.SkillBonus) * (isCritical ? 2 : 1);
        var damage = _activeSkill == Skill.Luna
            ? attack
            : Math.Max(attack - target.Numbers.Defense - target.SkillBonus, 1);
        var hpLost = Math.Min(Math.Min(damage, MostDamage), hpBefore);
        target.Unit = target.Unit with
        {
            Hp = hpBefore - hpLost,
            IsMiracleReady = target.Unit.IsMiracleReady || (hpLost > 0 && hpBefore - hpLost is > 0 and <= MiracleHp),
        };
        if (target.Unit.Hp == 0 && OutcomeOf(target.Unit) == Defeat.Captured)
        {
            // The turns left of the status that it had stay, as in the original. If they run out, nobody finds it to free it.
            target.Unit = target.Unit with { Status = UnitStatus.Captive };
        }

        striker.Worth = Experience.Of(striker.Unit, target.Unit, isDefeat: target.Unit.Hp == 0);
        Report(isCritical ? StrikeResult.Critical : StrikeResult.Hit, hpLost);

        if (drains)
        {
            Heal(striker, hpLost);
        }
        else if (_activeSkill == Skill.Sol)
        {
            // Sol counts the whole damage, even if the target had less HP.
            Heal(striker, Math.Min(damage, MostDamage));
        }

        if (trait == WeaponTrait.StatusSword)
        {
            TryToInflictStatus(striker, target);
        }

        void Report(StrikeResult result, int lost)
        {
            _events.Add(new Struck(striker.Unit.Id, target.Unit.Id, result, lost));
            _events.AddRange(aftermath);
        }
    }

    private bool Hits(Side striker, Side target)
    {
        if (_activeSkill is Skill.Luna or Skill.Sol)
        {
            return true;
        }

        var unit = target.Unit;
        var miracle = target.Has(Skill.Miracle) && unit.IsMiracleReady && unit.Hp <= MiracleHp
            ? (MiracleHp + 1 - unit.Hp) * 10
            : 0;
        return Rolls(Math.Clamp(striker.Numbers.Hit - target.Numbers.Avoid - miracle, 0, CertainChance));
    }

    /// <summary>Only the player's weapons wear out. One that breaks does not strike again in the fight.</summary>
    private void WearOut(Side side, List<BattleEvent> aftermath)
    {
        var slot = side.Numbers.WeaponSlot!.Value;
        var carried = side.Unit.Inventory[slot];
        if (!side.CountsItems || carried.UsesLeft is not > 0)
        {
            return;
        }

        var left = carried with { UsesLeft = carried.UsesLeft - 1 };
        if (left.UsesLeft == 0)
        {
            if (carried.Item.BrokenItemId is not { } brokenId || !_items.TryGetValue(brokenId, out var broken))
            {
                throw new InvalidOperationException(
                    $"There is no item for what item {carried.Item.Id} becomes when it breaks. Run the extractor again, as the README says.");
            }

            left = left with { Item = broken, Unbroken = carried.Item };
            side.CanUseWeapon = false;
            aftermath.Add(new WeaponBroke(side.Unit.Id, slot));
        }

        side.Unit = side.Unit with
        {
            Inventory = side.Unit.Inventory.SetItem(slot, left),
            // A drained tome cannot stay equipped, but a broken weapon can.
            EquippedSlot = left.UsesLeft == 0 && carried.Item.Weapon!.Type >= WeaponType.Fire ? null : side.Unit.EquippedSlot,
        };
    }

    /// <summary>Takes the target's gold. Returns whether the thief looked and there was none.</summary>
    private static bool FindsNoGold(Side thief, Side target, List<BattleEvent> aftermath)
    {
        if (thief.Unit.Gold >= MostGold)
        {
            return false;
        }

        var gold = target.Unit.Gold;
        if (gold == 0)
        {
            return true;
        }

        target.Unit = target.Unit with { Gold = 0 };
        // What an enemy steals is lost.
        if (thief.HasRecord)
        {
            thief.Unit = thief.Unit with { Gold = Math.Min(thief.Unit.Gold + gold, MostGold) };
        }

        aftermath.Add(new GoldStolen(thief.Unit.Id, target.Unit.Id, gold));
        return false;
    }

    private void Heal(Side side, int amount)
    {
        var hp = Math.Min(side.Unit.Hp + amount, side.MaxHp);
        if (hp != side.Unit.Hp)
        {
            _events.Add(new UnitHealed(side.Unit.Id, side.Unit.Hp, hp, HealingSource.Strike, GoldPaid: 0));
            side.Unit = side.Unit with { Hp = hp };
        }
    }

    /// <summary>It is tried even on a target that was just defeated, which matters for the luck that follows.</summary>
    private void TryToInflictStatus(Side striker, Side target)
    {
        var status = (UnitStatus)striker.Carried!.Weapon!.AdditionalInfo;
        if (target.Unit.Status == status)
        {
            return;
        }

        // The original takes a negative chance for a huge one.
        var chance = StatusResistance - UnitStats.Resistance(target.Unit, _holyBlood).Total;
        if (!Rolls(chance < 0 ? CertainChance : chance))
        {
            return;
        }

        _entries++;
        var turns = LeastStatusTurns + _random.Below(StatusTurnOptions);
        if (target.Unit.Hp > 0)
        {
            target.Unit = target.Unit with { Status = status, StatusTurnsLeft = turns };
            _events.Add(new StatusInflicted(target.Unit.Id, status, turns));
        }
        else if (target.Unit.Status == UnitStatus.Captive)
        {
            // Without that status, nobody will find it among the prisoners.
            target.Unit = target.Unit with { Status = status };
        }
    }

    /// <summary>Unlike <see cref="Rolls"/>, does not use a number if the result is known.</summary>
    private bool Happens(int chance) => chance >= CertainChance || (chance >= 0 && Rolls(chance));

    private bool Rolls(int chance) => _random.Next() < chance;

    private bool Reaches(Side side) => side.Numbers.Weapon?.Weapon is { } weapon
        && _forecast.Distance >= weapon.MinRange
        && _forecast.Distance <= weapon.MaxRange;

    public static Defeat OutcomeOf(BattleUnit loser) =>
        UnitSkills.HasOfItsOwn(loser, Skill.Escape) ? Defeat.Escaped
        : UnitSkills.HasOfItsOwn(loser, Skill.PrisonerOfWar) ? Defeat.Captured
        : Defeat.Died;

    /// <summary>Counts a victory for the winner and its weapon. The original only does it for the player's.</summary>
    /// <param name="slot">Of the weapon it fought with.</param>
    public static BattleUnit CountVictory(BattleUnit winner, int slot)
    {
        if (winner.Army != ChapterData.PlayerArmy || !HasRecordOf(winner))
        {
            return winner;
        }

        var used = winner.Inventory[slot];
        return winner with
        {
            Wins = winner.Wins + 1,
            Inventory = winner.Inventory.SetItem(slot, used with { Kills = Math.Min(used.Kills + 1, MostKills) }),
        };
    }

    /// <summary>The original only keeps the uses, kills and stolen gold of the characters who can be the player's.</summary>
    private static bool HasRecordOf(BattleUnit unit) => unit.Character.Kind is CharacterKind.Static or CharacterKind.Child;

    /// <summary>One of the two in the fight, as it goes.</summary>
    private sealed class Side(BattleUnit unit, FighterForecast numbers)
    {
        private readonly HashSet<Skill> _skills = [.. Enum.GetValues<Skill>().Where(skill => UnitSkills.Has(unit, skill))];

        public BattleUnit Unit { get; set; } = unit;

        public FighterForecast Numbers => numbers;

        /// <summary>The item as it was when the fight began.</summary>
        public ItemData? Carried { get; } = numbers.WeaponSlot is { } slot ? unit.Inventory[slot].Item : null;

        public WeaponTrait? Trait => Carried?.Weapon?.Trait;

        public int MaxHp { get; } = UnitStats.MaxHp(unit);

        /// <summary>Changes if <see cref="Skill.Wrath"/> works.</summary>
        public int Critical { get; set; } = numbers.CriticalChance;

        /// <summary>Added to attack and defense by <see cref="Skill.Holy"/> or <see cref="Skill.Darkness"/>.</summary>
        public int SkillBonus { get; set; }

        /// <summary>The experience for its last strike that hit.</summary>
        public int Worth { get; set; }

        /// <summary>False without a weapon, if it broke, and if the other's weapon or silence prevents using it.</summary>
        public bool CanUseWeapon { get; set; } = numbers.WeaponSlot is not null;

        public bool IsArmed => CanUseWeapon && Unit.Status != UnitStatus.Sleep;

        public bool HasRecord => HasRecordOf(Unit);

        public bool CountsItems => HasRecord && Unit.Army == ChapterData.PlayerArmy;

        /// <summary>Whether it had a skill when the fight began, also from what it carries.</summary>
        public bool Has(Skill skill) => _skills.Contains(skill);
    }
}
