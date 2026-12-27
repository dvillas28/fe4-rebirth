using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Fe4.Core.Data;

/// <summary>How units look on the map: their sprites, the colors of each side and which sprite each class uses.</summary>
/// <remarks>
/// A sprite's picture is a grid of square cells. The first row holds the frames of the unit standing, and
/// the others hold it walking left, right, up and down.
/// Frames the original never shows are empty, such as a ballista walking right.
/// </remarks>
/// <param name="Short">The cells of units on foot.</param>
/// <param name="Tall">The cells of mounted and flying units.</param>
/// <param name="Standing">Columns of the first row.</param>
/// <param name="Walking">Columns of the other rows.</param>
/// <param name="WalkOffsets">Sets of nudges, which tall sprites choose from.</param>
/// <param name="Classes">The rules of each class, by its number.</param>
public sealed partial record MapSpriteData(
    MapSpriteCell Short,
    MapSpriteCell Tall,
    FrameSequence Standing,
    FrameSequence Walking,
    MapSpriteWalkOffsets[] WalkOffsets,
    MapSpriteColors Colors,
    MapCursorData Cursor,
    MapSprite[] Sprites,
    MapSpriteRule[][] Classes)
{
    public const int Columns = 4;
    public const int Rows = 5;
    public const int StandingFrames = 3;
    public const int WalkingFrames = 4;
    public const int Facings = 4;

    private const string FileName = "map-sprites.json";

    public void Save(string folder)
    {
        Directory.CreateDirectory(folder);
        using var stream = File.Create(Path.Combine(folder, FileName));
        JsonSerializer.Serialize(stream, this, JsonFormat.Options);
    }

    public static MapSpriteData Load(string folder)
    {
        var path = Path.Combine(folder, FileName);
        try
        {
            using var stream = File.OpenRead(path);
            var sprites = JsonSerializer.Deserialize<MapSpriteData>(stream, JsonFormat.ExtractedData)
                ?? throw new InvalidDataException("It is empty.");
            sprites.Validate();
            return sprites;
        }
        catch (Exception error) when (error is JsonException or InvalidDataException)
        {
            throw new InvalidDataException($"{path} does not describe the map sprites. {error.Message} Run the extractor again, as the README says.", error);
        }
    }

    /// <summary>Returns the sprite of a unit: the one of the first rule of its class that fits.</summary>
    public MapSprite SpriteOf(int classId, Gender gender, int characterId)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(classId);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(classId, Classes.Length);
        var rule = Classes[classId].First(rule => rule.Fits(gender, characterId));
        return Sprites.First(sprite => sprite.Name == rule.Sprite);
    }

    /// <summary>Throws if something is missing, out of range or refers to nothing.</summary>
    public void Validate()
    {
        Require(Short is { Size: > 0 } && Tall is { Size: > 0 }, "A cell needs a size.");
        ValidateSequence(Standing, nameof(Standing), StandingFrames);
        ValidateSequence(Walking, nameof(Walking), WalkingFrames);
        Require(
            WalkOffsets is not null && WalkOffsets.All(set => IsGrid(set?.X) && IsGrid(set?.Y)),
            $"Each set of walk offsets needs {Facings} rows of {WalkingFrames}.");
        ValidateColors();
        Require(
            Cursor is { CornerSize: > 0, Closed.Ticks: > 0, Open.Ticks: > 0 },
            "The cursor needs a size and the ticks of its two positions.");

        Require(Sprites is { Length: > 0 }, "There are no sprites.");
        foreach (var sprite in Sprites!)
        {
            Require(!string.IsNullOrEmpty(sprite?.Name), "A sprite has no name.");
            Require(
                sprite!.WalkOffsets is null || (sprite.WalkOffsets >= 0 && sprite.WalkOffsets < WalkOffsets!.Length),
                $"{sprite.Name} uses the set of walk offsets {sprite.WalkOffsets}, which does not exist.");
        }

        var names = Sprites.Select(sprite => sprite.Name).ToHashSet();
        Require(names.Count == Sprites.Length, "The name of a sprite is repeated.");
        Require(Classes is { Length: > 0 }, "There are no classes.");
        for (var i = 0; i < Classes!.Length; i++)
        {
            var rules = Classes[i];
            Require(
                rules is { Length: > 0 } && rules[^1] is { Gender: null, Character: null },
                $"The last rule of class {i} must fit every unit.");
            var unknown = rules!.FirstOrDefault(rule => rule is null || !names.Contains(rule.Sprite));
            Require(unknown is null, $"Class {i} uses the sprite {unknown?.Sprite}, which does not exist.");
        }
    }

    private static void ValidateSequence(FrameSequence? sequence, string name, int frames) => Require(
        sequence is { Frames.Length: > 0, TicksPerFrame: > 0 }
            && sequence.Frames.All(frame => frame >= 0 && frame < frames),
        $"{name} needs ticks and frames between 0 and {frames - 1}.");

    private static bool IsGrid(int[][]? rows) =>
        rows?.Length == Facings && rows.All(row => row?.Length == WalkingFrames);

    private void ValidateColors()
    {
        string[]?[] sides = [Colors?.Player, Colors?.Enemy, Colors?.Allied, Colors?.Neutral, Colors?.Gray];
        Require(
            sides.All(side => side is { Length: > 0 } && side.Length == sides[0]!.Length),
            "Every side needs the same number of colors.");
        var wrong = sides.SelectMany(side => side!).FirstOrDefault(color => color is null || !HexColor().IsMatch(color));
        Require(wrong is null, $"{wrong} is not a color. Write it as #rrggbb.");
        // Pictures have the player's colors, so a repeated one could not be told apart.
        Require(sides[0]!.Distinct().Count() == sides[0]!.Length, "One of the player's colors is repeated.");
    }

    private static void Require(bool condition, string problem)
    {
        if (!condition)
        {
            throw new InvalidDataException(problem);
        }
    }

    [GeneratedRegex("^#[0-9a-f]{6}$")]
    private static partial Regex HexColor();
}

/// <summary>A cell of a sprite's picture, and where it goes from the top left corner of the unit's tile.</summary>
public sealed record MapSpriteCell(int Size, int X, int Y);

/// <summary>Frames that play over and over.</summary>
/// <param name="TicksPerFrame">How long each one stays, in sixtieths of a second.</param>
public sealed record FrameSequence(int[] Frames, int TicksPerFrame);

/// <summary>What to add to the position of a walking sprite. A row for each facing and a column for each frame.</summary>
public sealed record MapSpriteWalkOffsets(
    [property: JsonConverter(typeof(RowsConverter))] int[][] X,
    [property: JsonConverter(typeof(RowsConverter))] int[][] Y);

/// <summary>The colors of each side, as #rrggbb. Pictures use the player's, and the color at the same place replaces it.</summary>
/// <param name="Gray">Units asleep, and those of the player that have acted.</param>
public sealed record MapSpriteColors(string[] Player, string[] Enemy, string[] Allied, string[] Neutral, string[] Gray)
{
    public string[] Of(Allegiance side) => side switch
    {
        Allegiance.Own => Player,
        Allegiance.Enemy => Enemy,
        Allegiance.Allied => Allied,
        Allegiance.Neutral => Neutral,
        _ => throw new ArgumentOutOfRangeException(nameof(side)),
    };
}

/// <summary>The four corners around a tile, which close and open. Its picture has them together, and below them the ones for when a unit is selected.</summary>
public sealed record MapCursorData(int CornerSize, MapCursorPosition Closed, MapCursorPosition Open);

/// <param name="Near">Where the left and top corners go, from the top left corner of the tile.</param>
/// <param name="Far">Where the right and bottom ones go.</param>
/// <param name="Ticks">How long it stays, in sixtieths of a second.</param>
public sealed record MapCursorPosition(int Near, int Far, int Ticks);

/// <param name="Name">Also the name of its picture.</param>
/// <param name="HasStandingFrames">False for Oifey as a child, who is only seen walking.</param>
/// <param name="WalkOffsets">The number of its set, if it has one.</param>
public sealed record MapSprite(string Name, bool IsTall, bool HasStandingFrames, int? WalkOffsets);

/// <summary>Gives a sprite to the units of a class.</summary>
/// <param name="Gender">If missing, any.</param>
/// <param name="Character">If missing, any.</param>
public sealed record MapSpriteRule(string Sprite, Gender? Gender, int? Character)
{
    public bool Fits(Gender gender, int characterId) =>
        (Gender is null || Gender == gender) && (Character is null || Character == characterId);
}
