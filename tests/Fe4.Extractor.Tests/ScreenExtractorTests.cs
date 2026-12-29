using Fe4.Core.Data;

namespace Fe4.Extractor.Tests;

/// <summary>The pixels are compared with the original by tools/compare_screens_with_game.py.</summary>
public sealed class ScreenExtractorTests(ExtractedDataFixture fixture) : IClassFixture<ExtractedDataFixture>
{
    [Fact]
    public void ThePrologueHasItsScreens()
    {
        var (data, pictures) = fixture.Screens;

        Assert.Equal(
            [
                "sheet", "blood", "units", "items", "items-order", "skills", "armies", "army", "courtyard", "courtyard-commands", "town",
                "secondhand", "repair", "depot", "augury", "class-change", "save", "game-over",
            ],
            data.Screens.Select(screen => screen.Name));
        Assert.Equal(pictures.Keys.Order(), data.Pictures.Select(picture => picture.Name).Order());
    }

    [Fact]
    public void LayersFillTheScreen()
    {
        var (data, pictures) = fixture.Screens;

        // The screen of saving and the end of the game have black around.
        Assert.All(data.Screens.Where(screen => screen.Name is not ("save" or "game-over")), screen =>
        {
            for (var i = 0; i < ScreenData.Width * ScreenData.Height; i++)
            {
                var (y, x) = Math.DivRem(i, ScreenData.Width);
                // The last line of the header does not show in this page, and nothing takes its place.
                Assert.True(
                    screen.Name == "blood" && y == 87
                    || screen.Layers.Any(layer =>
                    {
                        var image = pictures[layer.Picture];
                        var (left, top) = (x - layer.X, y - layer.Y);
                        return left >= 0 && left < image.Width && top >= 0 && top < Math.Min(image.Height, layer.Lines ?? image.Height) && image[left, top].Alpha > 0;
                    }),
                    $"{screen.Name} has a hole at {x},{y}.");
            }
        });
    }

    [Fact]
    public void RepeatedPartsLeaveNoSeam()
    {
        var (data, pictures) = fixture.Screens;

        Assert.All(data.Pictures, picture =>
        {
            var image = pictures[picture.Name];
            foreach (var first in picture.Columns.SelectMany(part => Enumerable.Range(0, (part.Last - part.First) / 8 + 1).Select(i => (Start: part.First + i * 8, part.Size))))
            {
                Assert.All(Enumerable.Range(0, image.Height), y => Assert.Equal(image[first.Start, y], image[first.Start + first.Size, y]));
            }

            foreach (var first in picture.Rows.SelectMany(part => Enumerable.Range(0, (part.Last - part.First) / 8 + 1).Select(i => (Start: part.First + i * 8, part.Size))))
            {
                Assert.All(Enumerable.Range(0, image.Width), x => Assert.Equal(image[x, first.Start], image[x, first.Start + first.Size]));
            }
        });
    }

    [Theory]
    [InlineData("sheet", 24)] // The frames of the menus can be wider and taller.
    [InlineData("units", 24)]
    [InlineData("items", 24)]
    [InlineData("skills", 24)]
    [InlineData("secondhand", 8)]
    public void PlainScreensCanGrow(string name, int rows)
    {
        var data = fixture.Screens.Data;

        Assert.All(data.Screens.Single(screen => screen.Name == name).Layers, layer =>
        {
            var picture = data.Pictures.Single(picture => picture.Name == layer.Picture);
            Assert.NotEmpty(picture.Columns);
            Assert.NotEmpty(picture.Rows);
        });
        Assert.Contains(data.Pictures.Single(picture => picture.Name == data.Screens.Single(screen => screen.Name == name).Layers[^1].Picture).Rows, part => part.Size == rows);
    }

    [Theory]
    [InlineData("courtyard")]
    [InlineData("save")]
    public void DrawingsCannotGrow(string name)
    {
        var picture = fixture.Screens.Data.Pictures.Single(picture => picture.Name == name);

        Assert.Empty(picture.Columns);
    }

    [Theory]
    [InlineData("sheet", 0, 9, 9)]
    [InlineData("town", 0, 13, 13)]
    [InlineData("items", 0, 9, 9)]
    [InlineData("units", 0, 11, 11)]
    public void ShadesDarkenTheScreen(string name, int first, int last, int darkest)
    {
        var shade = fixture.Screens.Data.Screens.Single(screen => screen.Name == name).Shade;

        Assert.Equal(ScreenData.Height, shade.Sum(band => band.Lines));
        Assert.All(shade, band => Assert.True(band.Red == band.Green && band.Green == band.Blue));
        Assert.Equal((first, last, darkest), (shade[0].Red, shade[^1].Red, shade.Max(band => band.Red)));
    }

    [Fact]
    public void EachShopHasItsShade()
    {
        var screens = fixture.Screens.Data.Screens;

        Assert.Equal([new(72, 0, 0, 0), new(152, 2, 2, 2)], ShadeOf("secondhand"));
        Assert.Equal([new(72, 0, 0, 0), new(152, 6, 3, 2)], ShadeOf("repair"));
        Assert.Equal([new(72, 0, 0, 0), new(152, 3, 3, 3)], ShadeOf("depot"));
        Assert.Empty(ShadeOf("augury"));

        ShadeBand[] ShadeOf(string name) => screens.Single(screen => screen.Name == name).Shade;
    }

    [Fact]
    public void EveryBloodlineHasItsMarks()
    {
        var marks = fixture.Screens.Data.Bloodlines;

        Assert.Equal(Enum.GetValues<HolyBloodline>(), marks.Select(mark => mark.Bloodline));
        Assert.Equal(new BloodMark(HolyBloodline.Baldr, new(86, 108), new(112, 117), 11, 25, new(108, 113), 7), marks[0]);
        Assert.Equal(12, marks.Select(mark => mark.Crest).OfType<ScreenPoint>().Distinct().Count());
        // The crest of Loptous is not in this page.
        Assert.Equal(new BloodMark(HolyBloodline.Loptous, null, new(124, 160), 11, 25, null, null), marks[^1]);
    }

    [Fact]
    public void WhatMovesHasItsTimes()
    {
        var data = fixture.Screens.Data;

        Assert.Equal([6, 6, 6, 46], data.SwordTicks);
        Assert.Equal((16, 22, 6), (data.RowGlow.Lines, data.RowGlow.Steps, data.RowGlow.Ticks));
        // It goes from adding yellow to taking blue, and back.
        Assert.Equal(new LineLight(3, 3, 0), data.RowGlow.Colors[0]);
        Assert.Contains(new LineLight(0, 0, -4), data.RowGlow.Colors);
        Assert.Equal((22, new ScreenPoint(1, 1), new ScreenPoint(4, 8)), (data.GameOverShadow.Length, data.GameOverShadow[0], data.GameOverShadow[^1]));
    }

    [Theory]
    [InlineData(0x899240, 0x60, "shade")] // A shade that does not darken the three channels.
    [InlineData(0x8BB9FC, 0x02, "does the unknown")] // A light that neither adds nor takes.
    [InlineData(0x8BB9FD, 0x20, "every channel")]
    [InlineData(0x8BBA80, 0x01, "row 0")]
    [InlineData(0x898ED9, 0x03, "sprites")]
    [InlineData(0x80DFA7, 0x07, "banner")]
    [InlineData(0x91E4B3, 0x03, "sword")]
    [InlineData(0x87C6DC, 0x20, "shadow")]
    [InlineData(0x8BB9A9, 0x03, "steps")]
    [InlineData(0x898FD4, 0x00, "time 0")] // The glints of holy blood.
    [InlineData(0x899081, 0x00, "time 0")]
    [InlineData(0x898E20, 0x00, "time 0")]
    [InlineData(0x8BB9B9, 0x00, "time 0")] // The light of a row.
    [InlineData(0x8AB23E, 0xFF, "unknown line 255")] // Where the shade of the shops starts.
    [InlineData(0x899261, 0x80, "unknown band")] // More lines than the console counts at once.
    public void UnknownValueStopsTheExtraction(int address, byte value, string problem) => Assert.Contains(
        problem, Assert.Throws<RomException>(() => new ScreenExtractor(fixture.Damaged(address, value)).Extract()).Message);

    [Fact]
    public void AShadowThatDoesNotMoveStopsTheExtraction()
    {
        const int places = 0x07C6DC;
        var image = fixture.Original.FileBytes(0, 0x400000).ToArray();
        image[places] = image[places + 1] = 0;

        Assert.Contains("does not move", Assert.Throws<RomException>(() => new ScreenExtractor(new Rom(image)).Extract()).Message);
    }

    [Fact]
    public void WhatIsMissingStopsTheExtraction() =>
        Assert.Throws<RomException>(() => new ScreenExtractor(new Rom(new byte[0x100000])).Extract());
}
