using System.Buffers.Binary;
using Fe4.Core.Data;

namespace Fe4.Extractor.Tests;

public class TerrainExtractorTests(ExtractedDataFixture fixture) : IClassFixture<ExtractedDataFixture>
{
    private const int Peak = 0;
    private const int Thicket = 1;
    private const int Plains = 3;
    private const int Castle = 9;
    private const int Shrine = 23;
    private const int Road = 25;
    private const int Ground = 0;
    private const int Air = 1;

    // Where the tables are in the file, and where the made up ROM puts what they point to.
    private const int NamesTable = 0x3837B;
    private const int IndexesTable = 0x3987D;
    private const int AvoidTable = 0x39A21;
    private const int CostsTable = 0x7B8EE;
    private const int NameOffset = 0x40;
    private const int IndexesOffset = 0x20;
    private const int AvoidOffset = 0x10;

    [Theory]
    [InlineData(Road, MovementType.Infantry, 7)]
    [InlineData(Road, MovementType.Flying, 10)]
    [InlineData(Plains, MovementType.Infantry, 10)]
    [InlineData(Peak, MovementType.Infantry, null)]
    [InlineData(Peak, MovementType.Flying, 10)]
    [InlineData(Thicket, MovementType.Brigand, 50)]
    [InlineData(Castle, MovementType.Flying, null)]
    public void MoveCostDependsOnTheMovementType(int terrain, MovementType movementType, int? expected) =>
        Assert.Equal(expected, fixture.Terrain.MoveCostOf(terrain, movementType));

    [Theory]
    [InlineData(Road, Ground, -10)]
    [InlineData(Road, Air, 0)]
    [InlineData(Thicket, Ground, 40)]
    [InlineData(Shrine, Air, 20)]
    public void AvoidDependsOnTheTable(int terrain, int avoidTable, int expected) =>
        Assert.Equal(expected, fixture.Terrain.AvoidOf(terrain, avoidTable));

    [Fact]
    public void TerrainsHaveTheirNames()
    {
        var names = fixture.Terrain.Terrains.ToDictionary(terrain => terrain.Id, terrain => terrain.JapaneseName);

        Assert.Equal(26, names.Count);
        Assert.Equal(("たかいやま", "へいち", "みち"), (names[Peak], names[Plains], names[Road]));
    }

    [Fact]
    public void TerrainsHaveTheirEnglishNames()
    {
        _ = fixture.Translation;

        Assert.Equal(
            [
                "Peak", "Thicket", "Cliff", "Plain", "Woods", "Sea", "Stream", "Mountain", "Desert", "Castle", "Fort", "House", "Gate",
                "Rampart", "Sands", "Bridge", "Bog", "Gate", "Village", "Ruin", "Store", "Ruin", "Chapel", "Shrine", "T. of Bragi", "Road",
            ],
            fixture.Terrain.Terrains.Select(terrain => terrain.EnglishName));
    }

    [Fact]
    public void WithoutTheEnglishRomThereAreNoEnglishNames() =>
        Assert.All(new TerrainExtractor(fixture.Original).Extract().Terrains, terrain => Assert.Null(terrain.EnglishName));

    [Fact]
    public void AnUnknownEnglishNameStopsTheExtraction()
    {
        // The width of the label of the last terrain.
        var damaged = fixture.DamagedTranslation(0x503000 + Road * 16, 0);

        var error = Assert.Throws<RomException>(() => new TerrainExtractor(fixture.Original, damaged).Extract());

        Assert.Contains("terrain 25", error.Message);
    }

    [Fact]
    public void EveryClassUsesRowsThatExist()
    {
        var terrain = fixture.Terrain;

        Assert.Equal(72, fixture.Data.Classes.Count);
        Assert.All(fixture.Data.Classes, data =>
        {
            for (var id = 0; id < TerrainData.TerrainCount; id++)
            {
                // Both throw if the class asks for a row that is not there.
                _ = terrain.MoveCostOf(id, data.MovementType);
                _ = terrain.AvoidOf(id, data.TerrainAvoidTable);
            }
        });
    }

    [Fact]
    public void BytesBecomeIndexesNoEntryAndSignedAvoid()
    {
        var image = MadeUpImage();
        image[IndexesTable + IndexesOffset + 1] = 7;
        image[IndexesTable + IndexesOffset + 2] = 0x80;
        image[AvoidTable + AvoidOffset + 1] = 0x80;
        image[AvoidTable + AvoidOffset + 2] = 0x7F;

        var terrain = new TerrainExtractor(new Rom(image)).Extract();

        Assert.Equal([0, 7, null], terrain.MoveCostIndexes[0][..3]);
        Assert.Equal([0, -128, 127], terrain.Avoid[0][..3]);
        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8], terrain.MoveCosts);
        Assert.All(terrain.Terrains, info => Assert.Equal("山", info.JapaneseName));
    }

    [Theory]
    [InlineData(0x08)]
    [InlineData(0x7F)]
    [InlineData(0x81)]
    [InlineData(0xFF)]
    public void UnknownMoveCostStopsTheExtraction(byte value)
    {
        var image = MadeUpImage();
        // Only the last row gets its own bytes.
        const int OwnOffset = 0x100;
        Write(image, IndexesTable + 14 * 2, OwnOffset);
        image[IndexesTable + OwnOffset + 5] = value;

        var error = Assert.Throws<RomException>(() => new TerrainExtractor(new Rom(image)).Extract());

        Assert.Equal($"Unknown movement cost ${value:X2} at $839982: row 14 (DarkPrince), terrain 5.", error.Message);
    }

    /// <summary>A ROM with nothing but terrain tables, where every row of a table is the same one.</summary>
    private static byte[] MadeUpImage()
    {
        var image = new byte[0x80000];
        for (var i = 0; i < 26; i++)
        {
            Write(image, NamesTable + i * 2, NameOffset);
        }

        image[NamesTable + NameOffset] = 0x8E; // 山 in Shift-JIS.
        image[NamesTable + NameOffset + 1] = 0x52;
        for (var i = 0; i < 15; i++)
        {
            Write(image, IndexesTable + i * 2, IndexesOffset);
        }

        for (var i = 0; i < 2; i++)
        {
            Write(image, AvoidTable + i * 2, AvoidOffset);
        }

        for (var i = 0; i < 8; i++)
        {
            Write(image, CostsTable + i * 2, i + 1);
        }

        return image;
    }

    private static void Write(byte[] image, int offset, int word) =>
        BinaryPrimitives.WriteUInt16LittleEndian(image.AsSpan(offset), (ushort)word);
}
