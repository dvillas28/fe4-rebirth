using Fe4.Core.Data;

namespace Fe4.Core.Tests;

public sealed class TitleDataTests : IDisposable
{
    private static readonly TitlePart Part = new("picture", 1, -2);
    private static readonly TitleLetters Letters = new(Part, Part, Part, Part, [new("picture", 3, 4), new("picture", 5, 6, Level: 7)], "picture", [new(-1, 0), new(2, -3)]);

    private static readonly TitleData Example = new(
        ["picture"],
        Part,
        [Part, Part],
        Part,
        Letters,
        Letters,
        [new(0, 0, 9), new(1, 2, WindowShade.Darkest)],
        new TitleEntrance(3, 2, 32, 4, new TitleColor(0, 1, 2), 4, 16, [new(-5, 6)], Part, [3, 7, 11]),
        new TitleExit(1, 2, 49),
        [0, 8, TitleData.Brightest],
        [14, 0],
        [new(0, TitleEvent.IntroSong), new(4, TitleEvent.Stroke), new(4, TitleEvent.Stroke), new(9, TitleEvent.End)],
        [new(0, TitleEvent.FadeIn), new(9, TitleEvent.End)]);

    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory();

    private string File => Path.Combine(_folder.FullName, "title.json");

    public static TheoryData<string, TitleData> InvalidData => new()
    {
        { "picture", Example with { Pictures = [] } },
        { "picture", Example with { Pictures = ["picture", ""] } },
        { "picture", Example with { Background = Part with { Picture = "other" } } },
        { "picture", Example with { Strokes = [] } },
        { "letters", Example with { Japanese = Letters with { Subtitle = Part with { Picture = "other" } } } },
        { "letters", Example with { English = Letters with { LightPlaces = [] } } },
        { "letters", Example with { English = Letters with { Light = "other" } } },
        { "letters", Example with { Japanese = Letters with { Shadows = [new("picture", 0, 0, WindowShade.Darkest + 1)] } } },
        { "shadow", Example with { ShadowSteps = [] } },
        { "shadow", Example with { ShadowSteps = [new(0, 0, -1)] } },
        { "entrance", Example with { Entrance = Example.Entrance with { FallTicks = 0 } } },
        { "entrance", Example with { Entrance = Example.Entrance with { SwordPath = [] } } },
        { "entrance", Example with { Entrance = Example.Entrance with { SwordTrailDelays = [3, 7] } } },
        { "exit", Example with { Exit = new TitleExit(1, 0, 49) } },
        { "fade", Example with { FadeIn = [] } },
        { "fade", Example with { FadeOut = [TitleData.Brightest + 1] } },
        { "order", Example with { AtOnce = [new(9, TitleEvent.FadeIn), new(0, TitleEvent.End)] } },
        { "order", Example with { AtOnce = [new(0, TitleEvent.FadeIn)] } },
        { "stroke", Example with { AfterIntro = [new(4, TitleEvent.Stroke), new(9, TitleEvent.End)] } },
    };

    public void Dispose() => _folder.Delete(recursive: true);

    [Fact]
    public void SavedDataLoadsTheSame()
    {
        Example.Save(_folder.FullName);

        Assert.Equivalent(Example, TitleData.Load(_folder.FullName), strict: true);
    }

    [Fact]
    public void TheEnglishLettersCanBeMissing()
    {
        (Example with { English = null }).Save(_folder.FullName);

        Assert.Null(TitleData.Load(_folder.FullName).English);
    }

    [Theory]
    [MemberData(nameof(InvalidData), DisableDiscoveryEnumeration = true)]
    public void InvalidDataIsRejected(string problem, TitleData data)
    {
        data.Save(_folder.FullName);

        var error = Assert.Throws<InvalidDataException>(() => TitleData.Load(_folder.FullName));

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

        Assert.Contains("Run the extractor again", Assert.Throws<InvalidDataException>(() => TitleData.Load(_folder.FullName)).Message);
    }

    [Fact]
    public void MissingFieldsAreNamed()
    {
        Example.Save(_folder.FullName);
        MissingField.Check(File, json => json["sword"], "x", () => TitleData.Load(_folder.FullName));

        Example.Save(_folder.FullName);
        MissingField.Check(File, json => json["atOnce"]![0], "at", () => TitleData.Load(_folder.FullName));
    }
}
