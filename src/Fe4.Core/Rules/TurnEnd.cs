using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Rules;

/// <summary>When the player has nothing left to do in the turn. The original does not look at it: only the menu ends the turn.</summary>
public static class TurnEnd
{
    /// <summary>
    /// Whether, in the player's phase, someone can still act on the map or inside the home castle. Whoever guards a castle does not
    /// count, because staying there is what they are for, unless they attacked and still have to finish their second move. The town
    /// needs nothing else: it is only for who can act.
    /// </summary>
    public static bool IsAnyoneLeft(BattleState state) =>
        state.Units.Any(unit => unit.Army == ChapterData.PlayerArmy
            && UnitChoices.CanAct(state, unit)
            && (unit.CantoMovement is not null || !state.IsGuarding(unit)))
        || (state.HomeGateOf(ChapterData.PlayerArmy) is { } gate && ReadyStops.IsAnyoneReadyInside(state, gate));
}
