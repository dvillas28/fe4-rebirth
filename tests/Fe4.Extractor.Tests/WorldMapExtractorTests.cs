using Fe4.Core.Data;

namespace Fe4.Extractor.Tests;

/// <summary>The pixels and the movements are compared with the original by tools/compare_world_map_with_game.py.</summary>
public sealed class WorldMapExtractorTests(ExtractedDataFixture fixture) : IClassFixture<ExtractedDataFixture>
{
    [Fact]
    public void EveryPictureIsDescribed()
    {
        var (data, pictures) = fixture.WorldMap(translated: true);

        Assert.Equal(pictures.Keys.Order(), data.Pictures.Order());
        Assert.Equal(15, pictures.Count);
        Assert.All([data.Map, data.EnglishMap!], name => Assert.Equal((NarrationData.MapPixels, NarrationData.MapPixels), SizeOf(pictures[name])));
        Assert.Equal((16, 256), SizeOf(pictures[data.Lines]));
        Assert.Equal((240, 48), SizeOf(pictures[data.Box.Picture]));
    }

    [Fact]
    public void TheEnglishRomOnlyBringsItsMap()
    {
        var original = fixture.WorldMap(translated: false);
        var translated = fixture.WorldMap(translated: true);

        Assert.Null(original.Data.EnglishMap);
        Assert.Equal("map-english", translated.Data.EnglishMap);
        Assert.Equal(["map-english"], translated.Pictures.Keys.Except(original.Pictures.Keys));
        Assert.All(original.Pictures, picture => Assert.True(AreSame(picture.Value, translated.Pictures[picture.Key])));
        Assert.False(AreSame(translated.Pictures["map"], translated.Pictures["map-english"]));
        Assert.Equivalent(original.Data with { Pictures = [] }, translated.Data with { Pictures = [], EnglishMap = null }, strict: true);
    }

    [Fact]
    public void TheEnglishMapHasAnEmptyPixel()
    {
        var pictures = fixture.WorldMap(translated: true).Pictures;

        Assert.Empty(Holes(pictures["map"]));
        Assert.Equal([(519, 569)], Holes(pictures["map-english"]));

        static IEnumerable<(int X, int Y)> Holes(Image image) =>
            from y in Enumerable.Range(0, image.Height)
            from x in Enumerable.Range(0, image.Width)
            where image[x, y].Alpha == 0
            select (x, y);
    }

    [Fact]
    public void ThereIsWhatTheNarrationUses()
    {
        var narration = fixture.PrologueNarration(translated: true).Data;
        var data = new WorldMapExtractor(fixture.Original).Extract(narration).Data;

        Assert.Equal([MapRegion.Verdane, MapRegion.Agustria, MapRegion.Grannvale], data.Regions.Select(region => region.Region));
        Assert.Equal([0, 1, 2, 6, 7, 8, 9, 10, 11, 12, 13], data.Markers.Select(marker => marker.Marker));

        // One that needs nothing still has the map.
        var empty = new WorldMapExtractor(fixture.Original).Extract(new NarrationData([new FadeInWorldMap()]));
        Assert.Empty(empty.Data.Regions);
        Assert.Empty(empty.Data.Markers);
        Assert.Contains("map", empty.Pictures.Keys);
    }

    [Fact]
    public void EveryRegionAndMarkerOfTheOriginalCanBeRead()
    {
        var all = new NarrationData([
            .. Enum.GetValues<MapRegion>().Select(region => new HighlightRegion(region)),
            new Narrate(new Conversation([.. Enumerable.Range(0, NarrationData.Markers).Select(marker => new ShowMarker(0, 0, 0, marker))], null)),
        ]);
        var data = new WorldMapExtractor(fixture.Original).Extract(all).Data;

        Assert.Equal(11, data.Regions.Length);
        Assert.Equal(NarrationData.Markers, data.Markers.Length);
        Assert.Equal([7], data.Markers.Where(marker => marker.Shadow is null).Select(marker => marker.Marker));
    }

    [Fact]
    public void TheArmyOfEvansGoesFromOneCastleToTheOther()
    {
        var marker = fixture.WorldMap(translated: false).Data.Markers.Single(marker => marker.Marker == 0);

        Assert.Equal(9, marker.Pieces.Length);
        Assert.Equal(new WorldMapPiece("marker-castle-red", -43, -6, Flipped: false), marker.Pieces[0]);
        Assert.Equal(new WorldMapPiece("marker-step-red", -34, -8, Flipped: false), marker.Pieces[1]);
        Assert.Equal(new WorldMapPiece("marker-castle-red", 35, 27, Flipped: true), marker.Pieces[^1]);
        Assert.Equal(new WorldMapShadow("shadow-red", 124, 76), marker.Shadow);
    }

    [Fact]
    public void TheCastlesShineAndTheStepsDoNot()
    {
        var pictures = fixture.WorldMap(translated: false).Pictures;

        Assert.All(["marker-castle-red", "marker-castle-blue"], name => Assert.Equal((256, 16), SizeOf(pictures[name])));
        Assert.All(["marker-step-red", "marker-step-blue"], name => Assert.Equal((16, 16), SizeOf(pictures[name])));
    }

    [Fact]
    public void TheTimesAreThoseOfTheOriginal()
    {
        var data = fixture.WorldMap(translated: false).Data;

        Assert.Equal((8, 2, 241, 166), (data.View.Left, data.View.Top, data.View.Width, data.View.Height));
        Assert.Equal([2, 4, 6, 8, 10, 12, 14, 15], data.View.TopEdge);
        Assert.Equal([14, 12, 10, 8, 6, 4], data.View.BottomEdge);
        Assert.Equal((8, 2, 1), (data.View.FadeInTicks, data.View.FadeOutTicks, data.View.ScrollStep));
        Assert.Equal((48, 15, 2), (data.Light.Levels.Length, data.Light.Levels[^1], data.Light.Ticks));
        Assert.Equal(new WorldMapMarkerTimes(8, 16, 4, 16, 4, 2), data.MarkerTimes);
        Assert.Equal([20, 18, 16, 14, 12, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1, 0], data.PortraitFade.Floors);
        Assert.Equal(2, data.Box.HiddenRows);
        Assert.Equal((16, 176, 3), (data.Box.TextX, data.Box.TextY, data.Box.LetterTicks));
        Assert.Equal(new WorldMapNext("next-bright", "next-dark", 226, 196, 32, 12), data.Box.Next);
    }

    [Theory]
    [InlineData(0x80B61E, "not loaded")]
    [InlineData(0x80B4C6, "instruction")] // The address of the map.
    [InlineData(0x80B53F, "does not copy")] // Where the box goes.
    [InlineData(0x80B557, "does not copy")] // The size of the lines.
    [InlineData(0x80B581, "edges", 0xFF)] // The left one.
    [InlineData(0x8B944B, "edges", 0xF0)] // The line of the top one.
    [InlineData(0x8B94A0, "brightness")]
    [InlineData(0x8B8713, "period")] // How often a piece appears.
    [InlineData(0x8B8117, "shine")]
    [InlineData(0x8B9057, "takes the unknown color")]
    [InlineData(0x8B9049, "two different ways")] // How many levels the light has.
    [InlineData(0x8B8538, "unknown routine")] // The one of the shadow of the first marker.
    [InlineData(0x8B9780, "unknown piece", 0x00)] // The size of its first piece.
    [InlineData(0x8B9782, "unknown piece")] // Its tile.
    [InlineData(0x8B8B81, "change in an unknown way")] // How many colors of the shadow change.
    [InlineData(0x8B8FDD, "fade in an unknown way")]
    [InlineData(0x8B9697, "appears in an unknown way")] // The black line before the box.
    [InlineData(0x8B9241, "unknown look")]
    [InlineData(0x8ADBB3, "arrow")]
    [InlineData(0x828FBB, "unknown time", 0)] // How fast the map moves.
    public void UnknownValuesStopTheExtraction(int address, string problem, byte value = 0x7D)
    {
        var narration = fixture.PrologueNarration(translated: false).Data;

        var error = Assert.Throws<RomException>(() => new WorldMapExtractor(fixture.Damaged(address, value)).Extract(narration));

        Assert.Contains(problem, error.Message);
    }

    private static (int Width, int Height) SizeOf(Image image) => (image.Width, image.Height);

    private static bool AreSame(Image one, Image other) =>
        SizeOf(one) == SizeOf(other)
        && Enumerable.Range(0, one.Width * one.Height).All(i => one[i % one.Width, i / one.Width] == other[i % one.Width, i / one.Width]);
}
