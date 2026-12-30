using System.Collections.Immutable;
using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Rules;

/// <summary>A conversation that one of the player's units can still have.</summary>
/// <param name="TalkerId">Who has to start it. The other can only do it if there is another one the other way around.</param>
/// <param name="ListenerId">Of any army.</param>
/// <param name="IsOfChapter">Whether it is one of <see cref="ChapterEvents.Talks"/>, and not one that the talker wants.</param>
public sealed record PossibleTalk(int TalkerId, int ListenerId, bool IsOfChapter);

/// <summary>Who can talk with whom in the whole battle, however far they are.</summary>
public static class PossibleTalks
{
    /// <summary>
    /// Returns those that the player can start, now or in another turn: the talker may have acted, be asleep or have to go
    /// there first. Either of them may be inside a castle, but not locked up.
    /// </summary>
    /// <param name="events">They tell who has something to say.</param>
    public static ImmutableArray<PossibleTalk> Of(BattleState state, EventRunner events)
    {
        if (state.Outcome != BattleOutcome.Undecided)
        {
            return [];
        }

        var units = state.AllUnits.Where(unit => unit.Status != UnitStatus.Captive && !Castles.IsLockedUp(state, unit)).ToArray();
        return
        [
            .. from talker in units
               where talker.Army == ChapterData.PlayerArmy
               from listener in units
               where listener.Id != talker.Id && events.CanTalk(state, talker, listener)
               select new PossibleTalk(talker.Id, listener.Id, !EventRunner.WantsToTalk(talker, listener)),
        ];
    }
}
