namespace Fe4.Core.Battle;

/// <summary>
/// What the player or the AI asks for. Nothing else changes a battle. A unit that is inside a castle, or that guards one and has
/// to move, goes out by the gate first, which must be free.
/// </summary>
public abstract record Order;

/// <summary>Moves a unit and ends its action.</summary>
/// <param name="Destination">Its own tile to stay in place.</param>
public sealed record WaitOrder(int UnitId, Tile Destination) : Order;

/// <summary>Moves a unit and makes it attack.</summary>
/// <param name="Destination">Its own tile to stay in place.</param>
/// <param name="Slot">The place in its inventory of the weapon to use, counted from 0.</param>
/// <param name="IsAssault">
/// Whether it fights between a castle and its gate, two tiles below. A weapon that reaches two tiles can also attack
/// without an assault.
/// </param>
public sealed record AttackOrder(int UnitId, Tile Destination, int Slot, int TargetId, bool IsAssault = false) : Order;

/// <summary>Moves a unit to a village and makes it take part of its gold. Only armies that are not the player's can.</summary>
/// <param name="Destination">The village's tile.</param>
public sealed record RaidOrder(int UnitId, Tile Destination) : Order;

/// <summary>
/// Moves a unit to the gate of an enemy castle that nobody guards, and its army takes it. Of the player's units, only lords can.
/// </summary>
/// <param name="Destination">The gate.</param>
public sealed record SeizeOrder(int UnitId, Tile Destination) : Order;

/// <summary>Moves one of the player's units to a village, which gives it its gold and closes.</summary>
/// <param name="Destination">The village's tile.</param>
public sealed record VisitVillageOrder(int UnitId, Tile Destination) : Order;

/// <summary>Moves a unit to its army's home castle and makes it go in.</summary>
/// <param name="Destination">The gate, or the unit's own tile if it guards the castle.</param>
public sealed record EnterCastleOrder(int UnitId, Tile Destination) : Order;

/// <summary>Moves a unit to a castle of its side that nobody guards, and makes it guard it.</summary>
/// <param name="Destination">The gate, or the castle's own tile if the unit is inside.</param>
public sealed record GuardCastleOrder(int UnitId, Tile Destination) : Order;

/// <summary>
/// Moves a unit next to another, or to the other side of the gate of the castle that one of them guards, and makes them talk.
/// </summary>
/// <param name="Destination">Its own tile to stay in place.</param>
public sealed record TalkOrder(int UnitId, Tile Destination, int TargetId) : Order;

/// <summary>
/// Moves one of the player's units to a castle of its side that is not its home, and makes it visit the town. Then it can use
/// the town's services, and go on with the movement that it had left. Visiting takes away its attack.
/// </summary>
/// <param name="Destination">The gate.</param>
public sealed record VisitCastleOrder(int UnitId, Tile Destination) : Order;

/// <summary>
/// Makes a unit in a town buy something at the secondhand shop. A unit is in a town if it is inside its home castle and has not
/// acted, or if it is visiting another.
/// </summary>
/// <param name="StockSlot">The place in <see cref="BattleState.SecondhandStock"/>, counted from 0.</param>
public sealed record BuyItemOrder(int UnitId, int StockSlot) : Order;

/// <summary>Makes a unit in a town sell something at the secondhand shop.</summary>
/// <param name="Slot">The place in its inventory, counted from 0.</param>
public sealed record SellItemOrder(int UnitId, int Slot) : Order;

/// <summary>Makes a unit in a town repair something, or as much of it as it can pay.</summary>
/// <param name="Slot">The place in its inventory, counted from 0.</param>
public sealed record RepairItemOrder(int UnitId, int Slot) : Order;

/// <summary>Makes a unit in a town leave something in its depot.</summary>
/// <param name="Slot">The place in its inventory, counted from 0.</param>
public sealed record StoreItemOrder(int UnitId, int Slot) : Order;

/// <summary>Makes a unit in a town take something from its depot.</summary>
/// <param name="StoredSlot">The place in <see cref="BattleUnit.StoredItems"/>, counted from 0.</param>
public sealed record TakeStoredItemOrder(int UnitId, int StoredSlot) : Order;

/// <summary>
/// Moves a unit next to another and makes it give all its gold, which ends its action. If both are inside the same castle,
/// nobody moves.
/// </summary>
/// <param name="Destination">Its own tile to stay in place.</param>
public sealed record GiveGoldOrder(int UnitId, Tile Destination, int TargetId) : Order;

/// <summary>
/// Moves a unit next to another and makes it heal it with a staff. If both are inside the same castle, nobody moves.
/// </summary>
/// <param name="Destination">Its own tile to stay in place.</param>
/// <param name="Slot">The place in its inventory of the staff, counted from 0.</param>
public sealed record HealOrder(int UnitId, Tile Destination, int Slot, int TargetId) : Order;

/// <summary>
/// Makes one of the player's units equip another weapon where it is. It does not end its action, and it can be given any number of
/// times, also during Canto and at the gate of the home castle. One that is inside must be able to go out or to guard.
/// </summary>
/// <param name="Slot">The place in its inventory of the weapon, counted from 0. See <see cref="Rules.Equipment.ChoicesOf"/>.</param>
public sealed record EquipOrder(int UnitId, int Slot) : Order;

/// <summary>Gives the turn to the next army.</summary>
public sealed record EndPhaseOrder : Order;

/// <summary>An order that the rules do not allow. The battle stays as it was.</summary>
public sealed class InvalidOrderException(string message) : Exception(message);
