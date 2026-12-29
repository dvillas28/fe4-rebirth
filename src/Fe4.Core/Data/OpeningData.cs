using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fe4.Core.Data;

/// <summary>
/// What the original shows around the narration of a new game: before it, the history of Jugdral, and after it, the card with the name of
/// the chapter. They are drawn in a screen of <see cref="ScreenData.Width"/> by <see cref="ScreenData.Height"/> pixels, and the times are
/// in its frames.
/// </summary>
/// <param name="Pictures">See <see cref="PictureFile"/>.</param>
public sealed record OpeningData(string[] Pictures, HistoryData History, CardData Card)
{
    public const int Brightest = 15;

    private const string FileName = "opening.json";

    public static string PictureFile(string folder, string name) => Path.Combine(folder, $"{name}.png");

    public void Save(string folder)
    {
        Directory.CreateDirectory(folder);
        using var stream = File.Create(Path.Combine(folder, FileName));
        JsonSerializer.Serialize(stream, this, JsonFormat.Options);
    }

    public static OpeningData Load(string folder)
    {
        var path = Path.Combine(folder, FileName);
        try
        {
            using var stream = File.OpenRead(path);
            var data = JsonSerializer.Deserialize<OpeningData>(stream, JsonFormat.ExtractedData)
                ?? throw new InvalidDataException("It is empty.");
            data.Validate();
            return data;
        }
        catch (Exception error) when (error is JsonException or InvalidDataException)
        {
            throw new InvalidDataException(
                $"{path} does not describe the history and the card of the chapter. {error.Message} Run the extractor again, as the README says.", error);
        }
    }

    private void Validate()
    {
        Require(Pictures is { Length: > 0 } && Pictures.All(name => name is { Length: > 0 }), "A picture has no name.");
        Require(
            History is { Paper: { Columns: not null, Rows: not null } paper } && Pictures.Contains(paper.Name) && Pictures.Contains(History.Clouds)
            && paper.Columns.Concat(paper.Rows).All(part => part is { First: >= 0, Size: > 0 } && part.Last >= part.First),
            "The history has no picture of its paper or its clouds, or a part of the paper repeats without a size.");
        Require(IsText(History.Japanese) && (History.English is null || IsText(History.English)), "The text of the history has no picture, or no lines in order.");
        Require(
            History is { Song: > 0, StartTicks: > 0, ScrollTicks: > 0, ScrollPixels: > 0, CloudTicks: > 0, HoldTicks: > 0 }, "The history has no song or no times.");
        Require(
            Card is { Background: not null, TextureTicks: > 0 } && Pictures.Contains(Card.Texture) && Card.Lines is { Length: ScreenData.Height }
            && Card.Lines.All(line => line is not null),
            $"The card has no texture or no time for it, or does not have {ScreenData.Height} lines.");
        Require(
            IsFade(Card.FadeIn) && IsFade(Card.FadeOut),
            $"A fade of the card has no frames, or a level that is not between 0 and {Brightest}, or {WindowShade.Darkest} for the letters.");
        Require(
            Card.Chapters is { Length: > 0 }
            && Card.Chapters.All(chapter => chapter is { Chapter: >= 0, Song: null or > 0, HoldTicks: > 0 } && IsPart(chapter.Japanese) && (chapter.English is null || IsPart(chapter.English)))
            && Card.Chapters.DistinctBy(chapter => chapter.Chapter).Count() == Card.Chapters.Length,
            "A chapter has no picture of its name or no time, or is repeated.");

        bool IsPart(TitlePart? part) => part is not null && Pictures.Contains(part.Picture);

        bool IsText(HistoryText? text) =>
            text is { Lines.Length: > 0 } && Pictures.Contains(text.Picture)
            && text.Lines.All(line => line is { X: >= 0, Y: >= 0, Year: null or > 0, Text.Length: > 0 })
            && text.Lines.Zip(text.Lines.Skip(1)).All(pair => pair.First.Y < pair.Second.Y);

        static bool IsFade(CardFade? fade) =>
            fade is { Brightness.Length: > 0, Shade: not null } && fade.Shade.Length == fade.Brightness.Length
            && fade.Brightness.All(level => level is >= 0 and <= Brightest) && fade.Shade.All(level => level is >= 0 and <= WindowShade.Darkest);
    }

    private static void Require(bool condition, string problem)
    {
        if (!condition)
        {
            throw new InvalidDataException(problem);
        }
    }
}

/// <summary>
/// The history of Jugdral, on a paper that goes up. Its text goes up with it, and the clouds, which only show as a tint of the letters, go
/// up on their own.
/// </summary>
/// <param name="Paper">All of it, from the picture of the screen of saving down to its end. Its first <see cref="ScreenData.Height"/> lines are the first screen.</param>
/// <param name="Clouds">
/// What the letters lose from each channel, depending on where they are on the screen. The picture repeats in both directions. Where it starts depends
/// on how long the previous menu was open.
/// </param>
/// <param name="Song">Its number in the original.</param>
/// <param name="StartTicks">How long the paper waits before it starts to go up.</param>
/// <param name="ScrollTicks">How long the paper and the text take to go up by one pixel.</param>
/// <param name="ScrollPixels">How far they go. The last line of the paper never shows.</param>
/// <param name="CloudTicks">How long the clouds take to go up by one pixel, only while the paper moves.</param>
/// <param name="HoldTicks">How long the end stays.</param>
public sealed record HistoryData(
    ScreenPicture Paper,
    string Clouds,
    HistoryText Japanese,
    HistoryText? English,
    [property: JsonRequired] int Song,
    [property: JsonRequired] int StartTicks,
    [property: JsonRequired] int ScrollTicks,
    [property: JsonRequired] int ScrollPixels,
    [property: JsonRequired] int CloudTicks,
    [property: JsonRequired] int HoldTicks);

/// <param name="Picture">The letters of the original, with the years. It has the size of the paper and goes over it.</param>
/// <param name="Lines">What it says, to write it with other letters.</param>
public sealed record HistoryText(string Picture, HistoryLine[] Lines);

/// <param name="X">Where its first letter starts, which is further to the right when the line goes on with the previous one.</param>
/// <param name="Y">Where its 16 pixels start, from the top of the paper.</param>
/// <param name="Year">What the original shows before it, with three digits.</param>
public sealed record HistoryLine([property: JsonRequired] int X, [property: JsonRequired] int Y, int? Year, string Text);

/// <summary>The card with the name of a chapter. Only the letters show, over a plain color.</summary>
/// <param name="Texture">
/// What is added to the letters, depending on where they are on the screen. The picture repeats in both directions and goes up all the time. Where it
/// starts depends on how long the game has been on.
/// </param>
/// <param name="TextureTicks">How long it takes to go up by one pixel.</param>
/// <param name="Background">The color of the screen.</param>
/// <param name="Lines">For each line of the screen, from the top.</param>
/// <param name="FadeIn">It counts from the first frame of the card.</param>
/// <param name="FadeOut">It counts from the end of <see cref="ChapterCard.HoldTicks"/>. After it, the screen is black.</param>
public sealed record CardData(
    string Texture, [property: JsonRequired] int TextureTicks, TitleColor Background, CardLine[] Lines, CardFade FadeIn, CardFade FadeOut, ChapterCard[] Chapters);

/// <param name="Wave">How far to the left of its place the texture is.</param>
/// <param name="Slide">
/// How far to the right of their place the letters start. They get one pixel closer in each frame until they arrive. In the first frame of
/// <see cref="CardData.FadeIn"/>, which is still black, they have already done it twice.
/// </param>
public sealed record CardLine([property: JsonRequired] int Wave, [property: JsonRequired] int Slide);

/// <summary>How the card appears or goes away, frame by frame.</summary>
/// <param name="Brightness">Of the whole screen, from 0 to <see cref="OpeningData.Brightest"/>.</param>
/// <param name="Shade">What each channel of the letters loses, out of <see cref="WindowShade.Darkest"/>, before the texture is added.</param>
public sealed record CardFade(int[] Brightness, int[] Shade);

/// <param name="Chapter">0 is the prologue.</param>
/// <param name="Song">Its number in the original, or null if the music does not change.</param>
/// <param name="HoldTicks">How long the card stays between both fades.</param>
/// <param name="Japanese">The name in the Japanese ROM.</param>
/// <param name="English">In the English one, or null without it.</param>
public sealed record ChapterCard([property: JsonRequired] int Chapter, int? Song, [property: JsonRequired] int HoldTicks, TitlePart Japanese, TitlePart? English);
