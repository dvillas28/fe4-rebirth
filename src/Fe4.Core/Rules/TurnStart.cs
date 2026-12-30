using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Rules;

/// <summary>What happens to the units when a turn or a phase begins.</summary>
public static class TurnStart
{
    internal const int ChurchTerrain = 22;
    private const int GoldPerHp = 5;
    private const int CastleHealingPercent = 20;
    private const int MostHealing = 80;
    private const int FreelancerPay = 3000;
    internal const int MostGold = 50000;

    /// <summary>Counts down the status of every unit, without a reward if it ends here, and calms Miracle.</summary>
    internal static BattleState BeginTurn(BattleState state, ICollection<BattleEvent> events)
    {
        // The original goes from the last army to the first.
        var counted = state.AllUnits
            .OrderByDescending(unit => unit.Army)
            .Select(unit => CountDown(unit, events, out _) with { IsMiracleReady = false })
            .ToDictionary(unit => unit.Id);
        return state.WithAllUnits([.. state.AllUnits.Select(unit => counted[unit.Id])]);
    }

    /// <summary>Heals the units of the active army, and counts down again the statuses that give a reward.</summary>
    internal static BattleState BeginPhase(BattleState state, IRandomNumbers random, ICollection<BattleEvent> events) =>
        state.WithAllUnits(
        [
            .. state.AllUnits.Select(unit => unit.Army == state.ActiveArmy
                ? BeginPhase(state, unit, random, events)
                : unit),
        ]);

    private static BattleUnit BeginPhase(
        BattleState state, BattleUnit unit, IRandomNumbers random, ICollection<BattleEvent> events)
    {
        switch (unit.Status)
        {
            case UnitStatus.Captive:
                return unit;
            case UnitStatus.Cured:
                var cured = CountDown(unit, events, out var isOver);
                return isOver
                    ? WithHp(cured, UnitStats.MaxHp(cured), HealingSource.Cured, goldPaid: 0, events)
                    : cured;
            case UnitStatus.Freelancer:
                return CountDown(unit, events, out _, FreelancerPay);
            default:
                return Heal(state, unit, random, events);
        }
    }

    private static BattleUnit CountDown(
        BattleUnit unit, ICollection<BattleEvent> events, out bool isOver, int pay = 0)
    {
        isOver = unit.StatusTurnsLeft == 1;
        if (!isOver)
        {
            return unit with { StatusTurnsLeft = Math.Max(unit.StatusTurnsLeft - 1, 0) };
        }

        var gold = Math.Min(unit.Gold + pay, MostGold);
        events.Add(new StatusEnded(unit.Id, unit.Status, gold - unit.Gold));
        return unit with { Status = UnitStatus.Healthy, StatusTurnsLeft = 0, Gold = gold };
    }

    /// <summary>Uses only the first source that the unit has and can pay.</summary>
    private static BattleUnit Heal(
        BattleState state, BattleUnit unit, IRandomNumbers random, ICollection<BattleEvent> events)
    {
        var maxHp = UnitStats.MaxHp(unit);
        if (unit.Hp >= maxHp)
        {
            return unit;
        }

        if (unit.InsideCastle is null && state.Map.TerrainAt(unit.Position) == ChurchTerrain && CanPay(unit))
        {
            return HealForGold(maxHp - unit.Hp, HealingSource.Church);
        }

        if (UnitSkills.Has(unit, Skill.Recover))
        {
            return HealBy(maxHp, HealingSource.Recover, goldPaid: 0);
        }

        // The original rounds twice.
        var fromCastle = maxHp * 256 / 100 * CastleHealingPercent / 256;
        if (unit.InsideCastle is not null && CanPay(unit))
        {
            return Pays(unit)
                ? HealForGold(fromCastle, HealingSource.InsideCastle)
                : HealBy(maxHp, HealingSource.InsideCastle, goldPaid: 0);
        }

        if (unit.InsideCastle is null && state.IsGuarding(unit) && CanPay(unit))
        {
            return HealForGold(fromCastle, HealingSource.GuardedCastle);
        }

        return UnitSkills.Has(unit, Skill.Renewal)
            ? HealBy(5 + random.Below(6), HealingSource.Renewal, goldPaid: 0)
            : unit;

        BattleUnit HealForGold(int amount, HealingSource source)
        {
            if (!Pays(unit))
            {
                return HealBy(amount, source, goldPaid: 0);
            }

            // It pays for the whole amount, even if it needs less.
            var affordable = Math.Min(amount, unit.Gold / GoldPerHp);
            return HealBy(affordable, source, affordable * GoldPerHp);
        }

        BattleUnit HealBy(int amount, HealingSource source, int goldPaid) =>
            WithHp(unit, Math.Min(unit.Hp + Math.Min(amount, MostHealing), maxHp), source, goldPaid, events);
    }

    private static bool CanPay(BattleUnit unit) => !Pays(unit) || unit.Gold >= GoldPerHp;

    private static bool Pays(BattleUnit unit) => unit.Army == ChapterData.PlayerArmy;

    private static BattleUnit WithHp(
        BattleUnit unit, int hp, HealingSource source, int goldPaid, ICollection<BattleEvent> events)
    {
        if (hp != unit.Hp)
        {
            events.Add(new UnitHealed(unit.Id, unit.Hp, hp, source, goldPaid));
        }

        return unit with { Hp = hp, Gold = unit.Gold - goldPaid };
    }
}
