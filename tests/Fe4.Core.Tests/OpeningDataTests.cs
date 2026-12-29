using Fe4.Core.Data;

namespace Fe4.Core.Tests;

public sealed class OpeningDataTests : IDisposable
{
    private static readonly HistoryText Text = new("text", [new(66, 224, Year: null, "TITLE"), new(74, 256, 1, "The first line")]);

    private static readonly CardFade Fade = new([0, OpeningData.Brightest], [WindowShade.Darkest, 0]);

    private static readonly OpeningData Example = new(
        ["paper", "clouds", "text", "texture", "name"],
        new HistoryData(
            new ScreenPicture("paper", [], [new(224, 920, 64)]), "clouds", Text, Text, Song: 4, StartTicks: 16, ScrollTicks: 2, ScrollPixels: 863, CloudTicks: 1,
            HoldTicks: 128),
        new CardData(
            "texture", TextureTicks: 2, new TitleColor(1, 0, 0), [.. Enumerable.Range(0, ScreenData.Height).Select(y => new CardLine(y % 3, -y))], Fade, Fade,
            [new(0, 107, 200, new TitlePart("name", 64, 96), new TitlePart("name", 64, 80))]));

    private static readonly ChapterCard Prologue = Example.Card.Chapters[0];

    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory();

    private string File => Path.Combine(_folder.FullName, "opening.json");

    public static TheoryData<string, OpeningData> InvalidData => new()
    {
        { "picture", Example with { Pictures = [] } },
        { "picture", Example with { Pictures = [.. Example.Pictures, ""] } },
        { "paper", WithHistory(Example.History with { Clouds = "other" }) },
        { "paper", WithHistory(Example.History with { Paper = new ScreenPicture("other", [], []) }) },
        { "paper", WithHistory(Example.History with { Paper = new ScreenPicture("paper", [], [new(0, 8, 0)]) }) },
        { "text", WithHistory(Example.History with { Japanese = Text with { Lines = [] } }) },
        { "text", WithHistory(Example.History with { English = Text with { Picture = "other" } }) },
        { "text", WithHistory(Example.History with { English = Text with { Lines = [Text.Lines[1], Text.Lines[0]] } }) },
        { "text", WithHistory(Example.History with { English = Text with { Lines = [Text.Lines[0] with { Text = "" }] } }) },
        { "times", WithHistory(Example.History with { ScrollTicks = 0 }) },
        { "times", WithHistory(Example.History with { Song = 0 }) },
        { "texture", WithCard(Example.Card with { Texture = "other" }) },
        { "texture", WithCard(Example.Card with { TextureTicks = 0 }) },
        { "lines", WithCard(Example.Card with { Lines = [new(0, 0)] }) },
        { "fade", WithCard(Example.Card with { FadeIn = new CardFade([], []) }) },
        { "fade", WithCard(Example.Card with { FadeIn = Fade with { Shade = [0] } }) },
        { "fade", WithCard(Example.Card with { FadeOut = Fade with { Brightness = [0, OpeningData.Brightest + 1] } }) },
        { "fade", WithCard(Example.Card with { FadeOut = Fade with { Shade = [0, WindowShade.Darkest + 1] } }) },
        { "chapter", WithCard(Example.Card with { Chapters = [] }) },
        { "chapter", WithCard(Example.Card with { Chapters = [Prologue, Prologue] }) },
        { "chapter", WithCard(Example.Card with { Chapters = [Prologue with { HoldTicks = 0 }] }) },
        { "chapter", WithCard(Example.Card with { Chapters = [Prologue with { English = new TitlePart("other", 0, 0) }] }) },
    };

    public void Dispose() => _folder.Delete(recursive: true);

    [Fact]
    public void SavedDataLoadsTheSame()
    {
        Example.Save(_folder.FullName);

        Assert.Equivalent(Example, OpeningData.Load(_folder.FullName), strict: true);
    }

    [Fact]
    public void TheEnglishTextsAndTheSongCanBeMissing()
    {
        var original = Example with
        {
            History = Example.History with { English = null },
            Card = Example.Card with { Chapters = [Prologue with { English = null, Song = null }] },
        };
        original.Save(_folder.FullName);

        Assert.Equivalent(original, OpeningData.Load(_folder.FullName), strict: true);
    }

    [Theory]
    [MemberData(nameof(InvalidData), DisableDiscoveryEnumeration = true)]
    public void InvalidDataIsRejected(string problem, OpeningData data)
    {
        data.Save(_folder.FullName);

        var error = Assert.Throws<InvalidDataException>(() => OpeningData.Load(_folder.FullName));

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

        Assert.Contains("Run the extractor again", Assert.Throws<InvalidDataException>(() => OpeningData.Load(_folder.FullName)).Message);
    }

    [Fact]
    public void MissingFieldsAreNamed()
    {
        Example.Save(_folder.FullName);
        MissingField.Check(File, json => json["history"], "holdTicks", () => OpeningData.Load(_folder.FullName));

        Example.Save(_folder.FullName);
        MissingField.Check(File, json => json["card"]!["lines"]![0], "slide", () => OpeningData.Load(_folder.FullName));

        Example.Save(_folder.FullName);
        MissingField.Check(File, json => json["card"]!["chapters"]![0], "chapter", () => OpeningData.Load(_folder.FullName));
    }

    private static OpeningData WithHistory(HistoryData history) => Example with { History = history };

    private static OpeningData WithCard(CardData card) => Example with { Card = card };
}
