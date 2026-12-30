using Fe4.Core.Battle;

namespace Fe4.Core.Rules;

/// <summary>
/// The battle as the player sees it while what an order did is shown, one event after another. The rules give all of it at once.
/// </summary>
public static class BattleOnMap
{
    /// <summary>
    /// Returns the battle once an event is seen. It only follows what decides where the units can go and attack: who is on the map
    /// and where, the statuses, the tiles and the owners of the castles. The rest stays as it was before the order.
    /// </summary>
    /// <param name="state">With all the events before this one.</param>
    public static BattleState After(BattleState state, BattleEvent happened) => happened switch
    {
        UnitMoved { Path: [.., var end] } moved => state.With(state.Unit(moved.UnitId) with { Position = end, InsideCastle = null }),
        UnitPlaced placed => state.With(state.Unit(placed.UnitId) with { Position = placed.Tile }),
        WentIntoCastle entered => state.With(state.Unit(entered.UnitId) with { InsideCastle = entered.Castle }),
        WentOutOfCastle sortie => state.With(state.Unit(sortie.UnitId) with { Position = sortie.Tile, InsideCastle = null }),
        UnitArrived arrived => state.WithArrival(arrived.Unit),
        UnitLeft left => Without(state, left.UnitId),
        // A prisoner is still in the battle, but no longer on the map.
        UnitDefeated defeated => Without(state, defeated.UnitId),
        StatusInflicted inflicted => state.With(
            state.Unit(inflicted.UnitId) with { Status = inflicted.Status, StatusTurnsLeft = inflicted.Turns }),
        StatusEnded ended => state.With(state.Unit(ended.UnitId) with { Status = UnitStatus.Healthy, StatusTurnsLeft = 0 }),
        MapChanged changed => state.WithTiles(changed.Change),
        CastleTaken taken => state.WithCastleOwner(taken.Castle, taken.Army),
        _ => state,
    };

    private static BattleState Without(BattleState state, int unitId) =>
        state.WithAllUnits(state.AllUnits.Where(unit => unit.Id != unitId));
}
