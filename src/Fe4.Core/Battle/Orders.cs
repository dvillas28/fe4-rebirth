namespace Fe4.Core.Battle;

/// <summary>What the player or the AI asks for. Nothing else changes a battle.</summary>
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

/// <summary>Moves a unit to the gate of an enemy castle that nobody guards, and its army takes it.</summary>
/// <param name="Destination">The gate.</param>
public sealed record SeizeOrder(int UnitId, Tile Destination) : Order;

/// <summary>
/// Moves a unit next to another, or to the other side of the gate of the castle that one of them guards, and makes them talk.
/// </summary>
/// <param name="Destination">Its own tile to stay in place.</param>
public sealed record TalkOrder(int UnitId, Tile Destination, int TargetId) : Order;

/// <summary>Gives the turn to the next army.</summary>
public sealed record EndPhaseOrder : Order;

/// <summary>An order that the rules do not allow. The battle stays as it was.</summary>
public sealed class InvalidOrderException(string message) : Exception(message);
