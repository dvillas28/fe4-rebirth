using Fe4.Core.Data;

namespace Fe4.Extractor.Tests;

public sealed class CastleSeatExtractorTests(ExtractedDataFixture fixture) : IClassFixture<ExtractedDataFixture>
{
    // Where the table is in the file.
    private const int Table = 0xA9B94;

    [Fact]
    public void PrologueUnitsHaveTheirSeats()
    {
        var seats = fixture.CastleSeats.FirstGeneration;
        var units = fixture.Data.Characters
            .Where(character => character.EnglishName is "Sigurd" or "Noish" or "Alec" or "Arden" && character.GenerationId <= 24)
            .Select(character => (character.EnglishName, Seat: CastleSeatData.SeatOf(seats, character.GenerationId!.Value)))
            .ToHashSet();

        Assert.Equal([("Sigurd", 1), ("Noish", 5), ("Alec", 6), ("Arden", 4)], units);
    }

    [Theory]
    [InlineData(24)]
    [InlineData(0)]
    public void UnknownValuesStopTheExtraction(byte second)
    {
        // The rest of the table is zeros, so the first seat is for the character 0.
        var image = new byte[0x100000];
        image[Table + 2] = second;

        var error = Assert.Throws<RomException>(() => new CastleSeatExtractor(new Rom(image)).Extract());

        Assert.Contains($"Unknown character ${second:X4} at $8A9B96", error.Message);
    }
}
