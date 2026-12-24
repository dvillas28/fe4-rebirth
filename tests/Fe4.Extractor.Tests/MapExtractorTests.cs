namespace Fe4.Extractor.Tests;

public class MapExtractorTests(ExtractedDataFixture fixture) : IClassFixture<ExtractedDataFixture>
{
    [Fact]
    public void PrologueHasItsSizeAndKnownTiles()
    {
        var map = fixture.Maps.Extract(chapter: 0);

        Assert.Equal((64, 32), (map.Data.Width, map.Data.Height));
        Assert.Equal([258, 324, 325, 425], map.Data.Tiles[0][..4]);
        Assert.All(map.Data.Areas, row => Assert.All(row, area => Assert.Equal(0, area)));
    }

    [Fact]
    public void TilesHaveTheirTerrain()
    {
        var terrains = fixture.Maps.Extract(chapter: 0).Data.Terrains;

        // Plains, village ruins, thicket and rampart.
        Assert.Equal([3, 19, 1, 13], new[] { 0, 6, 8, 10 }.Select(tile => terrains[tile]));
        // The numbers without a name stay as they are.
        Assert.Equal([26, 27, 46], terrains.Where(terrain => terrain > 25).Distinct().Order());
    }

    [Fact]
    public void AnimationHasAPictureForEachTileAndFrame()
    {
        var map = fixture.Maps.Extract(chapter: 0);
        var animation = map.Data.Animation;

        Assert.Equal((32, 8), (animation.FrameCount, animation.TicksPerFrame));
        Assert.Equal((32 * 16, animation.Tiles.Length * 16), (map.AnimatedTiles.Width, map.AnimatedTiles.Height));
        for (var row = 0; row < animation.Tiles.Length; row++)
        {
            var tile = animation.Tiles[row];
            Assert.Equal(Picture(map.Tiles, tile % 32, tile / 32), Picture(map.AnimatedTiles, 0, row));
            var frames = Enumerable.Range(0, 32).Select(frame => string.Join(' ', Picture(map.AnimatedTiles, frame, row)));
            Assert.True(frames.Distinct().Count() > 1, $"Tile {tile} does not move.");
        }
    }

    [Fact]
    public void EveryPixelOfThePrologueHasAColor()
    {
        var map = fixture.Maps.Extract(chapter: 0);

        foreach (var tile in map.Data.Tiles.SelectMany(row => row).Distinct())
        {
            Assert.All(Picture(map.Tiles, tile % 32, tile / 32), pixel => Assert.Equal(255, pixel.Alpha));
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(10)]
    [InlineData(11)]
    public void OtherChaptersHaveTheSameFormat(int chapter)
    {
        var map = fixture.Maps.Extract(chapter);

        Assert.Equal((64, 64), (map.Data.Width, map.Data.Height));
    }

    private static Rgba[] Picture(Image image, int column, int row) =>
    [
        .. from y in Enumerable.Range(row * 16, 16)
           from x in Enumerable.Range(column * 16, 16)
           select image[x, y],
    ];
}
