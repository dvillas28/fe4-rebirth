using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fe4.Core.Data;

/// <summary>
/// The title screen of the original: what it has, from back to front, and how each part comes in. It is drawn in a screen of
/// <see cref="ScreenData.Width"/> by <see cref="ScreenData.Height"/> pixels, and the times are in its frames.
/// </summary>
/// <param name="Pictures">See <see cref="PictureFile"/>.</param>
/// <param name="Background">Fills the screen.</param>
/// <param name="Strokes">The emblem behind the letters, in the order in which it is drawn. The first ones go in front of the others.</param>
/// <param name="Sword">In front of the emblem and behind the letters.</param>
/// <param name="Japanese">The letters of the Japanese ROM.</param>
/// <param name="English">Those of the English ROM, or null without it.</param>
/// <param name="ShadowSteps">Where the shadow of the letters is in each frame and how much it takes from each channel. The last one stays.</param>
/// <param name="FadeIn">The brightness of each frame when the title opens at once, from 0 to <see cref="Brightest"/>.</param>
/// <param name="FadeOut">The same, for when nobody presses anything.</param>
/// <param name="AfterIntro">What happens when the intro plays to its end. The times count from the start of the intro.</param>
/// <param name="AtOnce">What happens when the intro is skipped. The times count from when the title opens, with everything in place.</param>
public sealed record TitleData(
    string[] Pictures,
    TitlePart Background,
    TitlePart[] Strokes,
    TitlePart Sword,
    TitleLetters Japanese,
    TitleLetters? English,
    TitleShadowStep[] ShadowSteps,
    TitleEntrance Entrance,
    TitleExit Exit,
    int[] FadeIn,
    int[] FadeOut,
    TitleCue[] AfterIntro,
    TitleCue[] AtOnce)
{
    public const int Brightest = 15;

    private const string FileName = "title.json";

    public static string PictureFile(string folder, string name) => Path.Combine(folder, $"{name}.png");

    public void Save(string folder)
    {
        Directory.CreateDirectory(folder);
        using var stream = File.Create(Path.Combine(folder, FileName));
        JsonSerializer.Serialize(stream, this, JsonFormat.Options);
    }

    public static TitleData Load(string folder)
    {
        var path = Path.Combine(folder, FileName);
        try
        {
            using var stream = File.OpenRead(path);
            var data = JsonSerializer.Deserialize<TitleData>(stream, JsonFormat.ExtractedData)
                ?? throw new InvalidDataException("It is empty.");
            data.Validate();
            return data;
        }
        catch (Exception error) when (error is JsonException or InvalidDataException)
        {
            throw new InvalidDataException(
                $"{path} does not describe the title screen. {error.Message} Run the extractor again, as the README says.", error);
        }
    }

    private void Validate()
    {
        Require(Pictures is { Length: > 0 } && Pictures.All(name => name is { Length: > 0 }), "A picture has no name.");
        Require(IsPart(Background) && IsPart(Sword) && Strokes is { Length: > 0 } && Strokes.All(IsPart), "A part of the title has no picture.");
        Require(AreLetters(Japanese) && (English is null || AreLetters(English)), "The letters of the title lack a picture, or the places of their light.");
        Require(ShadowSteps is { Length: > 0 } && ShadowSteps.All(step => step is { Level: >= 0 and <= WindowShade.Darkest }), "The shadow has no steps, or an unknown level.");
        Require(
            Entrance is { LettersTicks: > 0, FlashTicks: > 0, FallHeight: > 0, FallTicks: > 0, SubtitleColor: not null, SubtitleTicks: > 0, BackgroundStep: > 0, SwordPath.Length: > 0, SwordTrailDelays.Length: 3 }
            && Entrance.SwordPath.All(place => place is not null) && Entrance.SwordTrailDelays.All(delay => delay > 0) && IsPart(Entrance.SwordTrail),
            "The entrance of the title lacks something.");
        Require(Exit is { LettersTicks: > 0, SpritesTicks: > 0, Ticks: > 0 }, "The exit of the title has no times.");
        Require(IsFade(FadeIn) && IsFade(FadeOut), $"A fade has no frames, or a brightness that is not between 0 and {Brightest}.");
        Require(AreCues(AfterIntro) && AreCues(AtOnce), "What happens in the title is empty or out of order.");
        Require(AfterIntro.Count(cue => cue.What == TitleEvent.Stroke) == Strokes.Length, "A stroke of the emblem is never drawn.");

        bool IsPart(TitlePart? part) => part is not null && Pictures.Contains(part.Picture);

        bool AreLetters(TitleLetters? letters) =>
            letters is { LightPlaces.Length: > 0, Shadows.Length: > 0 } && letters.LightPlaces.All(place => place is not null)
            && new[] { letters.Name, letters.Subtitle, letters.TradeMark, letters.Copyright }.All(IsPart)
            && letters.Shadows.All(shadow => shadow is { Level: null or (>= 0 and <= WindowShade.Darkest) } && Pictures.Contains(shadow.Picture))
            && Pictures.Contains(letters.Light);

        static bool IsFade(int[]? levels) => levels is { Length: > 0 } && levels.All(level => level is >= 0 and <= Brightest);

        static bool AreCues(TitleCue[]? cues) =>
            cues is { Length: > 0 } && cues.All(cue => cue is { At: >= 0 }) && cues.Zip(cues.Skip(1)).All(pair => pair.First.At <= pair.Second.At)
            && cues[^1].What == TitleEvent.End;
    }

    private static void Require(bool condition, string problem)
    {
        if (!condition)
        {
            throw new InvalidDataException(problem);
        }
    }
}

/// <param name="Picture">See <see cref="TitleData.PictureFile"/>.</param>
public sealed record TitlePart(string Picture, [property: JsonRequired] int X, [property: JsonRequired] int Y);

/// <summary>The letters of one of the ROMs, in front of everything else, and what depends on their shape.</summary>
/// <param name="Subtitle">With its plate.</param>
/// <param name="Shadows">They darken the background and the emblem, but not the sword. They move together, as <see cref="TitleData.ShadowSteps"/> says.</param>
/// <param name="Light">The picture of the light that crosses the letters. Its colors are added to theirs, and only show over them.</param>
/// <param name="LightPlaces">Where that picture is in each frame. It wraps around in both directions. Then it goes away, when the shadow appears.</param>
public sealed record TitleLetters(
    TitlePart Name, TitlePart Subtitle, TitlePart TradeMark, TitlePart Copyright, TitleShadow[] Shadows, string Light, ScreenPoint[] LightPlaces);

/// <param name="Picture">Black where the shadow falls.</param>
/// <param name="Level">What each channel loses, or null if it is what <see cref="TitleData.ShadowSteps"/> says.</param>
public sealed record TitleShadow(string Picture, [property: JsonRequired] int X, [property: JsonRequired] int Y, int? Level = null);

/// <param name="X">How far to the right of its place.</param>
/// <param name="Y">How far below.</param>
/// <param name="Level">What each channel loses, out of <see cref="WindowShade.Darkest"/>.</param>
public sealed record TitleShadowStep([property: JsonRequired] int X, [property: JsonRequired] int Y, [property: JsonRequired] int Level);

/// <summary>How the parts come in after the intro.</summary>
/// <param name="LettersTicks">While the letters appear over the end of the intro, how long each channel takes to grow by one, out of 31.</param>
/// <param name="FlashTicks">After they turn white, how long each channel takes to get one closer to its color.</param>
/// <param name="FallHeight">How far above its place the name starts.</param>
/// <param name="FallTicks">How long it takes to go down by one pixel. The subtitle is still that far above its place if it appears before the end.</param>
/// <param name="SubtitleColor">The only color that the subtitle has when it appears.</param>
/// <param name="SubtitleTicks">How long each of its channels takes to get one closer to its color.</param>
/// <param name="BackgroundStep">How many pixels each half of the background comes in per frame, one from each side, until they meet.</param>
/// <param name="SwordPath">Where the picture of the sword is in each frame.</param>
/// <param name="SwordTrail">What the sword leaves behind, in its last place.</param>
/// <param name="SwordTrailDelays">
/// How many frames behind the sword each trace is, from nearest to farthest. The first one always shows, the second one in even frames, and
/// the third one in odd ones. They end with the first stroke of the emblem.
/// </param>
public sealed record TitleEntrance(
    [property: JsonRequired] int LettersTicks,
    [property: JsonRequired] int FlashTicks,
    [property: JsonRequired] int FallHeight,
    [property: JsonRequired] int FallTicks,
    TitleColor SubtitleColor,
    [property: JsonRequired] int SubtitleTicks,
    [property: JsonRequired] int BackgroundStep,
    ScreenPoint[] SwordPath,
    TitlePart SwordTrail,
    int[] SwordTrailDelays);

/// <summary>
/// How the title goes away after pressing Start. The letters, the emblem and the sword are left with half of each channel, are added to the
/// background instead of covering it, and then go dark. The background stays, because it is also that of the screen of saving.
/// </summary>
/// <param name="LettersTicks">How long the letters take to lose one of each channel.</param>
/// <param name="SpritesTicks">The same, for the emblem and the sword.</param>
/// <param name="Ticks">How long it takes until the next screen.</param>
public sealed record TitleExit([property: JsonRequired] int LettersTicks, [property: JsonRequired] int SpritesTicks, [property: JsonRequired] int Ticks);

/// <summary>A color of the console, whose channels go from 0 to 31.</summary>
public sealed record TitleColor([property: JsonRequired] int Red, [property: JsonRequired] int Green, [property: JsonRequired] int Blue);

public sealed record TitleCue([property: JsonRequired] int At, [property: JsonRequired] TitleEvent What);

public enum TitleEvent
{
    /// <summary>The song of the intro starts.</summary>
    IntroSong,

    /// <summary>The song that goes on until the title starts.</summary>
    LastSong,

    /// <summary>The name appears over the end of the intro.</summary>
    Letters,

    /// <summary>The name turns white, with a sound.</summary>
    Flash,

    /// <summary>The name goes down to its place.</summary>
    Fall,

    Subtitle,

    Sword,

    Background,

    /// <summary>The copyright and the trade mark appear, without a transition.</summary>
    Marks,

    /// <summary>The light crosses the letters.</summary>
    Light,

    /// <summary>The next stroke of the emblem is drawn.</summary>
    Stroke,

    /// <summary>
    /// From here on, pressing Start leaves the title. Before that, it goes to the title at once, but for a moment while it is put together.
    /// </summary>
    AcceptsStart,

    Shadow,

    FadeIn,

    FadeOut,

    /// <summary>The demonstration starts, and after it, the intro again.</summary>
    End,
}
