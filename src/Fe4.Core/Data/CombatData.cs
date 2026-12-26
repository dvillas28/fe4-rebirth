using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fe4.Core.Data;

/// <summary>What decides a fight and does not belong to a character, a class or an item.</summary>
/// <param name="ClassWeaknesses">What each class is weak to, in the order of their numbers.</param>
/// <param name="WeaponTriangle">For each <see cref="WeaponType"/>, the types that have the advantage over it.</param>
/// <param name="LeadershipBonuses">What each number of leadership stars, counted from 0, adds to hit and avoid.</param>
/// <param name="Siblings">Pairs of character IDs that give critical chance to each other.</param>
/// <param name="TriangleAttacks">Trios of character IDs that can surround an enemy.</param>
/// <param name="CriticalBonuses">What each way of attacking together adds to the critical chance.</param>
public sealed record CombatData(
    Effectiveness[][] ClassWeaknesses,
    WeaponType[][] WeaponTriangle,
    int[] LeadershipBonuses,
    int[][] Siblings,
    int[][] TriangleAttacks,
    CriticalBonuses CriticalBonuses)
{
    /// <summary>The numbers of stars go from 0 to 5.</summary>
    public const int LeadershipCount = 6;

    public static readonly int WeaponTypeCount = Enum.GetValues<WeaponType>().Length;

    public bool HasAdvantage(WeaponType type, WeaponType over) => WeaponTriangle[(int)over].Contains(type);

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var stream = File.Create(path);
        JsonSerializer.Serialize(stream, this, JsonFormat.Options);
    }

    public static CombatData Load(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            var combat = JsonSerializer.Deserialize<CombatData>(stream, JsonFormat.ExtractedData)
                ?? throw new InvalidDataException("It is empty.");
            combat.Validate();
            return combat;
        }
        catch (Exception error) when (error is JsonException or InvalidDataException)
        {
            throw new InvalidDataException(
                $"{path} does not describe the combat. {error.Message} Run the extractor again, as the README says.",
                error);
        }
    }

    /// <summary>Throws if something is missing or has the wrong size.</summary>
    public void Validate()
    {
        RequireRows(ClassWeaknesses, "classWeaknesses");
        RequireRows(WeaponTriangle, "weaponTriangle");
        Require(
            WeaponTriangle.Length == WeaponTypeCount,
            $"weaponTriangle needs {WeaponTypeCount} rows, one for each weapon type, but has {WeaponTriangle.Length}.");
        Require(
            LeadershipBonuses?.Length == LeadershipCount,
            $"leadershipBonuses needs {LeadershipCount} values, but has {LeadershipBonuses?.Length ?? 0}.");
        RequireGroups(Siblings, "siblings", 2);
        RequireGroups(TriangleAttacks, "triangleAttacks", 3);
        Require(CriticalBonuses is not null, "criticalBonuses is missing.");
    }

    private static void RequireGroups(int[][]? groups, string name, int size)
    {
        RequireRows(groups, name);
        for (var i = 0; i < groups!.Length; i++)
        {
            Require(
                groups[i].Distinct().Count() == size && groups[i].Length == size,
                $"{name}[{i}] needs {size} different characters, but has {string.Join(", ", groups[i])}.");
        }
    }

    private static void RequireRows<T>(T[][]? rows, string name)
    {
        Require(rows is { Length: > 0 }, $"{name} is missing.");
        for (var i = 0; i < rows!.Length; i++)
        {
            Require(rows[i] is not null, $"{name}[{i}] is empty.");
        }
    }

    private static void Require(bool condition, string problem)
    {
        if (!condition)
        {
            throw new InvalidDataException(problem);
        }
    }
}

public sealed record CriticalBonuses(
    [property: JsonRequired] int Sibling,
    [property: JsonRequired] int Lover,
    [property: JsonRequired] int TriangleAttack);
