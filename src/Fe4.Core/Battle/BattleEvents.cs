using System.Collections.Immutable;
using Fe4.Core.Data;
using Fe4.Core.Rules;

namespace Fe4.Core.Battle;

/// <summary>Something that happened, for the game to show.</summary>
public abstract record BattleEvent;

public sealed record TurnStarted(int Turn) : BattleEvent;

/// <param name="IsAnnounced">Whether the original shows the army's name and plays its music.</param>
public sealed record PhaseStarted(int Army, bool IsAnnounced) : BattleEvent;

/// <param name="Path">Without the tile it left.</param>
public sealed record UnitMoved(int UnitId, ImmutableArray<Tile> Path) : BattleEvent;

public sealed record ActionEnded(int UnitId) : BattleEvent;

/// <summary>
/// The unit can move again, and then do anything but attack or use staves: wait, talk, visit a village, and take, enter or guard a castle.
/// </summary>
public sealed record CantoStarted(int UnitId) : BattleEvent;

/// <summary>
/// The unit is at the gate of its army's home castle, where it cannot stay. It needs an <see cref="EnterCastleOrder"/> or a
/// <see cref="GuardCastleOrder"/>.
/// </summary>
public sealed record StoppedAtHomeGate(int UnitId) : BattleEvent;

/// <summary>The unit is no longer on the map, but inside a castle.</summary>
/// <param name="Castle">The number of its location.</param>
public sealed record WentIntoCastle(int UnitId, int Castle) : BattleEvent;

/// <summary>The unit was inside a castle and is now on the map.</summary>
/// <param name="Tile">The gate, or the castle's own tile if it goes straight to guard it.</param>
public sealed record WentOutOfCastle(int UnitId, Tile Tile) : BattleEvent;

/// <summary>What follows, until the attacker ends its action or starts Canto, is the fight.</summary>
public sealed record FightStarted(BattleForecast Forecast) : BattleEvent;

/// <param name="Skill">One of the sword skills: Astra, Luna, Sol, Holy or Darkness.</param>
public sealed record SkillActivated(int UnitId, Skill Skill) : BattleEvent;

/// <param name="HpLost">What the target had, if it was less than the damage.</param>
public sealed record Struck(int UnitId, int TargetId, StrikeResult Result, int HpLost) : BattleEvent;

public enum StrikeResult
{
    Missed,

    /// <summary>Stopped by <see cref="Skill.Pavise"/>.</summary>
    Blocked,
    Hit,
    Critical,
}

/// <param name="Village">The number of its location.</param>
/// <param name="GoldLost">What the raid took from it.</param>
public sealed record VillageRaided(int UnitId, int Village, int GoldLost, int GoldLeft) : BattleEvent;

/// <summary>A village gave its gold and closed.</summary>
/// <param name="Village">The number of its location.</param>
/// <param name="Gold">All that the village had. The unit may keep less.</param>
public sealed record VillageClosed(int UnitId, int Village, int Gold) : BattleEvent;

/// <summary>The unit is in the town of a castle that is not its home. It can still move afterwards.</summary>
/// <param name="Castle">The number of its location.</param>
public sealed record CastleVisited(int UnitId, int Castle) : BattleEvent;

public sealed record ItemBought(int UnitId, InventoryItem Item, int Price) : BattleEvent;

/// <param name="Price">What it is worth. The unit may keep less.</param>
public sealed record ItemSold(int UnitId, InventoryItem Item, int Price) : BattleEvent;

/// <param name="Slot">The place in the unit's inventory, counted from 0.</param>
/// <param name="Uses">Those it got back.</param>
public sealed record ItemRepaired(int UnitId, int Slot, int Uses, int Price) : BattleEvent;

/// <summary>The unit left something in its depot.</summary>
public sealed record ItemStored(int UnitId, InventoryItem Item) : BattleEvent;

/// <summary>The unit took something from its depot.</summary>
public sealed record StoredItemTaken(int UnitId, InventoryItem Item) : BattleEvent;

/// <param name="Amount">What the target kept. The rest went back to the unit.</param>
public sealed record GoldGiven(int UnitId, int TargetId, int Amount) : BattleEvent;

/// <summary>The player took the castle where the unit was a prisoner. It is now inside its army's home castle, healed.</summary>
public sealed record CaptiveFreed(int UnitId) : BattleEvent;

/// <param name="UnitId">Null if it was an event of the chapter.</param>
/// <param name="Castle">The number of its location.</param>
/// <param name="Army">The one that has it now.</param>
public sealed record CastleTaken(int? UnitId, int Castle, int Army) : BattleEvent;

/// <summary>Some tiles of the map were replaced.</summary>
public sealed record MapChanged(TileChange Change) : BattleEvent;

/// <param name="Location">The number of the castle or village.</param>
public sealed record LocationDestroyed(int Location) : BattleEvent;

/// <param name="Amount">All that the target had. The thief may keep less.</param>
public sealed record GoldStolen(int UnitId, int TargetId, int Amount) : BattleEvent;

/// <summary>A weapon or a staff ran out of uses.</summary>
/// <param name="Slot">The place in the inventory, counted from 0.</param>
public sealed record WeaponBroke(int UnitId, int Slot) : BattleEvent;

public sealed record StatusInflicted(int UnitId, UnitStatus Status, int Turns) : BattleEvent;

/// <summary>The unit is no longer on the battlefield.</summary>
public sealed record UnitDefeated(int UnitId, int DefeatedBy, Defeat Outcome) : BattleEvent;

public enum Defeat
{
    Died,
    Captured,
    Escaped,
}

/// <param name="Amount">Without what the last level leaves over.</param>
public sealed record ExperienceGained(int UnitId, int Amount) : BattleEvent;

/// <param name="Level">The new one.</param>
/// <param name="Gains">What each stat of its own went up.</param>
public sealed record LevelGained(int UnitId, int Level, Stats Gains) : BattleEvent;

/// <summary>A unit got what the enemy it defeated had.</summary>
public sealed record ItemObtained(int UnitId, ItemData Item) : BattleEvent;

/// <summary>What follows, until the unit learns, is what the staff did.</summary>
/// <param name="Slot">The place in the unit's inventory, counted from 0.</param>
public sealed record StaffUsed(int UnitId, int Slot, int TargetId) : BattleEvent;

/// <param name="GoldPaid">0 if it was free.</param>
public sealed record UnitHealed(int UnitId, int HpBefore, int HpAfter, HealingSource Source, int GoldPaid) : BattleEvent;

/// <param name="GoldEarned">0 unless it was a <see cref="UnitStatus.Freelancer"/> that ended its time.</param>
public sealed record StatusEnded(int UnitId, UnitStatus Status, int GoldEarned) : BattleEvent;

public enum HealingSource
{
    Church,
    Recover,
    GuardedCastle,
    InsideCastle,
    Renewal,

    /// <summary>The end of <see cref="UnitStatus.Cured"/>.</summary>
    Cured,

    /// <summary>A strike of its own, with <see cref="Skill.Sol"/> or a weapon that drains.</summary>
    Strike,

    /// <summary>What another unit did with a staff.</summary>
    Staff,
}

/// <summary>An event of the chapter brought a unit.</summary>
/// <param name="Walk">How it goes to its tile. Null if it just appears.</param>
public sealed record UnitArrived(BattleUnit Unit, ArrivalWalk? Walk) : BattleEvent;

/// <summary>The unit is no longer on the battlefield, but nobody defeated it.</summary>
public sealed record UnitLeft(int UnitId) : BattleEvent;

/// <summary>A unit is on another tile without walking: it goes to guard a castle, or an event of the chapter put it there.</summary>
public sealed record UnitPlaced(int UnitId, Tile Tile) : BattleEvent;

/// <summary>What follows, until <see cref="ChapterEventEnded"/>, is one event of the chapter. None is inside another.</summary>
public sealed record ChapterEventStarted : BattleEvent;

public sealed record ChapterEventEnded : BattleEvent;

/// <summary>An event of the chapter shows something, which does not change the battle.</summary>
public sealed record SceneShown(StageStep Step) : BattleEvent;

/// <summary>It is always the last one.</summary>
public sealed record BattleEnded(BattleOutcome Outcome) : BattleEvent;

/// <summary>A battle after an order, and what happened on the way, in order.</summary>
public sealed record OrderResult(BattleState State, ImmutableArray<BattleEvent> Events);
