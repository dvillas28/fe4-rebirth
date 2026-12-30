using System.Text.Json.Nodes;
using Fe4.Core.Data;

namespace Fe4.Core.Tests;

public sealed class WorldMapDataTests : IDisposable
{
    private static readonly WorldMapMarker Marker = new(
        3, [new("picture", -7, 8, Flipped: true), new("picture", 0, 0, Flipped: false)], new WorldMapShadow("picture", 12, -4));

    private static readonly WorldMapData Example = new(
        ["picture"],
        "picture",
        "picture",
        "picture",
        new WorldMapView(8, 0, 241, 166, [2, WorldMapData.Brightest], [0], 8, 2, 1),
        [new(MapRegion.Verdane, "picture"), new(MapRegion.Aed, "picture")],
        new WorldMapLight([0, WorldMapData.MostOfChannel], 2),
        [Marker, Marker with { Marker = 4, Shadow = null }],
        new WorldMapMarkerTimes(8, 16, 4, 16, 4, 2),
        new WorldMapPortraitFade([20, 0], 4, 2),
        new WorldMapBox("picture", 8, 168, 0, 16, 176, 16, new WindowText("narration", "#393939", "#efffff", "#000008"), 3, new WorldMapNext("picture", "picture", 226, 196, 32, 12)));

    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory();

    public static TheoryData<string, WorldMapData> InvalidData => new()
    {
        { "no name", Example with { Pictures = [] } },
        { "no name", Example with { Pictures = ["picture", ""] } },
        { "map", Example with { Map = "other" } },
        { "map", Example with { EnglishMap = "other" } },
        { "map", Example with { Lines = "other" } },
        { "seen", Example with { View = Example.View with { Width = 0 } } },
        { "seen", Example with { View = Example.View with { TopEdge = [] } } },
        { "seen", Example with { View = Example.View with { BottomEdge = [WorldMapData.Brightest + 1] } } },
        { "seen", Example with { View = Example.View with { ScrollStep = 0 } } },
        { "region", Example with { Regions = [new(MapRegion.Verdane, "other")] } },
        { "region", Example with { Regions = [Example.Regions[0], Example.Regions[0]] } },
        { "light", Example with { Light = new WorldMapLight([], 2) } },
        { "light", Example with { Light = new WorldMapLight([WorldMapData.MostOfChannel + 1], 2) } },
        { "marker", Example with { Markers = [Marker with { Pieces = [] }] } },
        { "marker", Example with { Markers = [Marker with { Pieces = [new("other", 0, 0, Flipped: false)] }] } },
        { "marker", Example with { Markers = [Marker with { Marker = NarrationData.Markers }] } },
        { "marker", Example with { Markers = [Marker with { Shadow = new WorldMapShadow("other", 0, 0) }] } },
        { "marker", Example with { Markers = [Marker, Marker] } },
        { "times", Example with { MarkerTimes = Example.MarkerTimes with { ShadowSteps = 0 } } },
        { "fade", Example with { PortraitFade = Example.PortraitFade with { Floors = [] } } },
        { "box", Example with { Box = Example.Box with { Picture = "other" } } },
        { "box", Example with { Box = Example.Box with { LetterTicks = 0 } } },
        { "box", Example with { Box = Example.Box with { Next = Example.Box.Next with { DarkTicks = 32 } } } },
        { "box", Example with { Box = Example.Box with { Next = Example.Box.Next with { Bright = "other" } } } },
        { "color", Example with { Box = Example.Box with { Text = Example.Box.Text with { Soft = "#zzzzzz" } } } },
        { "color", Example with { Box = Example.Box with { Text = Example.Box.Text with { Stroke = "#fff" } } } },
        { "color", Example with { Box = Example.Box with { Text = Example.Box.Text with { Outline = "" } } } },
    };

    public void Dispose() => _folder.Delete(recursive: true);

    [Fact]
    public void SavedDataLoadsTheSame()
    {
        Example.Save(_folder.FullName);

        Assert.Equivalent(Example, WorldMapData.Load(_folder.FullName), strict: true);
    }

    [Fact]
    public void TheEnglishMapCanBeMissing()
    {
        (Example with { EnglishMap = null }).Save(_folder.FullName);

        Assert.Null(WorldMapData.Load(_folder.FullName).EnglishMap);
    }

    [Theory]
    [MemberData(nameof(InvalidData), DisableDiscoveryEnumeration = true)]
    public void InvalidDataIsRejected(string problem, WorldMapData data)
    {
        data.Save(_folder.FullName);

        var error = Assert.Throws<InvalidDataException>(() => WorldMapData.Load(_folder.FullName));

        Assert.Contains(problem, error.Message);
        Assert.Contains("Run the extractor again", error.Message);
    }

    [Theory]
    [InlineData("soft")]
    [InlineData("stroke")]
    [InlineData("outline")]
    public void LettersWithoutAColorAreExplained(string color)
    {
        Example.Save(_folder.FullName);
        var path = Path.Combine(_folder.FullName, "world-map.json");
        var file = JsonNode.Parse(File.ReadAllText(path))!;
        file["box"]!["text"]![color] = null;
        File.WriteAllText(path, file.ToJsonString());

        Assert.Contains("Run the extractor again", Assert.Throws<InvalidDataException>(() => WorldMapData.Load(_folder.FullName)).Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{}")]
    public void DamagedFilesAreExplained(string text)
    {
        File.WriteAllText(Path.Combine(_folder.FullName, "world-map.json"), text);

        Assert.Contains("Run the extractor again", Assert.Throws<InvalidDataException>(() => WorldMapData.Load(_folder.FullName)).Message);
    }
}
