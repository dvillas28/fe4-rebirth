using System.Text.Json;

namespace Fe4.Core.Data;

/// <summary>
/// Where each character sits inside the home castle. Each generation has 24 seats, row by row from the top left, and each seat
/// is for a <see cref="CharacterData.GenerationId"/>.
/// </summary>
public sealed record CastleSeatData(int[] FirstGeneration, int[] SecondGeneration)
{
    public const int Columns = 4;
    public const int Rows = 6;
    public const int SeatCount = Columns * Rows;

    /// <summary>Returns the seat of a character, counted from 0.</summary>
    /// <param name="seats">Those of its generation.</param>
    public static int SeatOf(int[] seats, int generationId)
    {
        var seat = Array.IndexOf(seats, generationId);
        return seat >= 0
            ? seat
            : throw new ArgumentOutOfRangeException(
                nameof(generationId), generationId, $"It has no seat in the castle. It must be from 1 to {SeatCount}.");
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var stream = File.Create(path);
        JsonSerializer.Serialize(stream, this, JsonFormat.Options);
    }

    public static CastleSeatData Load(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            var seats = JsonSerializer.Deserialize<CastleSeatData>(stream, JsonFormat.ExtractedData)
                ?? throw new InvalidDataException("It is empty.");
            seats.Validate();
            return seats;
        }
        catch (Exception error) when (error is JsonException or InvalidDataException)
        {
            throw new InvalidDataException(
                $"{path} does not describe the seats of the castle. {error.Message} Run the extractor again, as the README says.",
                error);
        }
    }

    /// <summary>Throws unless each generation has exactly one seat for each character.</summary>
    public void Validate()
    {
        Check(FirstGeneration, "firstGeneration");
        Check(SecondGeneration, "secondGeneration");

        static void Check(int[]? seats, string name)
        {
            if (seats is null || !seats.Order().SequenceEqual(Enumerable.Range(1, SeatCount)))
            {
                throw new InvalidDataException($"{name} needs each number from 1 to {SeatCount} once.");
            }
        }
    }
}
