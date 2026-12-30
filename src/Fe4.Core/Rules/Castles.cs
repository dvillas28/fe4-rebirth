using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Rules;

/// <summary>How units go into castles and out of them.</summary>
public static class Castles
{
    /// <summary>How many tiles a castle takes at each side of the one where it is guarded.</summary>
    public const int SideReach = 1;

    /// <summary>The same above that tile. Below, it takes up to the gate.</summary>
    public const int UpperReach = 1;

    /// <summary>The classes of the player that can take castles: Knight Lord and Junior Lord.</summary>
    private static readonly int[] LordClasses = [6, 44];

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

    /// <summary>Whether a tile is part of the home castle of an army, and the castle is still its own.</summary>
    public static bool IsAtHome(BattleState state, Tile tile, int army) => state.HomeGateOf(army) is { } gate
        && state.IsOwnHomeGate(gate, army)
        && Covers(gate with { Y = gate.Y - BattleState.GateDistance }, tile);

    /// <summary>Returns the castle that a tile is part of, whoever has it and even if it is destroyed, or null if there is none.</summary>
    public static LocationData? On(BattleState state, Tile tile) => state.Locations.FirstOrDefault(
        place => place.Kind == LocationKind.Castle && Covers(new Tile(place.X, place.Y), tile));

    /// <summary>
    /// Whether a unit inside a castle can be asked to do something. Going out also needs the gate to be free, and guarding, that
    /// nobody else does.
    /// </summary>
    public static bool CanActInside(BattleState state, BattleUnit unit) => unit.InsideCastle is not null
        && unit.Army == state.ActiveArmy
        && !unit.HasActed
        && unit.Status != UnitStatus.Sleep
        && !IsLockedUp(state, unit)
        && state.Units.All(other => other.CantoMovement is null);

    /// <summary>Whether a unit is one of those that take castles for their army.</summary>
    internal static bool CanTake(BattleUnit unit) => unit.Army != ChapterData.PlayerArmy || LordClasses.Contains(unit.Class.Id);

    /// <summary>Returns the enemy castle that is open to a unit from where it is, or null if there is none.</summary>
    internal static LocationData? ToTake(BattleState state, BattleUnit unit) =>
        At(state, unit, Allegiance.Enemy) is { } castle && state.GuardOf(castle) is null ? castle : null;

    /// <summary>Returns the castle of a unit's side at whose gate it is, or null if there is none.</summary>
    internal static LocationData? OfSideAt(BattleState state, BattleUnit unit) =>
        At(state, unit, Allegiance.Own, Allegiance.Allied);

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

    /// <summary>Whether a tile is part of a castle: 3 tiles across, and 4 down to the row of the gate.</summary>
    /// <param name="castle">The tile where it is guarded.</param>
    private static bool Covers(Tile castle, Tile tile) => Math.Abs(tile.X - castle.X) <= SideReach
        && tile.Y >= castle.Y - UpperReach
        && tile.Y <= castle.Y + BattleState.GateDistance;

    /// <param name="relations">What the owner of the castle can be to the unit.</param>
    private static LocationData? At(BattleState state, BattleUnit unit, params ReadOnlySpan<Allegiance> relations)
    {
        foreach (var place in state.Locations)
        {
            if (place.Kind == LocationKind.Castle
                && BattleState.EntranceOf(place) == unit.Position
                && !state.DestroyedLocations.Contains(place.Id)
                && state.CastleOwners.TryGetValue(place.Id, out var owner)
                && relations.Contains(state.Armies[unit.Army].Relations[owner]))
            {
                return place;
            }
        }

        return null;
    }

    private static BattleUnit Inside(BattleState state, BattleUnit unit, int castle) => unit with
    {
        InsideCastle = castle,
        Position = BattleState.EntranceOf(state.Locations.First(place => place.Id == castle)),
    };
}
