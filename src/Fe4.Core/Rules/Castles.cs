using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Rules;

/// <summary>How units go into castles and out of them.</summary>
public static class Castles
{
    /// <summary>
    /// Returns the battle with a unit at the gate of the castle that it is inside of or guards, from where it can move with all
    /// its movement. Null if it is in none, it is a prisoner, or someone is at the gate.
    /// </summary>
    public static BattleState? GoOut(BattleState state, BattleUnit unit)
    {
        Tile? gate = unit.InsideCastle is not null ? unit.Status == UnitStatus.Captive ? null : unit.Position
            : state.IsGuarding(unit) ? unit.Position with { Y = unit.Position.Y + BattleState.GateDistance }
            : null;
        return gate is { } tile && state.UnitAt(tile) is null
            ? state.With(unit with { Position = tile, InsideCastle = null })
            : null;
    }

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

    /// <summary>Sends the prisoners of a castle to the home of their army, healed. They can act at once.</summary>
    internal static BattleState FreeCaptives(BattleState state, int castle, ICollection<BattleEvent> events)
    {
        foreach (var unit in state.UnitsInside.Where(unit => unit.InsideCastle == castle && unit.Status == UnitStatus.Captive))
        {
            var home = state.Armies[unit.Army].HomeCastle
                ?? throw new InvalidOperationException($"Army {unit.Army} has no castle for unit {unit.Id}, which is free now.");
            var free = Inside(state, unit, home) with { Status = UnitStatus.Healthy, StatusTurnsLeft = 0, HasActed = false };
            events.Add(new CaptiveFreed(unit.Id));
            state = state.With(free with { Hp = UnitStats.MaxHp(free) });
        }

        return state;
    }

    private static BattleUnit Inside(BattleState state, BattleUnit unit, int castle) => unit with
    {
        InsideCastle = castle,
        Position = BattleState.EntranceOf(state.Locations.First(place => place.Id == castle)),
    };
}
