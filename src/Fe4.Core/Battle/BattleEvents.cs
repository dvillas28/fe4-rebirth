using System.Collections.Immutable;

namespace Fe4.Core.Battle;

/// <summary>Something that happened, for the game to show.</summary>
public abstract record BattleEvent;

public sealed record TurnStarted(int Turn) : BattleEvent;

/// <param name="IsAnnounced">Whether the original shows the army's name and plays its music.</param>
public sealed record PhaseStarted(int Army, bool IsAnnounced) : BattleEvent;

/// <param name="Path">Without the tile it left.</param>
public sealed record UnitMoved(int UnitId, ImmutableArray<Tile> Path) : BattleEvent;

public sealed record ActionEnded(int UnitId) : BattleEvent;

/// <param name="GoldPaid">0 if it was free.</param>
public sealed record UnitHealed(int UnitId, int HpBefore, int HpAfter, HealingSource Source, int GoldPaid) : BattleEvent;

/// <param name="GoldEarned">0 unless it was a <see cref="UnitStatus.Freelancer"/> that ended its time.</param>
public sealed record StatusEnded(int UnitId, UnitStatus Status, int GoldEarned) : BattleEvent;

public enum HealingSource
{
    Church,
    Recover,
    GuardedCastle,
    Renewal,

    /// <summary>The end of <see cref="UnitStatus.Cured"/>.</summary>
    Cured,
}

/// <summary>A battle after an order, and what happened on the way, in order.</summary>
public sealed record OrderResult(BattleState State, ImmutableArray<BattleEvent> Events);
