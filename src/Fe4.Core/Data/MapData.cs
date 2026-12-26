using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fe4.Core.Data;

/// <summary>A chapter's map: which tile and which area each position has.</summary>
/// <param name="Width">In tiles.</param>
/// <param name="Height">In tiles.</param>
/// <param name="Tiles">Tile numbers, by row and then by column.</param>
/// <param name="Areas">Same order. Each bit is an area that a chapter can close to the player; 0 is always open.</param>
/// <param name="Terrains">
/// The terrain of each tile number, as <see cref="TerrainData"/> counts them. Some tiles that no map starts with
/// have a higher number, whose meaning is unknown.
/// </param>
/// <param name="Animation">The tiles that move, such as water.</param>
public sealed record MapData(
    int Width,
    int Height,
    [property: JsonConverter(typeof(RowsConverter))] int[][] Tiles,
    [property: JsonConverter(typeof(RowsConverter))] int[][] Areas,
    int[] Terrains,
    TileAnimation Animation)
{
    public const int TileCount = 1024;
    public const int AreaCount = 64;

    private const string FileName = "map.json";

    public void Save(string folder)
    {
        Directory.CreateDirectory(folder);
        using var stream = File.Create(Path.Combine(folder, FileName));
        JsonSerializer.Serialize(stream, this, JsonFormat.Options);
    }

    public static MapData Load(string folder)
    {
        var path = Path.Combine(folder, FileName);
        try
        {
            using var stream = File.OpenRead(path);
            var map = JsonSerializer.Deserialize<MapData>(stream, JsonFormat.ExtractedData)
                ?? throw new InvalidDataException("It is empty.");
            map.Validate();
            return map;
        }
        catch (Exception error) when (error is JsonException or InvalidDataException)
        {
            throw new InvalidDataException(
                $"{path} is not a valid map. {error.Message} Run the extractor again, as the README says.", error);
        }
    }

    /// <summary>Throws if the sizes disagree or a number is out of range.</summary>
    public void Validate()
    {
        if (Width <= 0 || Height <= 0)
        {
            throw new InvalidDataException($"The size {Width}x{Height} is not valid.");
        }

        ValidateGrid(Tiles, nameof(Tiles), TileCount);
        ValidateGrid(Areas, nameof(Areas), AreaCount);
        ValidateTerrains();
        if (Animation?.Tiles is null)
        {
            throw new InvalidDataException("The animation is missing.");
        }

        ValidateRange(Animation.Tiles, "Animated tiles", TileCount);
        if (Animation.Tiles.Distinct().Count() != Animation.Tiles.Length)
        {
            throw new InvalidDataException("An animated tile is repeated.");
        }

        if (Animation.FrameCount <= 0 || Animation.TicksPerFrame <= 0)
        {
            throw new InvalidDataException("The animation needs at least one frame, and one tick per frame.");
        }
    }

    private void ValidateTerrains()
    {
        if (Terrains?.Length != TileCount)
        {
            throw new InvalidDataException(
                $"{nameof(Terrains)} has {Terrains?.Length ?? 0} tiles instead of {TileCount}.");
        }

        ValidateRange(Terrains, nameof(Terrains), byte.MaxValue + 1);
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                var tile = Tiles[y][x];
                if (Terrains[tile] >= TerrainData.TerrainCount)
                {
                    throw new InvalidDataException(
                        $"Tile {tile}, at ({x}, {y}), has the unknown terrain {Terrains[tile]}.");
                }
            }
        }
    }

    private void ValidateGrid(int[][]? rows, string name, int limit)
    {
        if (rows?.Length != Height)
        {
            throw new InvalidDataException($"{name} has {rows?.Length ?? 0} rows instead of {Height}.");
        }

        for (var y = 0; y < Height; y++)
        {
            if (rows[y]?.Length != Width)
            {
                throw new InvalidDataException(
                    $"{name}, row {y}, has {rows[y]?.Length ?? 0} columns instead of {Width}.");
            }

            ValidateRange(rows[y], $"{name}, row {y},", limit);
        }
    }

    private static void ValidateRange(int[] values, string name, int limit)
    {
        foreach (var value in values)
        {
            if (value < 0 || value >= limit)
            {
                throw new InvalidDataException($"{name} has {value}, which is not between 0 and {limit - 1}.");
            }
        }
    }
}

/// <summary>Tiles that change picture together, over and over.</summary>
/// <param name="TicksPerFrame">How long each picture stays, in sixtieths of a second.</param>
/// <param name="Tiles">Their numbers, in the order of the rows of the animated picture.</param>
public sealed record TileAnimation(int FrameCount, int TicksPerFrame, int[] Tiles);
