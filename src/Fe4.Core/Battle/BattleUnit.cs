using System.Collections.Immutable;
using Fe4.Core.Data;

namespace Fe4.Core.Battle;

/// <summary>A unit on the battlefield. It never changes: an order replaces it with another.</summary>
public sealed record BattleUnit
{
    /// <summary>Its own number in the battle, because many enemies share a character.</summary>
    public required int Id { get; init; }

    public required CharacterData Character { get; init; }

    /// <summary>Starts as the character's, and changes with a promotion.</summary>
    public required ClassData Class { get; init; }

    public required int Level { get; init; }

    /// <summary>Towards the next level, which takes 100. The original only counts that of the player's units.</summary>
    public int Experience { get; init; }

    /// <summary>Added to the class's. Null for a generic enemy, whose stats come from its class and level.</summary>
    public Stats? PersonalStats { get; init; }

    public required int Hp { get; init; }

    /// <summary>The number of its army in the chapter.</summary>
    public required int Army { get; init; }

    /// <summary>Inside a castle, it is the gate, by which it goes out.</summary>
    public required Tile Position { get; init; }

    /// <summary>The number of the castle it is inside of. Null if it is on the map.</summary>
    public int? InsideCastle { get; init; }

    /// <summary>
    /// The number of the castle whose town it is using, while it stands at the gate. Null if it is not visiting any. In its
    /// army's home castle it is inside instead.
    /// </summary>
    public int? VisitedCastle { get; init; }

    public ImmutableArray<InventoryItem> Inventory { get; init; } = [];

    /// <summary>What it left in the depot, by <see cref="InventoryItem.Number"/>. The depot is its own and the same in every town.</summary>
    public ImmutableArray<InventoryItem> StoredItems { get; init; } = [];

    /// <summary>The place in the inventory of the equipped weapon, counted from 0. Null if there is none.</summary>
    public int? EquippedSlot { get; init; }

    /// <summary>Whether it already acted in its army's phase.</summary>
    public bool HasActed { get; init; }

    /// <summary>What it can still move after attacking or visiting a castle, in tenths. Null if it does not have a second move pending.</summary>
    public int? CantoMovement { get; init; }

    /// <summary>
    /// Whether it ended an action at the gate of its army's home castle, where nobody stays: all that is left for it is to go
    /// in or guard.
    /// </summary>
    public bool MustLeaveGate { get; init; }

    /// <summary>
    /// Whether a strike left it with 10 HP or less since the turn began, which is when <see cref="Skill.Miracle"/> works.
    /// </summary>
    public bool IsMiracleReady { get; init; }

    /// <summary>How many it has defeated. The original only counts those of the player's units.</summary>
    public int Wins { get; init; }

    public int Gold { get; init; }

    public UnitStatus Status { get; init; }

    /// <summary>0 if the status does not end by itself.</summary>
    public int StatusTurnsLeft { get; init; }

    public bool IsLeader { get; init; }

    /// <summary>Which of its army's plans it follows, as a raw number. Null if the original gives none.</summary>
    public int? Ai { get; init; }

    /// <summary>The effective deployment slot. Group entries with an unspecified slot use 31. Individual arrivals can have no slot.</summary>
    public int? Formation { get; init; }

    /// <summary>The ID of the character it is in love with. Null if there is none.</summary>
    public int? LoverId { get; init; }

    /// <summary>
    /// The ID of the character it can start a conversation with, once. Null if there is none. Conversations that depend on
    /// the chapter are apart, in <see cref="ChapterEvents.Talks"/>.
    /// </summary>
    public int? TalkTargetId { get; init; }

    public ItemData? EquippedWeapon => EquippedSlot is { } slot ? Inventory[slot].Item : null;
}
