using Fe4.Core.Data;

namespace Fe4.Extractor;

/// <summary>Reads where each character sits inside the home castle.</summary>
public sealed class CastleSeatExtractor(Rom rom)
{
    private const int FirstGeneration = 0x8A9B94;
    private const int SecondGeneration = 0x8A9BC4;

    public CastleSeatData Extract() => new(ReadSeats(FirstGeneration), ReadSeats(SecondGeneration));

    /// <summary>The table counts the characters from 0, and their data, from 1.</summary>
    private int[] ReadSeats(int table)
    {
        var seats = new int[CastleSeatData.SeatCount];
        for (var i = 0; i < seats.Length; i++)
        {
            var address = table + i * 2;
            var value = rom.Word(address);
            if (value >= CastleSeatData.SeatCount || seats.Contains(value + 1))
            {
                throw new RomException(
                    $"Unknown character ${value:X4} at ${address:X6}: each seat needs a different one, below {CastleSeatData.SeatCount}.");
            }

            seats[i] = value + 1;
        }

        return seats;
    }
}
