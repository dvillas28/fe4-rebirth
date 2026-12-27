using System.Collections.Immutable;
using Fe4.Core.Data;

namespace Fe4.Core.Battle;

/// <summary>The terrain and the areas of each tile of a battlefield.</summary>
public sealed class BattleMap
{
    private ImmutableArray<ImmutableArray<int>> _terrain;
    private readonly ImmutableArray<ImmutableArray<int>>? _areas;

    /// <summary>The terrain of each tile number. Null if the map was not made from tiles.</summary>
    private ImmutableArray<int>? _terrainOfTile;

    /// <summary>The number of the tile that each position has now, only where something replaced it.</summary>
    public ImmutableDictionary<Tile, int> ReplacedTiles { get; private set; } = ImmutableDictionary<Tile, int>.Empty;

    /// <param name="terrain">The terrain's number for each tile, by row and then by column.</param>
    /// <param name="areas">Same order. See <see cref="AreasAt"/>. Null if the map has none.</param>
    public BattleMap(IReadOnlyList<IReadOnlyList<int>> terrain, IReadOnlyList<IReadOnlyList<int>>? areas = null)
    {
        if (terrain.Count == 0 || terrain[0].Count == 0)
        {
            throw new ArgumentException("The map has no tiles.", nameof(terrain));
        }

        Height = terrain.Count;
        Width = terrain[0].Count;
        _terrain = Copy(terrain, "terrain", TerrainData.TerrainCount, nameof(terrain));
        _areas = areas is null ? null : Copy(areas, "areas", MapData.AreaCount, nameof(areas));
    }

    /// <summary>Takes the terrain of each position from the tile that a chapter's map has there, and its areas.</summary>
    public static BattleMap From(MapData map) =>
        new([.. map.Tiles.Select(row => row.Select(tile => map.Terrains[tile]).ToArray())], map.Areas)
        {
            _terrainOfTile = [.. map.Terrains],
        };

    /// <summary>Returns the map with some of its tiles replaced. The areas stay as they are.</summary>
    public BattleMap With(TileChange change) =>
        WithTiles(change.Changed.Select(tile => KeyValuePair.Create(new Tile(tile.X, tile.Y), tile.Number)));

    /// <summary>Returns the map with other tiles in some positions, as <see cref="ReplacedTiles"/> gives them.</summary>
    internal BattleMap WithTiles(IEnumerable<KeyValuePair<Tile, int>> tiles)
    {
        var terrainOfTile = _terrainOfTile
            ?? throw new InvalidOperationException($"Only a map made with {nameof(From)} knows the terrain of other tiles.");
        var rows = _terrain.Select(row => row.ToArray()).ToArray();
        var replaced = ReplacedTiles.ToBuilder();
        foreach (var (tile, number) in tiles)
        {
            RequireInside(tile);
            rows[tile.Y][tile.X] = terrainOfTile[number];
            replaced[tile] = number;
        }

        var copy = (BattleMap)MemberwiseClone();
        copy._terrain = Copy(rows, "terrain", TerrainData.TerrainCount, nameof(tiles));
        copy.ReplacedTiles = replaced.ToImmutable();
        return copy;
    }

    /// <summary>In tiles.</summary>
    public int Width { get; }

    /// <summary>In tiles.</summary>
    public int Height { get; }

    public bool Contains(Tile tile) => tile.X >= 0 && tile.X < Width && tile.Y >= 0 && tile.Y < Height;

    /// <summary>The number of a tile's terrain, as <see cref="TerrainData"/> counts them.</summary>
    public int TerrainAt(Tile tile)
    {
        RequireInside(tile);
        return _terrain[tile.Y][tile.X];
    }

    /// <summary>The areas a tile belongs to, one per bit. A chapter closes them to the player; 0 is always open.</summary>
    public int AreasAt(Tile tile)
    {
        RequireInside(tile);
        return _areas is { } areas ? areas[tile.Y][tile.X] : 0;
    }

    private void RequireInside(Tile tile)
    {
        if (!Contains(tile))
        {
            throw new ArgumentOutOfRangeException(
                nameof(tile), $"({tile.X}, {tile.Y}) is off the {Width}x{Height} map.");
        }
    }

    private ImmutableArray<ImmutableArray<int>> Copy(
        IReadOnlyList<IReadOnlyList<int>> rows, string name, int limit, string parameter)
    {
        if (rows.Count != Height)
        {
            throw new ArgumentException($"There are {rows.Count} rows of {name} instead of {Height}.", parameter);
        }

        for (var y = 0; y < Height; y++)
        {
            if (rows[y].Count != Width)
            {
                throw new ArgumentException(
                    $"Row {y} of {name} has {rows[y].Count} tiles instead of {Width}.", parameter);
            }

            for (var x = 0; x < Width; x++)
            {
                if (rows[y][x] < 0 || rows[y][x] >= limit)
                {
                    throw new ArgumentException(
                        $"Tile ({x}, {y}) has {name} {rows[y][x]}, which is not between 0 and {limit - 1}.", parameter);
                }
            }
        }

        return [.. rows.Select(row => row.ToImmutableArray())];
    }
}
