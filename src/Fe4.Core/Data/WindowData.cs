using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Fe4.Core.Data;

/// <summary>What the original draws its windows with: over the map, in conversations, in fights and in the options.</summary>
/// <param name="Shades">What darkens some of the windows from top to bottom.</param>
/// <param name="Texts">The colors of the letters on each window.</param>
/// <param name="Armies">Of the prologue, in the order of their numbers.</param>
public sealed record WindowData(WindowPicture[] Pictures, WindowShade[] Shades, WindowText[] Texts, ArmyColors[] Armies)
{
    /// <summary>The color of a window that is of no army.</summary>
    public const string Plain = "plain";

    private const string FileName = "windows.json";

    public static string PictureFile(string folder, string name, string color) => Path.Combine(folder, $"{name}-{color}.png");

    public void Save(string folder)
    {
        Directory.CreateDirectory(folder);
        using var stream = File.Create(Path.Combine(folder, FileName));
        JsonSerializer.Serialize(stream, this, JsonFormat.Options);
    }

    public static WindowData Load(string folder)
    {
        var path = Path.Combine(folder, FileName);
        try
        {
            using var stream = File.OpenRead(path);
            var data = JsonSerializer.Deserialize<WindowData>(stream, JsonFormat.ExtractedData)
                ?? throw new InvalidDataException("It is empty.");
            data.Validate();
            return data;
        }
        catch (Exception error) when (error is JsonException or InvalidDataException)
        {
            throw new InvalidDataException(
                $"{path} does not describe the windows. {error.Message} Run the extractor again, as the README says.", error);
        }
    }

    private void Validate()
    {
        Require(
            Pictures is { Length: > 0 }
            && Pictures.All(picture => picture is { Name.Length: > 0, Margin: >= 0, Colors.Length: > 0 } && picture.Colors.All(color => color is { Length: > 0 })),
            "A picture has no name or no colors.");
        Require(
            Shades is not null
            && Shades.All(shade => shade is { Name.Length: > 0, Levels.Length: > 0 } && shade.Levels.All(level => level is >= 0 and <= WindowShade.Darkest)),
            $"A shade has no lines, or one that is not between 0 and {WindowShade.Darkest}.");
        Require(
            Texts is not null && Texts.All(text => text is { Name.Length: > 0, Soft: not null, Stroke: not null, Outline: not null }),
            "A text has no name or lacks a color.");
        Require(Armies is { Length: > 0 } && Armies.All(army => army is { Fight: >= 0, Emblem: >= 0 }), "An army has no colors.");
    }

    private static void Require(bool condition, string problem)
    {
        if (!condition)
        {
            throw new InvalidDataException(problem);
        }
    }
}

/// <summary>A window, or a part of one, in each of its colors. See <see cref="WindowData.PictureFile"/>.</summary>
/// <param name="Margin">
/// How many pixels of each side are the border. What is between them repeats to make a window of another size. With 0,
/// the picture is the whole window.
/// </param>
/// <param name="Colors">
/// Each <see cref="Allegiance"/> to the player, the number that <see cref="ArmyColors.Fight"/> has, or <see cref="WindowData.Plain"/>.
/// </param>
public sealed record WindowPicture(string Name, [property: JsonRequired] int Margin, string[] Colors);

/// <param name="Levels">
/// For each line of the window, from the top, how much the original takes from red, green and blue, out of <see cref="Darkest"/>.
/// </param>
public sealed record WindowShade(string Name, int[] Levels)
{
    public const int Darkest = 31;
}

/// <summary>The three colors of a letter, as #rrggbb.</summary>
/// <param name="Soft">Of the pixels that smooth the stroke.</param>
/// <param name="Outline">Of what surrounds the stroke: darker on a light one, and lighter on a dark one.</param>
public sealed partial record WindowText(string Name, string Soft, string Stroke, string Outline)
{
    internal bool HasColors => new[] { Soft, Stroke, Outline }.All(color => color is not null && Color().IsMatch(color));

    [GeneratedRegex(@"^#[0-9a-f]{6}\z")]
    private static partial Regex Color();
}

/// <param name="Fight">The color of its windows in a fight.</param>
/// <param name="Emblem">The number of its emblem, in a fight and when its phase starts.</param>
public sealed record ArmyColors([property: JsonRequired] int Fight, [property: JsonRequired] int Emblem);
