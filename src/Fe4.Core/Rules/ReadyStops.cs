using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Rules;

/// <summary>The places to which a button takes the cursor, one after another, so that the player does not forget anybody.</summary>
public static class ReadyStops
{
    /// <summary>
    /// Returns the next place with something left to do in the player's phase, or the one before with -1, and around at the ends.
    /// As in the original, first come the units on the map that can still move, in the order they joined the battle, and then the
    /// gate of the home castle, once, if anybody inside can do something. Null if there is nothing left.
    /// </summary>
    /// <param name="cursor">If one of the player's units is there, it goes on from it. The original does not look at it.</param>
    /// <param name="lastUnitId">
    /// The one it goes on from otherwise, which may have left the battle. If null, it starts from the first one, or from the end with -1.
    /// </param>
    public static Tile? NextTo(BattleState state, Tile cursor, int? lastUnitId, int step)
    {
        // The castle comes after everybody.
        const int castle = int.MaxValue;
        var stops = state.Units
            .Where(unit => unit.Army == ChapterData.PlayerArmy && UnitChoices.CanAct(state, unit))
            .Select(unit => (Order: unit.Id, Tile: unit.Position))
            .OrderBy(stop => stop.Order)
            .ToList();
        var gate = state.HomeGateOf(ChapterData.PlayerArmy);
        // With someone at the gate, the castle cannot be opened from there.
        if (gate is { } home && state.UnitAt(home) is null && IsAnyoneReadyInside(state, home))
        {
            stops.Add((castle, home));
        }

        if (stops.Count == 0)
        {
            return null;
        }

        var from = state.UnitAt(cursor) is { Army: ChapterData.PlayerArmy } unit ? unit.Id
            : cursor == gate ? castle
            : lastUnitId;
        var index = step > 0
            ? stops.FindIndex(stop => from is null || stop.Order > from)
            : stops.FindLastIndex(stop => from is null || stop.Order < from);
        return stops[index >= 0 ? index : step > 0 ? 0 : stops.Count - 1].Tile;
    }

    private static bool IsAnyoneReadyInside(BattleState state, Tile gate) => Castles.IsAtHome(state, gate, ChapterData.PlayerArmy)
        && state.UnitsInside.Any(unit => unit.Army == ChapterData.PlayerArmy && Castles.CanActInside(state, unit));
}
