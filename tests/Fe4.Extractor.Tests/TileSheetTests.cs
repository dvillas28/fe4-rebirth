namespace Fe4.Extractor.Tests;

public sealed class TileSheetTests
{
    private const int Tile = 5;
    private const int Palette = 2 << 10;
    private const int FlipX = 0x4000;
    private const int FlipY = 0x8000;

    private static readonly Rgba Red = new(255, 0, 0, 255);

    /// <summary>A tile with one pixel of color 1, in its first corner.</summary>
    private static TileSheet Sheet()
    {
        var graphics = new byte[TileGraphics.BytesPerTile];
        graphics[0] = 0x80;
        return new TileSheet().Add(Tile, graphics);
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(FlipX, 7, 0)]
    [InlineData(FlipY, 0, 7)]
    [InlineData(FlipX | FlipY, 7, 7)]
    public void EntriesTurnTheirTile(int flip, int x, int y)
    {
        var image = Sheet().Color(2, 1, [0x1F, 0]).Draw(1, Tile | Palette | flip);

        Assert.Equal(Red, image[x, y]);
        Assert.Equal(1, Enumerable.Range(0, 64).Count(i => image[i % 8, i / 8].Alpha > 0));
    }

    [Fact]
    public void WhatTheSheetDoesNotHaveIsAnError()
    {
        Assert.Contains("tile 6", Assert.Throws<RomException>(() => Sheet().Color(2, 1, [0x1F, 0]).Draw(1, 6 | Palette)).Message);
        Assert.Contains("palette 0", Assert.Throws<RomException>(() => Sheet().Color(2, 1, [0x1F, 0]).Draw(1, Tile)).Message);
        Assert.Contains("color 1", Assert.Throws<RomException>(() => Sheet().Color(2, 2, [0x1F, 0]).Draw(1, Tile | Palette)).Message);
    }

    [Fact]
    public void ReadsAPartOfAMap()
    {
        byte[] map = [0, 0, 1, 0, 2, 0, 3, 0, 4, 0, 5, 1];

        Assert.Equal([1, 2, 4, 0x105], TileSheet.Entries(map, stride: 3, left: 1, top: 0, columns: 2, rows: 2));
    }
}
