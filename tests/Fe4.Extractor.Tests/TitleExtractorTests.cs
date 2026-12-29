using Fe4.Core.Data;

namespace Fe4.Extractor.Tests;

/// <summary>The pixels and the movements are compared with the original by tools/compare_title_with_game.py.</summary>
public sealed class TitleExtractorTests(ExtractedDataFixture fixture) : IClassFixture<ExtractedDataFixture>
{
    [Fact]
    public void EveryPictureIsDescribed()
    {
        var (data, pictures) = fixture.Title(translated: true);

        Assert.Equal(pictures.Keys.Order(), data.Pictures.Order());
        Assert.Equal(27, pictures.Count);
        Assert.Equal(11, data.Strokes.Length);
    }

    [Fact]
    public void TheEnglishRomOnlyBringsItsLetters()
    {
        var original = fixture.Title(translated: false);
        var translated = fixture.Title(translated: true);

        Assert.Null(original.Data.English);
        Assert.NotNull(translated.Data.English);
        Assert.Equivalent(original.Data.Japanese, translated.Data.Japanese, strict: true);
        Assert.All(original.Pictures, picture => AssertSame(picture.Value, translated.Pictures[picture.Key]));
        Assert.All(translated.Pictures.Keys.Except(original.Pictures.Keys), name => Assert.EndsWith("-english", name));
    }

    [Fact]
    public void TheBackgroundIsThatOfTheScreenOfSaving()
    {
        var background = fixture.Title(translated: false).Pictures["background"];

        Assert.Equal((ScreenData.Width, ScreenData.Height), (background.Width, background.Height));
        AssertSame(fixture.Screens.Pictures["save"], background);
        // So it cannot be made wider or taller either.
        var save = fixture.Screens.Data.Pictures.Single(picture => picture.Name == "save");
        Assert.Empty(save.Columns);
    }

    [Fact]
    public void ThePartsOfTheLettersDoNotOverlap()
    {
        var (data, pictures) = fixture.Title(translated: true);

        Assert.All([data.Japanese, data.English!], letters =>
        {
            var used = new HashSet<(int, int)>();
            foreach (var part in new[] { letters.Name, letters.Subtitle, letters.TradeMark, letters.Copyright })
            {
                var image = pictures[part.Picture];
                for (var i = 0; i < image.Width * image.Height; i++)
                {
                    var (y, x) = Math.DivRem(i, image.Width);
                    Assert.True(image[x, y].Alpha == 0 || used.Add((part.X + x, part.Y + y)), $"{part.Picture} covers another part at {x},{y}.");
                }
            }
        });
    }

    [Fact]
    public void TheSwordEndsInItsPlace()
    {
        var data = fixture.Title(translated: false).Data;

        Assert.Equal(19, data.Entrance.SwordPath.Length);
        Assert.Equal(new ScreenPoint(data.Sword.X, data.Sword.Y), data.Entrance.SwordPath[^1]);
        Assert.Equal([3, 7, 11], data.Entrance.SwordTrailDelays);
    }

    [Fact]
    public void EachThingHappensInItsFrame()
    {
        var data = fixture.Title(translated: false).Data;

        Assert.Equal(
            [
                new(0, TitleEvent.FadeIn), new(1, TitleEvent.AcceptsStart), new(58, TitleEvent.Light), new(90, TitleEvent.Shadow),
                new(908, TitleEvent.FadeOut), new(1054, TitleEvent.End),
            ],
            data.AtOnce);
        // The original has this song after another entry with a later frame, which it waits for.
        Assert.Equal(new TitleCue(0x110E, TitleEvent.LastSong), data.AfterIntro[1]);
        Assert.Equal(new TitleCue(0x1719, TitleEvent.Letters), data.AfterIntro[2]);
        Assert.Equal(new TitleCue(0x1C9F, TitleEvent.End), data.AfterIntro[^1]);
        Assert.Equal(new TitleShadowStep(4, 4, 6), data.ShadowSteps[^1]);
        Assert.Equal(new TitleExit(1, 2, 49), data.Exit);
    }

    [Theory]
    [InlineData(0x97F131, "routine")] // A routine of the title.
    [InlineData(0x97F57D, "brightness")]
    [InlineData(0x97F442, "letters")]
    [InlineData(0x99FDCE, "colors")] // How the flash changes them.
    [InlineData(0x99FEB7, "moves")] // What the sword adds to its tiles.
    [InlineData(0x9BF6B4, "instruction")]
    [InlineData(0x95EE77, "not loaded")]
    [InlineData(0xE02753, "shadow")]
    [InlineData(0x97EF5B, "last song")]
    [InlineData(0x97F160, "goes away")]
    [InlineData(0x97F164, "goes away")]
    [InlineData(0x97F195, "goes away")]
    [InlineData(0x97F12F, "unknown way", 0x85)] // That the fade goes on in every frame.
    [InlineData(0x97F13D, "unknown way", 0x85)] // The same, for the light.
    [InlineData(0x97F15F, "unknown way", 0x85)] // The same, for the colors that go dark.
    [InlineData(0x97F136, "unknown way", 0x05)] // That this one is called once.
    [InlineData(0x99FE92, "flies")]
    [InlineData(0x9BF72C, "unknown time", 0)] // How long the shadow takes to go down by one pixel.
    [InlineData(0x9BF74B, "unknown time", 0)]
    [InlineData(0x9BFA4C, "unknown time", 0)] // The same, for the name.
    public void UnknownValuesStopTheExtraction(int address, string problem, byte value = 0x7D)
    {
        var error = Assert.Throws<RomException>(() => new TitleExtractor(fixture.Damaged(address, value)).Extract());

        Assert.Contains(problem, error.Message);
    }

    private static void AssertSame(Image expected, Image actual)
    {
        Assert.Equal((expected.Width, expected.Height), (actual.Width, actual.Height));
        Assert.All(Enumerable.Range(0, expected.Width * expected.Height), i =>
            Assert.Equal(expected[i % expected.Width, i / expected.Width], actual[i % expected.Width, i / expected.Width]));
    }
}
