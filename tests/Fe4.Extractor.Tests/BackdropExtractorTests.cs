using Fe4.Core.Data;

namespace Fe4.Extractor.Tests;

public sealed class BackdropExtractorTests(ExtractedDataFixture fixture) : IClassFixture<ExtractedDataFixture>
{
    private const int Hallway = 4;

    [Fact]
    public void OnlyTheTorchesOfTheHallwayMove()
    {
        var (data, pictures) = fixture.Backdrops;

        Assert.Equal(6, data.Pictures.Length);
        Assert.Equal(new BackdropPicture(5, 5), data.Pictures[Hallway]);
        Assert.All(data.Pictures.Where((_, i) => i != Hallway), picture => Assert.Equal(1, picture.Frames));
        Assert.All(
            data.Pictures.Zip(pictures),
            pair => Assert.Equal((256, 88 * pair.First.Frames), (pair.Second.Width, pair.Second.Height)));
        // Few pixels change, and never all the picture.
        var hallway = pictures[Hallway];
        var moving = Enumerable.Range(0, 256 * 88).Count(
            i => Enumerable.Range(1, 4).Any(frame => hallway[i % 256, i / 256 + frame * 88] != hallway[i % 256, i / 256]));
        Assert.InRange(moving, 1, 2000);
    }

    [Fact]
    public void NothingIsTransparent() => Assert.All(
        fixture.Backdrops.Pictures,
        picture => Assert.DoesNotContain(
            Enumerable.Range(0, picture.Width * picture.Height),
            i => picture[i % picture.Width, i / picture.Width].Alpha != byte.MaxValue));

    [Fact]
    public void WhatIsMissingStopsTheExtraction() =>
        Assert.Throws<RomException>(() => new BackdropExtractor(new Rom(new byte[0x100000])).Extract());
}
