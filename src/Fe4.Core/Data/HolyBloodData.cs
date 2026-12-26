using System.Text.Json;

namespace Fe4.Core.Data;

/// <summary>What each holy bloodline gives to those who carry it, and what its weapon gives to its user.</summary>
/// <param name="Bloodlines">One for each <see cref="HolyBloodline"/>, in the same order.</param>
public sealed record HolyBloodData(BloodlineData[] Bloodlines)
{
    public static readonly int BloodlineCount = Enum.GetValues<HolyBloodline>().Length;

    public BloodlineData Of(HolyBloodline bloodline) => Bloodlines[(int)bloodline];

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var stream = File.Create(path);
        JsonSerializer.Serialize(stream, this, JsonFormat.Options);
    }

    public static HolyBloodData Load(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            var blood = JsonSerializer.Deserialize<HolyBloodData>(stream, JsonFormat.ExtractedData)
                ?? throw new InvalidDataException("It is empty.");
            blood.Validate();
            return blood;
        }
        catch (Exception error) when (error is JsonException or InvalidDataException)
        {
            throw new InvalidDataException(
                $"{path} does not describe the holy blood. {error.Message} Run the extractor again, as the README says.",
                error);
        }
    }

    /// <summary>Throws if a bloodline is missing, repeated, out of place or incomplete.</summary>
    public void Validate()
    {
        Require(
            Bloodlines?.Length == BloodlineCount,
            $"bloodlines needs {BloodlineCount} bloodlines, but has {Bloodlines?.Length ?? 0}.");
        for (var i = 0; i < BloodlineCount; i++)
        {
            var bloodline = Bloodlines![i];
            Require(bloodline is not null, $"bloodlines[{i}] is empty.");
            Require(
                bloodline!.Bloodline == (HolyBloodline)i,
                $"bloodlines[{i}] is {bloodline.Bloodline}, but must be {(HolyBloodline)i}.");
            Require(bloodline.HolyItemId >= 0, $"bloodlines[{i}].holyItemId is {bloodline.HolyItemId}.");
            Require(bloodline.Growths is not null, $"bloodlines[{i}].growths is missing.");
            Require(bloodline.WeaponBonus is not null, $"bloodlines[{i}].weaponBonus is missing.");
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

/// <param name="WeaponType">The kind of weapon whose rank this blood raises.</param>
/// <param name="HolyItemId">The weapon or staff that only its major blood can use.</param>
/// <param name="Growths">Added to the growth rates of a minor blood, and twice to those of a major one.</param>
/// <param name="WeaponBonus">Added to the stats of whoever has the holy weapon equipped. It never has HP or luck.</param>
public sealed record BloodlineData(
    HolyBloodline Bloodline,
    WeaponType WeaponType,
    int HolyItemId,
    Stats Growths,
    Stats WeaponBonus);
