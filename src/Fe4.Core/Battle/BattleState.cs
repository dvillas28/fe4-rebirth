using System.Collections.Immutable;
using Fe4.Core.Data;

namespace Fe4.Core.Battle;

/// <summary>A battlefield at one moment. It never changes: whatever happens gives a new one.</summary>
public sealed class BattleState
{
    /// <summary>The number of the player's army.</summary>
    public const int PlayerArmy = 0;

    private readonly ImmutableDictionary<int, BattleUnit> _unitsById;
    private readonly ImmutableDictionary<Tile, BattleUnit> _unitsByTile;

    /// <param name="armies">In the order of their numbers. The player's is the first.</param>
    /// <param name="openAreas">See <see cref="OpenAreas"/>. A chapter starts with all of them closed.</param>
    public BattleState(BattleMap map, IEnumerable<ArmyData> armies, IEnumerable<BattleUnit> units, int openAreas = 0)
    {
        Map = map;
        OpenAreas = openAreas;
        Armies = [.. armies];
        Units = [.. units];

        var byId = ImmutableDictionary.CreateBuilder<int, BattleUnit>();
        var byTile = ImmutableDictionary.CreateBuilder<Tile, BattleUnit>();
        foreach (var unit in Units)
        {
            var (x, y) = (unit.Position.X, unit.Position.Y);
            Require(byId.TryAdd(unit.Id, unit), $"The unit number {unit.Id} is repeated.");
            Require(map.Contains(unit.Position), $"Unit {unit.Id} is at ({x}, {y}), off the {map.Width}x{map.Height} map.");
            Require(
                unit.Army >= 0 && unit.Army < Armies.Length,
                $"Unit {unit.Id} belongs to army {unit.Army}, which does not exist.");
            Require(
                byTile.TryAdd(unit.Position, unit),
                $"Units {byTile.GetValueOrDefault(unit.Position)?.Id} and {unit.Id} are both at ({x}, {y}).");
        }

        _unitsById = byId.ToImmutable();
        _unitsByTile = byTile.ToImmutable();
    }

    public BattleMap Map { get; }

    /// <summary>The areas of the map where the player's units can stop, one per bit, as <see cref="BattleMap.AreasAt"/>.</summary>
    public int OpenAreas { get; }

    public ImmutableArray<ArmyData> Armies { get; }

    /// <summary>In the order they joined the battle.</summary>
    public ImmutableArray<BattleUnit> Units { get; }

    public BattleUnit Unit(int id) => _unitsById.TryGetValue(id, out var unit)
        ? unit
        : throw new ArgumentException($"There is no unit {id} in the battle.", nameof(id));

    public BattleUnit? UnitAt(Tile tile) => _unitsByTile.GetValueOrDefault(tile);

    /// <summary>What a unit's army is to another's. It decides who can fight and who lets whom through.</summary>
    public Allegiance RelationBetween(BattleUnit unit, BattleUnit other) => Armies[unit.Army].Relations[other.Army];

    /// <summary>Returns the battlefield with a unit in place of the one with its same number.</summary>
    public BattleState With(BattleUnit unit) => new(Map, Armies, Units.Replace(Unit(unit.Id), unit), OpenAreas);

    private static void Require(bool condition, string problem)
    {
        if (!condition)
        {
            throw new InvalidOperationException(problem);
        }
    }
}
