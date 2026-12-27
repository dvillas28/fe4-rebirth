using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Rules;

/// <summary>What happens to castles and villages.</summary>
internal static class Places
{
    /// <summary>Returns the village on a tile, or null if there is none or nobody can use it any more.</summary>
    public static LocationData? OpenVillageAt(BattleState state, Tile tile) => state.Locations.FirstOrDefault(
        place => state.IsOpenVillage(place) && BattleState.EntranceOf(place) == tile);

    /// <summary>
    /// Gives a castle to an army. If it was the home of the one that had it, all of its units leave, and if that one was the
    /// player's, the battle is lost.
    /// </summary>
    /// <param name="takenBy">The number of a unit, or null if it was an event of the chapter.</param>
    public static BattleState Take(
        BattleState state, LocationData castle, int army, int? takenBy, ICollection<BattleEvent> events)
    {
        int? loser = state.CastleOwners.TryGetValue(castle.Id, out var owner) && owner != army ? owner : null;
        events.Add(new CastleTaken(takenBy, castle.Id, army));
        var after = state.WithCastleOwner(castle.Id, army);
        var isHome = loser is { } old && state.Armies[old].HomeCastle == castle.Id;
        return (loser, isHome) switch
        {
            (null, _) => after,
            (ChapterData.PlayerArmy, true) => after.WithOutcome(BattleOutcome.Lost),
            (ChapterData.PlayerArmy, false) => Destroy(after, castle, events),
            (_, true) => after.AllUnits.Where(unit => unit.Army == loser).Aggregate(after, (left, unit) => Remove(left, unit, events)),
            _ => after,
        };
    }

    public static BattleState Destroy(BattleState state, LocationData place, ICollection<BattleEvent> events)
    {
        var after = Damage(state.WithDestroyed(place.Id), place, raidsLeft: 0, events);
        events.Add(new LocationDestroyed(place.Id));
        return after;
    }

    /// <summary>Changes the map as a place gets damaged.</summary>
    /// <param name="raidsLeft">How many more it would take to destroy it.</param>
    public static BattleState Damage(BattleState state, LocationData place, int raidsLeft, ICollection<BattleEvent> events)
    {
        if (place.Damage is not { } damage)
        {
            return state;
        }

        var change = damage[^(raidsLeft + 1)];
        events.Add(new MapChanged(change));
        return state.WithTiles(change);
    }

    /// <summary>Takes a unit off the battlefield, from the map or a castle, without a defeat.</summary>
    public static BattleState Remove(BattleState state, BattleUnit unit, ICollection<BattleEvent> events)
    {
        events.Add(new UnitLeft(unit.Id));
        return state.WithAllUnits(state.AllUnits.Where(other => other.Id != unit.Id));
    }
}
