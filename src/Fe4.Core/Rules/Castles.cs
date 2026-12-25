using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Rules;

/// <summary>How units go into castles and out of them.</summary>
public static class Castles
{
    /// <summary>
    /// Returns the battle with a unit at the gate of the castle that it is inside of or guards, from where it can move with all
    /// its movement. Null if it is in none, it is locked up, or someone is at the gate.
    /// </summary>
    public static BattleState? GoOut(BattleState state, BattleUnit unit)
    {
        Tile? gate = unit.InsideCastle is not null ? IsLockedUp(state, unit) ? null : unit.Position
            : state.IsGuarding(unit) ? unit.Position with { Y = unit.Position.Y + BattleState.GateDistance }
            : null;
        return gate is { } tile && state.UnitAt(tile) is null
            ? state.With(unit with { Position = tile, InsideCastle = null })
            : null;
    }

    /// <summary>
    /// Whether a unit is inside a castle that it cannot leave: it is a prisoner, or was one until the status that it had before
    /// ended. The original only takes units out of the home castle of their army.
    /// </summary>
    public static bool IsLockedUp(BattleState state, BattleUnit unit) => unit.InsideCastle is { } castle
        && (unit.Status == UnitStatus.Captive || castle != state.Armies[unit.Army].HomeCastle);

    /// <summary>Puts a unit inside a castle, wherever it is.</summary>
    internal static BattleState GoIn(BattleState state, BattleUnit unit, int castle, ICollection<BattleEvent> events)
    {
        events.Add(new WentIntoCastle(unit.Id, castle));
        return state.With(Inside(state, unit, castle));
    }

    /// <summary>Locks up a prisoner. The original always takes them to the last castle of the chapter.</summary>
    internal static BattleState Capture(BattleState state, BattleUnit prisoner)
    {
        var castle = state.Locations.LastOrDefault(place => place.Kind == LocationKind.Castle)
            ?? throw new InvalidOperationException($"Unit {prisoner.Id} is a prisoner, but there is no castle to take it to.");
        return state.With(Inside(state, prisoner, castle.Id));
    }

    /// <summary>Returns the first prisoner of a castle, or null if there is none.</summary>
    internal static BattleUnit? CaptiveOf(BattleState state, int castle) =>
        state.UnitsInside.FirstOrDefault(unit => unit.InsideCastle == castle && unit.Status == UnitStatus.Captive);

    /// <summary>Sends a prisoner to the home of its army, healed. It can act at once.</summary>
    internal static BattleState Free(BattleState state, BattleUnit prisoner, ICollection<BattleEvent> events)
    {
        var home = state.Armies[prisoner.Army].HomeCastle
            ?? throw new InvalidOperationException($"Army {prisoner.Army} has no castle for unit {prisoner.Id}, which is free now.");
        var free = Inside(state, prisoner, home) with { Status = UnitStatus.Healthy, StatusTurnsLeft = 0, HasActed = false };
        events.Add(new CaptiveFreed(prisoner.Id));
        return state.With(free with { Hp = UnitStats.MaxHp(free) });
    }

    private static BattleUnit Inside(BattleState state, BattleUnit unit, int castle) => unit with
    {
        InsideCastle = castle,
        Position = BattleState.EntranceOf(state.Locations.First(place => place.Id == castle)),
    };
}
