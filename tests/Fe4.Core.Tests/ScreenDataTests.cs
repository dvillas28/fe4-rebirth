using Fe4.Core.Data;

namespace Fe4.Core.Tests;

public sealed class ScreenDataTests : IDisposable
{
    private static readonly ScreenLayer Layer = new("town", 0, 0, IsShaded: true);
    private static readonly BloodMark Mark = new(HolyBloodline.Baldr, new(1, 2), new(3, 4), 11, 25, new(5, 6), 7);

    private static readonly ScreenData Example = new(
        [new Screen("town", [Layer, Layer with { Y = 8, Lines = 4 }], [new ShadeBand(200, 0, 0, 0), new ShadeBand(24, 6, 3, WindowShade.Darkest)])],
        [new ScreenPicture("town", [new RepeatedPart(8, 16, 24)], [])],
        [Mark, new BloodMark(HolyBloodline.Loptous, null, new(3, 4), 11, 25, null, null)],
        new RowGlow(2, 2, 6, [new(3, 3, 0), new(0, 0, -4), new(1, 1, 0)]),
        [6, 46],
        [new(1, 1), new(1, 2)]);

    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory();

    private string File => Path.Combine(_folder.FullName, "screens.json");

    public static TheoryData<string, ScreenData> InvalidData => new()
    {
        { "picture", Example with { Pictures = [] } },
        { "picture", Example with { Pictures = [new ScreenPicture("", [], [])] } },
        { "same name", Example with { Pictures = [.. Example.Pictures, Example.Pictures[0]] } },
        { "repeats", Example with { Pictures = [new ScreenPicture("town", [new RepeatedPart(8, 0, 24)], [])] } },
        { "repeats", Example with { Pictures = [new ScreenPicture("town", [], [new RepeatedPart(0, 0, 0)])] } },
        { "screen", Example with { Screens = [] } },
        { "layer", Example with { Screens = [new Screen("town", [], [])] } },
        { "layer", Example with { Screens = [new Screen("town", [Layer with { Picture = "castle" }], [])] } },
        { "layer", Example with { Screens = [new Screen("town", [Layer with { Lines = 0 }], [])] } },
        { "shade", Example with { Screens = [new Screen("town", [Layer], [new ShadeBand(0, 0, 0, 0)])] } },
        { "shade", Example with { Screens = [new Screen("town", [Layer], [new ShadeBand(224, 0, WindowShade.Darkest + 1, 0)])] } },
        { "shade", Example with { Screens = [new Screen("town", [Layer], [new ShadeBand(223, 0, 0, 0)])] } },
        { "glint", Example with { Bloodlines = [Mark with { Glint = null! }] } },
        { "bloodline", Example with { Bloodlines = [Mark with { GlintTicks = 0 }] } },
        { "bloodline", Example with { Bloodlines = [Mark with { MajorGlintTicks = 0 }] } },
        { "glow", Example with { RowGlow = Example.RowGlow with { Steps = 3 } } },
        { "sword", Example with { SwordTicks = [] } },
        { "shadow", Example with { GameOverShadow = [] } },
    };

    public void Dispose() => _folder.Delete(recursive: true);

    [Fact]
    public void SavedDataLoadsTheSame()
    {
        Example.Save(_folder.FullName);

        Assert.Equivalent(Example, ScreenData.Load(_folder.FullName), strict: true);
    }

    [Theory]
    [MemberData(nameof(InvalidData), DisableDiscoveryEnumeration = true)]
    public void InvalidDataIsRejected(string problem, ScreenData data)
    {
        data.Save(_folder.FullName);

        var error = Assert.Throws<InvalidDataException>(() => ScreenData.Load(_folder.FullName));

        Assert.Contains(problem, error.Message);
        Assert.Contains("Run the extractor again", error.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{}")]
    public void DamagedFilesAreExplained(string text)
    {
        System.IO.File.WriteAllText(File, text);

        Assert.Contains("Run the extractor again", Assert.Throws<InvalidDataException>(() => ScreenData.Load(_folder.FullName)).Message);
    }

    [Fact]
    public void MissingFieldsAreNamed()
    {
        Example.Save(_folder.FullName);
        MissingField.Check(File, json => json["screens"]![0]!["layers"]![0], "isShaded", () => ScreenData.Load(_folder.FullName));

        Example.Save(_folder.FullName);
        MissingField.Check(File, json => json["screens"]![0]!["shade"]![0], "lines", () => ScreenData.Load(_folder.FullName));

        Example.Save(_folder.FullName);
        MissingField.Check(File, json => json["bloodlines"]![0], "glintPause", () => ScreenData.Load(_folder.FullName));
    }
}
