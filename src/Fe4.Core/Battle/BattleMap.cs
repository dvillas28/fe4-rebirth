using System.Collections.Immutable;
using Fe4.Core.Data;

namespace Fe4.Core.Battle;

/// <summary>The terrain of each tile of a battlefield.</summary>
public sealed class BattleMap
{
    private readonly ImmutableArray<ImmutableArray<int>> _terrain;

    /// <param name="terrain">The terrain's number for each tile, by row and then by column.</param>
    public BattleMap(IReadOnlyList<IReadOnlyList<int>> terrain)
    {
        if (terrain.Count == 0 || terrain[0].Count == 0)
        {
            throw new ArgumentException("The map has no tiles.", nameof(terrain));
        }

        Height = terrain.Count;
        Width = terrain[0].Count;
        for (var y = 0; y < Height; y++)
        {
            if (terrain[y].Count != Width)
            {
                throw new ArgumentException(
                    $"Row {y} has {terrain[y].Count} tiles instead of {Width}.", nameof(terrain));
            }

            for (var x = 0; x < Width; x++)
            {
                if (terrain[y][x] is < 0 or >= TerrainData.TerrainCount)
                {
                    throw new ArgumentException(
                        $"Tile ({x}, {y}) has terrain {terrain[y][x]}, "
                        + $"which is not between 0 and {TerrainData.TerrainCount - 1}.",
                        nameof(terrain));
                }
            }
        }

        _terrain = [.. terrain.Select(row => row.ToImmutableArray())];
    }

    /// <summary>Takes the terrain of each position from the tile that a chapter's map has there.</summary>
    public static BattleMap From(MapData map) =>
        new([.. map.Tiles.Select(row => row.Select(tile => map.Terrains[tile]).ToArray())]);

    /// <summary>In tiles.</summary>
    public int Width { get; }

    /// <summary>In tiles.</summary>
    public int Height { get; }

    public bool Contains(Tile tile) => tile.X >= 0 && tile.X < Width && tile.Y >= 0 && tile.Y < Height;

    /// <summary>The number of a tile's terrain, as <see cref="TerrainData"/> counts them.</summary>
    public int TerrainAt(Tile tile) => Contains(tile)
        ? _terrain[tile.Y][tile.X]
        : throw new ArgumentOutOfRangeException(
            nameof(tile), $"({tile.X}, {tile.Y}) is off the {Width}x{Height} map.");
}
