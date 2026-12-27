using Fe4.Core.Data;

namespace Fe4.Extractor.Tests;

public sealed class BackdropExtractorTests(ExtractedDataFixture fixture) : IClassFixture<ExtractedDataFixture>
{
    private const int Fountain = 0;
    private const int Hallway = 4;

    [Fact]
    public void OnlyTheWaterAndTheTorchesMove()
    {
        var (data, pictures) = fixture.Backdrops;

        Assert.Equal(6, data.Pictures.Length);
        Assert.Equal((new BackdropPicture(3, 5), new BackdropPicture(5, 5)), (data.Pictures[Fountain], data.Pictures[Hallway]));
        Assert.All(data.Pictures.Where((_, i) => i is not (Fountain or Hallway)), picture => Assert.Equal(1, picture.Frames));
        Assert.All(
            data.Pictures.Zip(pictures),
            pair => Assert.Equal((256, 88 * pair.First.Frames), (pair.Second.Width, pair.Second.Height)));
        // Few pixels change, and never all the picture.
        Assert.InRange(MovingPixels(Fountain).Length, 1, 200);
        Assert.InRange(MovingPixels(Hallway).Length, 1, 2000);
    }

    /// <summary>The three colors of the water take turns, so in a cycle each of its pixels has all of them.</summary>
    [Fact]
    public void WaterGoesThroughItsThreeColors()
    {
        var picture = fixture.Backdrops.Pictures[Fountain];

        Assert.All(
            MovingPixels(Fountain),
            i => Assert.Equal(
                [new Rgba(0, 99, 173, 255), new Rgba(0, 132, 173, 255), new Rgba(0, 156, 173, 255)],
                Enumerable.Range(0, 3).Select(frame => picture[i % 256, i / 256 + frame * 88]).OrderBy(color => color.Green)));
    }

    private int[] MovingPixels(int number)
    {
        var picture = fixture.Backdrops.Pictures[number];
        return
        [
            .. Enumerable.Range(0, 256 * 88).Where(i => Enumerable.Range(1, picture.Height / 88 - 1).Any(
                frame => picture[i % 256, i / 256 + frame * 88] != picture[i % 256, i / 256])),
        ];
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
