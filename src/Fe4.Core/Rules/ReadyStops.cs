using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Rules;

/// <summary>A place to which a button takes the cursor.</summary>
/// <param name="Id">The number of the unit there, or <see cref="ReadyStops.Castle"/>.</param>
public readonly record struct ReadyStop(int Id, Tile Tile);

/// <summary>The places to which a button takes the cursor, one after another, so that the player does not forget anybody.</summary>
public static class ReadyStops
{
    /// <summary>Stands for the home castle, which comes after every unit.</summary>
    public const int Castle = int.MaxValue;

    /// <summary>
    /// Returns the next place with something left to do in the player's phase, or the one before with -1, and around at the ends.
    /// As in the original, first come the units on the map that can still move, in the order they joined the battle, and then the
    /// gate of the home castle, once, if anybody inside can do something. Null if there is nothing left.
    /// </summary>
    /// <param name="cursor">If one of the player's units is there, it goes on from it. The original does not look at it.</param>
    /// <param name="last">
    /// The number of the last unit chosen, which may have left the battle, or of the last stop. Otherwise it goes on from there. If
    /// null, it starts from the first one, or from the end with -1.
    /// </param>
    public static ReadyStop? NextTo(BattleState state, Tile cursor, int? last, int step)
    {
        var stops = In(state);
        if (stops.Count == 0)
        {
            return null;
        }

        // Whoever is at the gate does not count if the cursor went there for the castle, or it would never get past them.
        var isAtCastle = last == Castle && cursor == state.HomeGateOf(ChapterData.PlayerArmy);
        var from = !isAtCastle && state.UnitAt(cursor) is { Army: ChapterData.PlayerArmy } unit ? unit.Id : last;
        var index = step > 0
            ? stops.FindIndex(stop => from is null || stop.Id > from)
            : stops.FindLastIndex(stop => from is null || stop.Id < from);
        return stops[index >= 0 ? index : step > 0 ? 0 : stops.Count - 1];
    }

    /// <summary>Whether there is a place with something left to do, besides the one where the cursor is.</summary>
    public static bool HasOther(BattleState state, Tile cursor) => In(state).Any(stop => stop.Tile != cursor);

    /// <summary>All of them, in their order.</summary>
    private static List<ReadyStop> In(BattleState state)
    {
        var stops = state.Units
            .Where(unit => unit.Army == ChapterData.PlayerArmy && UnitChoices.CanAct(state, unit))
            .Select(unit => new ReadyStop(unit.Id, unit.Position))
            .OrderBy(stop => stop.Id)
            .ToList();
        var gate = state.HomeGateOf(ChapterData.PlayerArmy);
        if (gate is { } home && IsAnyoneReadyInside(state, home))
        {
            stops.Add(new ReadyStop(Castle, home));
        }

        return stops;
    }

    internal static bool IsAnyoneReadyInside(BattleState state, Tile gate) => Castles.IsAtHome(state, gate, ChapterData.PlayerArmy)
        && state.UnitsInside.Any(unit => unit.Army == ChapterData.PlayerArmy && Castles.CanActInside(state, unit));
}
