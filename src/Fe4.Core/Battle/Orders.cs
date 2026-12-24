namespace Fe4.Core.Battle;

/// <summary>What the player or the AI asks for. Nothing else changes a battle.</summary>
public abstract record Order;

/// <summary>Moves a unit and ends its action.</summary>
/// <param name="Destination">Its own tile to stay in place.</param>
public sealed record WaitOrder(int UnitId, Tile Destination) : Order;

/// <summary>Gives the turn to the next army.</summary>
public sealed record EndPhaseOrder : Order;

/// <summary>An order that the rules do not allow. The battle stays as it was.</summary>
public sealed class InvalidOrderException(string message) : Exception(message);
