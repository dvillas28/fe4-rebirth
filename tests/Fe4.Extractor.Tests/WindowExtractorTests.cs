using Fe4.Core.Data;

namespace Fe4.Extractor.Tests;

/// <summary>The pixels are compared with the original by tools/compare_windows_with_game.py.</summary>
public sealed class WindowExtractorTests(ExtractedDataFixture fixture) : IClassFixture<ExtractedDataFixture>
{
    [Fact]
    public void EveryPictureIsDescribed()
    {
        var (data, pictures) = fixture.Windows;

        Assert.Equal(
            pictures.Keys.Order(),
            data.Pictures.SelectMany(picture => picture.Colors.Select(color => (picture.Name, color))).Order());
        Assert.All(data.Pictures, picture => Assert.All(picture.Colors, color =>
        {
            var image = pictures[(picture.Name, color)];
            Assert.True(image.Width > picture.Margin * 2 && image.Height > picture.Margin * 2);
        }));
    }

    [Fact]
    public void ColorsDoNotChangeTheShape()
    {
        var (data, pictures) = fixture.Windows;

        Assert.All(data.Pictures.Where(picture => picture.Name != "emblem"), picture =>
        {
            var shapes = picture.Colors.Select(color => ShapeOf(pictures[(picture.Name, color)])).Distinct();
            Assert.Single(shapes);
        });
    }

    [Theory]
    [InlineData("menu", "own", "enemy")]
    [InlineData("terrain", "own", "neutral")]
    [InlineData("unit", "own", "allied")]
    [InlineData("fight", "6", "7")]
    [InlineData("scene-left", "6", "7")]
    [InlineData("phase", "own", "enemy")]
    public void EachSideHasItsColors(string name, string one, string other)
    {
        var pictures = fixture.Windows.Pictures;

        Assert.NotEqual(PixelsOf(pictures[(name, one)]), PixelsOf(pictures[(name, other)]));
    }

    [Theory]
    [InlineData("castle-name", 32, 14)]
    [InlineData("fight", 32, 11)]
    [InlineData("experience", 24, 9)]
    [InlineData("fight-notice", 32, 15)]
    [InlineData("options", 224, 9)]
    [InlineData("scene-status", 80, 12)]
    [InlineData("scene-level", 80, 12)]
    [InlineData("scene-experience", 32, 8)]
    public void ShadesGoDarkerDownTheWindow(string name, int lines, int darkest)
    {
        var levels = fixture.Windows.Data.Shades.Single(shade => shade.Name == name).Levels;

        Assert.Equal((lines, 0, darkest), (levels.Length, levels[0], levels.Max()));
        Assert.Equal(levels.Order(), levels);
    }

    [Fact]
    public void ArmiesHaveTheirColorsAndEmblem()
    {
        var data = fixture.Windows.Data;

        // Sigurd, Evans, Yngvi and Arvis.
        Assert.Equal([new(6, 3), new(7, 13), new(8, 2), new(8, 8)], data.Armies);
        Assert.All(data.Armies, army => Assert.Contains($"{army.Fight}", ColorsOf("fight")));
        Assert.All(data.Armies, army => Assert.Contains($"{army.Emblem}", ColorsOf("emblem")));

        string[] ColorsOf(string name) => data.Pictures.Single(picture => picture.Name == name).Colors;
    }

    [Theory]
    [InlineData(0x80E98F, 0x21, "$21")] // A shade that does not darken the three channels.
    [InlineData(0x858A1B, 9, "9x3")] // The size of the pattern of the menus.
    [InlineData(0x85C7C5, 0, "window of the unit")]
    [InlineData(0x858051, 0, "does not repeat")] // The dialogue box.
    public void UnknownValueStopsTheExtraction(int address, byte value, string problem) => Assert.Contains(
        problem, Assert.Throws<RomException>(() => new WindowExtractor(fixture.Damaged(address, value)).Extract()).Message);

    [Fact]
    public void WhatIsMissingStopsTheExtraction() =>
        Assert.Throws<RomException>(() => new WindowExtractor(new Rom(new byte[0x100000])).Extract());

    private static string ShapeOf(Image image) => string.Concat(PixelsOf(image).Select(color => color.Alpha > 0 ? '#' : '.'));

    private static IEnumerable<Rgba> PixelsOf(Image image) =>
        Enumerable.Range(0, image.Width * image.Height).Select(i => image[i % image.Width, i / image.Width]);
}
