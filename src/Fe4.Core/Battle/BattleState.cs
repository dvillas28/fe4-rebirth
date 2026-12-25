using System.Collections.Immutable;
using Fe4.Core.Data;

namespace Fe4.Core.Battle;

/// <summary>A battlefield at one moment. It never changes: whatever happens gives a new one.</summary>
public sealed class BattleState
{
    /// <summary>How far below a castle its gate is. The castle's own tile is where a unit stands to guard it.</summary>
    private const int GateDistance = 2;

    private readonly ImmutableDictionary<int, BattleUnit> _unitsById;
    private readonly ImmutableDictionary<Tile, BattleUnit> _unitsByTile;

    /// <param name="armies">In the order of their numbers. The player's is the first.</param>
    /// <param name="openAreas">See <see cref="OpenAreas"/>. A chapter starts with all of them closed.</param>
    /// <param name="castleOwners">See <see cref="CastleOwners"/>. If null, each army has its home castle, as chapters start.</param>
    /// <param name="takenDrops">See <see cref="TakenDrops"/>. If null, none.</param>
    /// <param name="turn">See <see cref="Turn"/>.</param>
    /// <param name="activeArmy">See <see cref="ActiveArmy"/>.</param>
    public BattleState(
        BattleMap map,
        IEnumerable<ArmyData> armies,
        IEnumerable<BattleUnit> units,
        IEnumerable<LocationData>? locations = null,
        int openAreas = 0,
        ImmutableDictionary<int, int>? castleOwners = null,
        ImmutableHashSet<int>? takenDrops = null,
        int turn = 0,
        int activeArmy = ChapterData.PlayerArmy)
    {
        Map = map;
        Locations = [.. locations ?? []];
        Turn = turn;
        ActiveArmy = activeArmy;
        OpenAreas = openAreas;
        Armies = [.. armies];
        Units = [.. units];
        CastleOwners = castleOwners ?? HomeCastles(Armies);
        TakenDrops = takenDrops ?? [];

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

    /// <summary>Castles and villages.</summary>
    public ImmutableArray<LocationData> Locations { get; }

    /// <summary>The army that has each castle, by their numbers. A castle that nobody has is not here.</summary>
    public ImmutableDictionary<int, int> CastleOwners { get; }

    /// <summary>
    /// The items that the player already got from defeating someone, by their <see cref="CharacterData.DropId"/>. Nobody
    /// gives them again.
    /// </summary>
    public ImmutableHashSet<int> TakenDrops { get; }

    /// <summary>Counted from 1. 0 if the battle has not begun.</summary>
    public int Turn { get; }

    /// <summary>The army whose phase it is, by its number.</summary>
    public int ActiveArmy { get; }

    public ImmutableArray<ArmyData> Armies { get; }

    /// <summary>In the order they joined the battle.</summary>
    public ImmutableArray<BattleUnit> Units { get; }

    public BattleUnit Unit(int id) => _unitsById.TryGetValue(id, out var unit)
        ? unit
        : throw new ArgumentException($"There is no unit {id} in the battle.", nameof(id));

    public BattleUnit? UnitAt(Tile tile) => _unitsByTile.GetValueOrDefault(tile);

    /// <summary>What a unit's army is to another's. It decides who can fight and who lets whom through.</summary>
    public Allegiance RelationBetween(BattleUnit unit, BattleUnit other) => Armies[unit.Army].Relations[other.Army];

    /// <summary>Whether a unit stands on the tile of a castle that is its army's or an ally's.</summary>
    public bool IsGuarding(BattleUnit unit)
    {
        var castle = Locations.FirstOrDefault(location =>
            location.Kind == LocationKind.Castle && new Tile(location.X, location.Y) == unit.Position);
        return castle is not null
            && CastleOwners.TryGetValue(castle.Id, out var owner)
            && Armies[owner].Relations[unit.Army] is Allegiance.Own or Allegiance.Allied;
    }

    /// <summary>Whether a unit guards a castle and another is at the gate of that same castle.</summary>
    public bool IsAcrossGate(BattleUnit guard, BattleUnit other) =>
        IsGuarding(guard) && other.Position == guard.Position with { Y = guard.Position.Y + GateDistance };

    /// <summary>Returns the battlefield with a unit in place of the one with its same number.</summary>
    public BattleState With(BattleUnit unit) => WithUnits(Units.Replace(Unit(unit.Id), unit));

    /// <summary>Returns the battlefield with other units.</summary>
    public BattleState WithUnits(IEnumerable<BattleUnit> units) =>
        new(Map, Armies, units, Locations, OpenAreas, CastleOwners, TakenDrops, Turn, ActiveArmy);

    /// <summary>Returns the same battlefield in the phase of an army.</summary>
    public BattleState WithPhase(int turn, int army) =>
        new(Map, Armies, Units, Locations, OpenAreas, CastleOwners, TakenDrops, turn, army);

    /// <summary>Returns the battlefield after the player gets what someone had.</summary>
    /// <param name="drop">Its <see cref="CharacterData.DropId"/>.</param>
    public BattleState WithTakenDrop(int drop) =>
        new(Map, Armies, Units, Locations, OpenAreas, CastleOwners, TakenDrops.Add(drop), Turn, ActiveArmy);

    /// <summary>Returns the battlefield after an army takes a castle.</summary>
    /// <param name="castle">The number of its location.</param>
    public BattleState WithCastleOwner(int castle, int army) =>
        new(Map, Armies, Units, Locations, OpenAreas, CastleOwners.SetItem(castle, army), TakenDrops, Turn, ActiveArmy);

    /// <summary>Returns the tile by which an army's units enter its home castle, or null if it has none.</summary>
    public Tile? HomeGateOf(int army) => Armies[army].HomeCastle is { } home
        && Locations.FirstOrDefault(location => location.Id == home) is { } castle
            ? new Tile(castle.X, castle.Y + GateDistance)
            : null;

    private static ImmutableDictionary<int, int> HomeCastles(ImmutableArray<ArmyData> armies)
    {
        var owners = ImmutableDictionary.CreateBuilder<int, int>();
        for (var i = 0; i < armies.Length; i++)
        {
            if (armies[i].HomeCastle is { } home)
            {
                owners[home] = i;
            }
        }

        return owners.ToImmutable();
    }

    private static void Require(bool condition, string problem)
    {
        if (!condition)
        {
            throw new InvalidOperationException(problem);
        }
    }
}
