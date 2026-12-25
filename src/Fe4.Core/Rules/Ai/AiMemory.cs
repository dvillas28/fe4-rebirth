namespace Fe4.Core.Rules.Ai;

/// <summary>What <see cref="ArmyAi"/> remembers between phases, because the original does not always set it again.</summary>
/// <param name="DestinationRows">The row where the last unit in each place of a group was going.</param>
/// <param name="AttackTerrain">The terrain of the last tile that a unit considered attacking from.</param>
public sealed record AiMemory(int[] DestinationRows, int AttackTerrain);
