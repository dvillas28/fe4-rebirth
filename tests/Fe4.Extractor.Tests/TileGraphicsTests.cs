namespace Fe4.Extractor.Tests;

public class TileGraphicsTests
{
    [Fact]
    public void EachBitOfAPixelComesFromItsOwnByte()
    {
        var data = new byte[TileGraphics.BytesPerTile];
        data[0] = 0b1000_0001;  // Row 0, bit 0 of the color.
        data[1] = 0b0100_0001;  // Bit 1.
        data[16] = 0b0010_0001; // Bit 2.
        data[17] = 0b0001_0001; // Bit 3.
        data[14] = 0b1000_0000; // Row 7, bit 0.

        var tile = Assert.Single(TileGraphics.ReadTiles(data));

        Assert.Equal([1, 2, 4, 8, 0, 0, 0, 15], tile[..8]);
        Assert.Equal([1, 0, 0, 0, 0, 0, 0, 0], tile[56..]);
    }

    [Fact]
    public void IncompleteTileIsRejected() =>
        Assert.Throws<RomException>(() => TileGraphics.ReadTiles(new byte[TileGraphics.BytesPerTile + 1]));

    [Fact]
    public void ColorsAreWidenedAndTheFirstIsTransparent()
    {
        var data = new byte[TileGraphics.BytesPerPalette];
        data.AsSpan(0, 2).Fill(0xFF);
        // Red 31, green 1, blue 16: 0 10000 00001 11111.
        data[2] = 0x3F;
        data[3] = 0x40;

        var palette = TileGraphics.ReadPalette(data);

        Assert.Equal(default, palette[0]);
        Assert.Equal(new Rgba(255, 8, 132, 255), palette[1]);
        Assert.Equal(new Rgba(0, 0, 0, 255), palette[2]);
    }
}
