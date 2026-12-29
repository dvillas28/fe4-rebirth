using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fe4.Core.Data;

/// <summary>What the original draws its full screens with: the unit sheet, the lists of the map menu, the castle, the town, saving and the end of the game.</summary>
/// <param name="Bloodlines">The marks of the page of holy blood.</param>
/// <param name="RowGlow">What lights up the chosen row of the list of units.</param>
/// <param name="SwordTicks">How long each picture of the sword that points in the screen of saving lasts, in frames of the original.</param>
/// <param name="GameOverShadow">Where the shadow of the end of the game is in each frame, from its first place, as it moves away from the letters.</param>
public sealed record ScreenData(
    Screen[] Screens, ScreenPicture[] Pictures, BloodMark[] Bloodlines, RowGlow RowGlow, int[] SwordTicks, ScreenPoint[] GameOverShadow)
{
    public const int Width = 256;
    public const int Height = 224;

    private const string FileName = "screens.json";

    public static string PictureFile(string folder, string name) => Path.Combine(folder, $"{name}.png");

    public void Save(string folder)
    {
        Directory.CreateDirectory(folder);
        using var stream = File.Create(Path.Combine(folder, FileName));
        JsonSerializer.Serialize(stream, this, JsonFormat.Options);
    }

    public static ScreenData Load(string folder)
    {
        var path = Path.Combine(folder, FileName);
        try
        {
            using var stream = File.OpenRead(path);
            var data = JsonSerializer.Deserialize<ScreenData>(stream, JsonFormat.ExtractedData)
                ?? throw new InvalidDataException("It is empty.");
            data.Validate();
            return data;
        }
        catch (Exception error) when (error is JsonException or InvalidDataException)
        {
            throw new InvalidDataException(
                $"{path} does not describe the screens. {error.Message} Run the extractor again, as the README says.", error);
        }
    }

    private void Validate()
    {
        Require(
            Pictures is { Length: > 0 }
            && Pictures.All(picture => picture is { Name.Length: > 0, Columns: not null, Rows: not null }
                && picture.Columns.Concat(picture.Rows).All(part => part is { First: >= 0, Size: > 0 } && part.Last >= part.First)),
            "A picture has no name, or a part that repeats without a size.");
        Require(Pictures.DistinctBy(picture => picture.Name).Count() == Pictures.Length, "Two pictures have the same name.");
        Require(
            Screens is { Length: > 0 }
            && Screens.All(screen => screen is { Name.Length: > 0, Layers.Length: > 0, Shade: not null }
                && screen.Layers.All(layer => layer is { Lines: null or > 0 } && Pictures.Any(picture => picture.Name == layer.Picture))),
            "A screen has no name, or a layer without a picture.");
        Require(
            Screens.All(screen => screen.Shade.All(band => band is { Lines: > 0 } && IsLevel(band.Red) && IsLevel(band.Green) && IsLevel(band.Blue))
                && screen.Shade.Sum(band => band.Lines) is 0 or Height),
            $"The shade of a screen does not have {Height} lines, or has a level that is not between 0 and {WindowShade.Darkest}.");
        Require(
            Bloodlines is not null && Bloodlines.All(mark => mark is { Glint: not null, GlintTicks: > 0, GlintPause: > 0, MajorGlintTicks: null or > 0 }),
            "A bloodline has no glint.");
        Require(
            RowGlow is { Lines: > 0, Steps: > 0, Ticks: > 0, Colors: not null } && RowGlow.Colors.Length == RowGlow.Lines + RowGlow.Steps - 1
            && RowGlow.Colors.All(color => color is not null),
            "The glow of a row lacks colors.");
        Require(SwordTicks is { Length: > 0 } && SwordTicks.All(ticks => ticks > 0), "The sword does not move.");
        Require(GameOverShadow is { Length: > 0 } && GameOverShadow.All(place => place is not null), "The shadow of the end of the game does not move.");

        static bool IsLevel(int level) => level is >= 0 and <= WindowShade.Darkest;
    }

    private static void Require(bool condition, string problem)
    {
        if (!condition)
        {
            throw new InvalidDataException(problem);
        }
    }
}

/// <param name="Layers">From back to front. Behind them there is black.</param>
/// <param name="Shade">
/// What the original takes from the colors of the shaded layers, for the <see cref="ScreenData.Height"/> lines of the screen, from the top. Without bands, it takes nothing.
/// </param>
public sealed record Screen(string Name, ScreenLayer[] Layers, ShadeBand[] Shade);

/// <param name="Picture">See <see cref="ScreenData.PictureFile"/>.</param>
/// <param name="IsShaded">Whether <see cref="Screen.Shade"/> darkens it.</param>
/// <param name="Lines">How many of its first lines show, or null for all of them.</param>
public sealed record ScreenLayer(
    string Picture, [property: JsonRequired] int X, [property: JsonRequired] int Y, [property: JsonRequired] bool IsShaded, int? Lines = null);

/// <summary>Some lines in a row and how much each channel loses, out of <see cref="WindowShade.Darkest"/>.</summary>
public sealed record ShadeBand(
    [property: JsonRequired] int Lines, [property: JsonRequired] int Red, [property: JsonRequired] int Green, [property: JsonRequired] int Blue);

/// <param name="Columns">Where it can be made wider. It is empty if the original has nothing there that repeats.</param>
/// <param name="Rows">Where it can be made taller.</param>
public sealed record ScreenPicture(string Name, RepeatedPart[] Columns, RepeatedPart[] Rows);

/// <summary>
/// A part of a picture that can be drawn twice in a row without a seam: the <paramref name="Size"/> pixels that start at
/// <paramref name="First"/>, at <paramref name="Last"/>, or at any tile between them.
/// </summary>
public sealed record RepeatedPart([property: JsonRequired] int First, [property: JsonRequired] int Last, [property: JsonRequired] int Size);

public sealed record ScreenPoint([property: JsonRequired] int X, [property: JsonRequired] int Y);

/// <summary>Where the page of holy blood has each bloodline, and how fast the glints of a unit that has it go. The places are those of the screen.</summary>
/// <param name="Crest">Null for Loptous, whose crest is only in the page of who has all of its blood.</param>
/// <param name="GlintTicks">How long each of its pictures lasts, in frames of the original. The first one lasts <paramref name="GlintPause"/> after each round.</param>
/// <param name="MajorGlint">Of the second one, for who has all of the blood. It has no pause.</param>
public sealed record BloodMark(
    [property: JsonRequired] HolyBloodline Bloodline,
    ScreenPoint? Crest,
    ScreenPoint Glint,
    [property: JsonRequired] int GlintTicks,
    [property: JsonRequired] int GlintPause,
    ScreenPoint? MajorGlint,
    int? MajorGlintTicks);

/// <summary>A light that goes over a row again and again. In that row it takes the place of the shade.</summary>
/// <param name="Lines">How tall the row is.</param>
/// <param name="Steps">Step <c>n</c> uses the <paramref name="Lines"/> colors that start at <c>n</c>.</param>
/// <param name="Ticks">How long each step lasts, in frames of the original.</param>
/// <param name="Colors">What each line adds to the channels. A negative one takes from them.</param>
public sealed record RowGlow(
    [property: JsonRequired] int Lines, [property: JsonRequired] int Steps, [property: JsonRequired] int Ticks, LineLight[] Colors);

public sealed record LineLight([property: JsonRequired] int Red, [property: JsonRequired] int Green, [property: JsonRequired] int Blue);
