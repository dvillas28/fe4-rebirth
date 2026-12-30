using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fe4.Core.Data;

/// <summary>What each terrain costs to enter and how it changes the avoid of the unit on it.</summary>
/// <param name="Terrains">Every terrain, each with its own number.</param>
/// <param name="MoveCosts">The costs that <paramref name="MoveCostIndexes"/> chooses from, in tenths of a movement point.</param>
/// <param name="MoveCostIndexes">A row for each <see cref="MovementType"/> and a column for each terrain. Null if it cannot be entered.</param>
/// <param name="Avoid">A row for each value of <see cref="ClassData.TerrainAvoidTable"/> and a column for each terrain.</param>
public sealed record TerrainData(
    TerrainInfo[] Terrains,
    int[] MoveCosts,
    [property: JsonConverter(typeof(NullableRowsConverter))] int?[][] MoveCostIndexes,
    [property: JsonConverter(typeof(RowsConverter))] int[][] Avoid)
{
    public const int TerrainCount = 26;
    public const int MoveCostCount = 8;
    public const int AvoidTableCount = 2;

    public static readonly int MovementTypeCount = Enum.GetValues<MovementType>().Length;

    /// <summary>Returns the tenths of a movement point it takes to enter a terrain, or null if it cannot be entered.</summary>
    public int? MoveCostOf(int terrain, MovementType movementType)
    {
        RequireIndex(terrain, TerrainCount, nameof(terrain));
        RequireIndex((int)movementType, MovementTypeCount, nameof(movementType));
        return MoveCostIndexes[(int)movementType][terrain] is { } index ? MoveCosts[index] : null;
    }

    /// <summary>Returns what a terrain adds to avoid. It can be negative.</summary>
    /// <param name="avoidTable">The class's <see cref="ClassData.TerrainAvoidTable"/>.</param>
    public int AvoidOf(int terrain, int avoidTable)
    {
        RequireIndex(terrain, TerrainCount, nameof(terrain));
        RequireIndex(avoidTable, AvoidTableCount, nameof(avoidTable));
        return Avoid[avoidTable][terrain];
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var stream = File.Create(path);
        JsonSerializer.Serialize(stream, this, JsonFormat.Options);
    }

    public static TerrainData Load(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            var terrain = JsonSerializer.Deserialize<TerrainData>(stream, JsonFormat.ExtractedData)
                ?? throw new InvalidDataException("It is empty.");
            terrain.Validate();
            return terrain;
        }
        catch (Exception error) when (error is JsonException or InvalidDataException)
        {
            throw new InvalidDataException(
                $"{path} does not describe the terrains. {error.Message} Run the extractor again, as the README says.",
                error);
        }
    }

    /// <summary>Throws if something is missing, out of range or refers to nothing.</summary>
    public void Validate()
    {
        ValidateTerrains();
        Require(
            MoveCosts?.Length == MoveCostCount,
            $"moveCosts needs {MoveCostCount} costs, but has {MoveCosts?.Length ?? 0}.");
        for (var i = 0; i < MoveCostCount; i++)
        {
            Require(MoveCosts![i] > 0, $"moveCosts[{i}] is {MoveCosts[i]}, but a cost must be positive.");
        }

        ValidateRows(MoveCostIndexes, "moveCostIndexes", MovementTypeCount);
        for (var row = 0; row < MovementTypeCount; row++)
        {
            for (var terrain = 0; terrain < TerrainCount; terrain++)
            {
                Require(
                    MoveCostIndexes[row][terrain] is null or (>= 0 and < MoveCostCount),
                    $"moveCostIndexes[{row}][{terrain}] ({(MovementType)row}) is {MoveCostIndexes[row][terrain]}, "
                    + $"but must be null or between 0 and {MoveCostCount - 1}.");
            }
        }

        ValidateRows(Avoid, "avoid", AvoidTableCount);
    }

    private void ValidateTerrains()
    {
        Require(
            Terrains?.Length == TerrainCount,
            $"terrains needs {TerrainCount} terrains, but has {Terrains?.Length ?? 0}.");
        var ids = new HashSet<int>();
        for (var i = 0; i < TerrainCount; i++)
        {
            var terrain = Terrains![i];
            Require(terrain is not null, $"terrains[{i}] is empty.");
            Require(
                terrain!.Id is >= 0 and < TerrainCount,
                $"terrains[{i}].id is {terrain.Id}, but must be between 0 and {TerrainCount - 1}.");
            Require(ids.Add(terrain.Id), $"terrains[{i}].id is {terrain.Id}, which is repeated.");
            Require(!string.IsNullOrEmpty(terrain.JapaneseName), $"terrains[{i}].japaneseName is missing.");
        }
    }

    private static void ValidateRows<T>(T[][]? rows, string name, int count)
    {
        Require(rows?.Length == count, $"{name} needs {count} rows, but has {rows?.Length ?? 0}.");
        for (var i = 0; i < count; i++)
        {
            Require(
                rows![i]?.Length == TerrainCount,
                $"{name}[{i}] needs {TerrainCount} values, one for each terrain, but has {rows[i]?.Length ?? 0}.");
        }
    }

    private static void RequireIndex(int value, int count, string name)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(value, name);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(value, count, name);
    }

    private static void Require(bool condition, string problem)
    {
        if (!condition)
        {
            throw new InvalidDataException(problem);
        }
    }
}

/// <param name="Id">The column of the terrain in the tables.</param>
/// <param name="EnglishName">Only known with the English ROM.</param>
public sealed record TerrainInfo(int Id, string JapaneseName, string? EnglishName = null);
