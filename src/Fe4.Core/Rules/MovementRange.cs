using System.Collections.Immutable;
using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Rules;

/// <summary>
/// Where a unit can go, by which path, and what it can attack from there. Movement is in tenths of a point, like the
/// costs of <see cref="TerrainData"/>.
/// </summary>
public sealed class MovementRange
{
    internal const int PointInTenths = 10;
    private const int LongRange = 10;

    private readonly BattleState _state;
    private readonly BattleUnit _unit;
    private readonly ImmutableDictionary<Tile, int> _movementLeft;

    // Only when somebody asks, because not everyone who asks where a unit goes does.
    private readonly Lazy<ImmutableHashSet<Tile>> _attacks;

    private MovementRange(
        BattleState state, BattleUnit unit, ImmutableDictionary<Tile, int> movementLeft, IReadOnlySet<int> weaponRanges)
    {
        (_state, _unit, _movementLeft) = (state, unit, movementLeft);
        _attacks = new(() => AttacksFromStops(weaponRanges));
    }

    private MovementRange(BattleState state, BattleUnit unit, ImmutableHashSet<Tile> attacks)
    {
        (_state, _unit, _attacks) = (state, unit, new(attacks));
        _movementLeft = ImmutableDictionary<Tile, int>.Empty.Add(unit.Position, 0);
    }

    /// <summary>Whether the unit can enter a tile next to its own. As in the original, one with an ally on it counts.</summary>
    public bool CanMove => Neighbors(_unit.Position).Any(tile => _movementLeft.ContainsKey(tile) && !IsClosed(tile));

    /// <summary>The tiles from which the unit can attack.</summary>
    internal IEnumerable<Tile> Stops => _movementLeft.Keys.Where(tile => CanStopAt(tile) && !IsEdge(_state.Map, tile));

    /// <summary>Returns the range of a unit that has not moved yet this turn.</summary>
    public static MovementRange Of(BattleState state, int unitId, TerrainData terrain, HolyBloodData holyBlood)
    {
        var unit = state.Unit(unitId);
        var weaponRanges = WeaponRanges(unit, holyBlood);
        return weaponRanges.Contains(LongRange)
            ? new MovementRange(state, unit, LongRangeAttacks(state, unit, weaponRanges))
            : new MovementRange(
                state,
                unit,
                Walk(state, unit, terrain, UnitStats.Movement(unit).Total * PointInTenths),
                weaponRanges);
    }

    /// <summary>Returns the range of a unit that stays where it is, such as one that guards a castle.</summary>
    public static MovementRange InPlace(BattleState state, int unitId, HolyBloodData holyBlood)
    {
        var unit = state.Unit(unitId);
        return new MovementRange(
            state, unit, ImmutableDictionary<Tile, int>.Empty.Add(unit.Position, 0), WeaponRanges(unit, holyBlood));
    }

    /// <summary>Returns the range of the second move that Canto gives. It never attacks.</summary>
    /// <param name="movementLeft">What <see cref="MovementLeftAt"/> gave, in the first move, for the tile where the unit stopped.</param>
    public static MovementRange OfCanto(BattleState state, int unitId, TerrainData terrain, int movementLeft)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(movementLeft);
        var unit = state.Unit(unitId);
        return new MovementRange(state, unit, Walk(state, unit, terrain, movementLeft), ImmutableHashSet<int>.Empty);
    }

    /// <summary>Returns what the unit has left when it enters a tile, or null if it cannot. It may not be able to stop there.</summary>
    public int? MovementLeftAt(Tile tile) => _movementLeft.TryGetValue(tile, out var left) ? left : null;

    /// <summary>The unit's own tile is always one of them.</summary>
    public bool CanStopAt(Tile tile) => tile == _unit.Position
        || (_movementLeft.ContainsKey(tile) && _state.UnitAt(tile) is null && !IsClosed(tile));

    /// <summary>
    /// Whether the original marks a tile as one to attack. It leaves out those the unit can enter, and those two tiles
    /// away from a unit whose only weapon reaches from 1 to 10, although it can attack them.
    /// </summary>
    public bool CanAttack(Tile tile) => _attacks.Value.Contains(tile);

    /// <summary>Returns the tiles of the cheapest path, without the unit's own.</summary>
    public ImmutableArray<Tile> PathTo(Tile destination)
    {
        if (!CanStopAt(destination))
        {
            throw new ArgumentException(
                $"Unit {_unit.Id} cannot stop at ({destination.X}, {destination.Y}). "
                + $"Choose a tile that {nameof(CanStopAt)} accepts.",
                nameof(destination));
        }

        var path = new List<Tile>();
        for (var tile = destination; tile != _unit.Position; tile = Previous(tile))
        {
            path.Add(tile);
        }

        path.Reverse();
        return [.. path];
    }

    /// <summary>On a tie, takes the first neighbor. The original has two orders and the frame decides; this is one of them.</summary>
    private Tile Previous(Tile tile) => Neighbors(tile).Where(_movementLeft.ContainsKey).MaxBy(next => _movementLeft[next]);

    /// <summary>Two tiles away counts in any direction, also around a corner.</summary>
    private ImmutableHashSet<Tile> AttacksFromStops(IReadOnlySet<int> weaponRanges)
    {
        var attacks = ImmutableHashSet.CreateBuilder<Tile>();
        foreach (var stop in Stops)
        {
            for (var y = -2; y <= 2; y++)
            {
                for (var x = -2; x <= 2; x++)
                {
                    var target = new Tile(stop.X + x, stop.Y + y);
                    if (weaponRanges.Contains(Math.Abs(x) + Math.Abs(y))
                        && !IsEdge(_state.Map, target)
                        && !_movementLeft.ContainsKey(target))
                    {
                        attacks.Add(target);
                    }
                }
            }
        }

        return attacks.ToImmutable();
    }

    private bool IsClosed(Tile tile) =>
        _unit.Army == ChapterData.PlayerArmy && (_state.Map.AreasAt(tile) & ~_state.OpenAreas) != 0;

    /// <summary>Returns the shortest and longest range of each weapon the unit can use, all together.</summary>
    private static HashSet<int> WeaponRanges(BattleUnit unit, HolyBloodData holyBlood) =>
    [
        .. unit.Inventory
            .Where(carried => Equipment.CanEquip(unit, carried.Item, holyBlood))
            .SelectMany(carried => new[] { carried.Item.Weapon!.MinRange, carried.Item.Weapon.MaxRange }),
    ];

    /// <summary>Neither terrain nor units matter here.</summary>
    private static ImmutableHashSet<Tile> LongRangeAttacks(
        BattleState state, BattleUnit unit, HashSet<int> weaponRanges)
    {
        var distances = Spread(unit.Position, LongRange, tile => IsEdge(state.Map, tile) ? null : 1)
            .Select(reached => (Tile: reached.Key, Distance: LongRange - reached.Value));
        return
        [
            .. distances
                .Where(reached => reached.Distance >= 3 || weaponRanges.Contains(reached.Distance))
                .Where(reached => reached.Distance > 0)
                .Select(reached => reached.Tile),
        ];
    }

    private static ImmutableDictionary<Tile, int> Walk(
        BattleState state, BattleUnit unit, TerrainData terrain, int movement) => Walk(
            state,
            unit,
            terrain,
            movement,
            other => state.RelationBetween(unit, other) is Allegiance.Enemy or Allegiance.Neutral);

    /// <summary>Returns the tiles a unit can reach, with the movement it has left at each. It can stop at its own.</summary>
    /// <param name="movement">In tenths.</param>
    /// <param name="blocks">Whether another unit does not let it through.</param>
    internal static ImmutableDictionary<Tile, int> Walk(
        BattleState state, BattleUnit unit, TerrainData terrain, int movement, Func<BattleUnit, bool> blocks)
    {
        return Spread(unit.Position, movement, CostOf);

        int? CostOf(Tile tile) => IsEdge(state.Map, tile) || (state.UnitAt(tile) is { } other && blocks(other))
            ? null
            : terrain.MoveCostOf(state.Map.TerrainAt(tile), unit.Class.MovementType);
    }

    /// <summary>Returns the most movement that can be left at each tile within reach.</summary>
    /// <param name="costOf">What it takes to enter a tile, or null if it cannot be entered.</param>
    private static ImmutableDictionary<Tile, int> Spread(Tile start, int movement, Func<Tile, int?> costOf)
    {
        var movementLeft = ImmutableDictionary.CreateBuilder<Tile, int>();
        var pending = new PriorityQueue<Tile, int>();
        movementLeft.Add(start, movement);
        pending.Enqueue(start, -movement);
        while (pending.TryDequeue(out var tile, out _))
        {
            foreach (var next in Neighbors(tile))
            {
                // A tile costs the same from every side, so the first time it is reached is the cheapest.
                if (!movementLeft.ContainsKey(next) && costOf(next) is { } cost && cost <= movementLeft[tile])
                {
                    var left = movementLeft[tile] - cost;
                    movementLeft.Add(next, left);
                    pending.Enqueue(next, -left);
                }
            }
        }

        return movementLeft.ToImmutable();
    }

    /// <summary>No unit can enter the first or last row or column, nor what is beyond them.</summary>
    internal static bool IsEdge(BattleMap map, Tile tile) =>
        tile.X <= 0 || tile.Y <= 0 || tile.X >= map.Width - 1 || tile.Y >= map.Height - 1;

    private static Tile[] Neighbors(Tile tile) =>
    [
        tile with { Y = tile.Y - 1 },
        tile with { Y = tile.Y + 1 },
        tile with { X = tile.X - 1 },
        tile with { X = tile.X + 1 },
    ];
}
