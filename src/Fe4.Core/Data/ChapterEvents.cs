using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fe4.Core.Data;

/// <summary>What happens in a chapter apart from the orders of its armies.</summary>
/// <param name="Opening">
/// What goes before the first turn: only <see cref="StageStep"/> and <see cref="RememberForever"/>, because the units are
/// already in their places.
/// </param>
/// <param name="Rules">In the order in which the original looks at them.</param>
/// <param name="MapChanges">What <see cref="ChangeMap"/> does, in order.</param>
/// <param name="Talks">Who can start a conversation, apart from <see cref="WantToTalk"/>.</param>
/// <param name="HomeLines">Of those who can find who they love at home in this chapter.</param>
public sealed record ChapterEvents(
    EventStep[] Opening, EventRule[] Rules, MapChangeRule[] MapChanges, TalkPair[] Talks, HomeLines[] HomeLines)
{
    /// <summary>The numbers of what can happen in a chapter go from 0 to this, without including it.</summary>
    public const int EventCount = 80;

    /// <summary>The numbers of what can happen in the whole game go from 0 to this, without including it.</summary>
    public const int LastingEventCount = 256;

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var stream = File.Create(path);
        JsonSerializer.Serialize(stream, this, JsonFormat.Options);
    }

    /// <param name="chapter">The one the events are for.</param>
    public static ChapterEvents Load(string path, ChapterData chapter)
    {
        try
        {
            using var stream = File.OpenRead(path);
            var events = JsonSerializer.Deserialize<ChapterEvents>(stream, JsonFormat.ExtractedData)
                ?? throw new InvalidDataException("It is empty.");
            events.Validate(chapter);
            return events;
        }
        catch (NotSupportedException error)
        {
            throw new InvalidDataException(
                $"{path} is incomplete. Steps require 'step' and occurrences require 'what'. {error.Message} Run the extractor again.",
                error);
        }
        catch (Exception error) when (error is JsonException or InvalidDataException)
        {
            throw new InvalidDataException(
                $"{path} does not have the events of the chapter. {error.Message} Run the extractor again, as the README says.",
                error);
        }
    }

    /// <summary>Throws if something is missing or refers to nothing in the chapter.</summary>
    public void Validate(ChapterData chapter)
    {
        Require(Opening is not null, "The opening is missing.");
        Require(Rules is not null, "The rules are missing.");
        Require(MapChanges is not null, "The changes of the map are missing.");
        Require(Talks is not null, "The conversations are missing.");
        Require(HomeLines is not null, "What the couples say at home is missing.");
        ValidateSteps(Opening, chapter, "The opening");
        Require(
            Opening!.All(IsForOpening),
            $"The opening changes the battle with {Opening!.FirstOrDefault(step => !IsForOpening(step))}.");
        for (var i = 0; i < Rules!.Length; i++)
        {
            var name = $"rules[{i}]";
            Require(Rules[i] is { If: not null }, $"{name} is empty.");
            RequireEvents([.. Rules[i].If.Select(check => check.Event), .. Rules[i].Once is { } once ? [once] : Array.Empty<int>()], name);
            Require(Rules[i].When is not null || Rules[i].Once is null, $"{name} waits for nothing, so it cannot happen only once.");
            ValidateSteps(Rules[i].Then, chapter, name);
        }

        foreach (var rule in MapChanges!)
        {
            Require(rule?.Change?.Tiles is { } rows && rows.All(row => row is not null), "A change of the map is empty.");
            RequireEvents([rule!.Event], "A change of the map");
            foreach (var (x, y, number) in rule.Change.Changed)
            {
                RequireOnMap(x, y, chapter, "A change of the map");
                Require(number is >= 0 and < MapData.TileCount, $"A change of the map has the tile {number}, which does not exist.");
            }
        }

        Require(Talks!.All(talk => talk is not null), "A conversation is empty.");
        RequireEvents(Talks!.Select(talk => talk.Event), "A conversation");
        Require(HomeLines!.All(lines => lines is not null), "What someone says at home is empty.");
        Require(
            HomeLines!.Select(lines => lines.CharacterId).Distinct().Count() == HomeLines!.Length,
            "A character says different things at home.");
        foreach (var lines in HomeLines!)
        {
            Require(
                lines.Event is null or (>= 0 and < LastingEventCount),
                $"Character {lines.CharacterId} has the lasting event {lines.Event}, which does not exist.");
        }
    }

    private static bool IsForOpening(EventStep step) => step is StageStep or RememberForever;

    private static void ValidateSteps(IReadOnlyList<EventStep>? steps, ChapterData chapter, string name)
    {
        Require(steps is not null, $"{name} has no steps.");
        foreach (var step in steps!)
        {
            Require(step is not null, $"{name} has an empty step.");
            Require(step is not WorldMapStep, $"{name} has {step!.GetType().Name}, which only a narration can have.");
            switch (step)
            {
                case Remember(var number):
                    RequireEvents([number], name);
                    break;
                case Forget(var number):
                    RequireEvents([number], name);
                    break;
                case RememberForever(var number):
                    Require(number is >= 0 and < LastingEventCount, $"{name} has the lasting event {number}, which does not exist.");
                    break;
                case IfHappened(var number, var then, var otherwise):
                    RequireEvents([number], name);
                    ValidateSteps(then, chapter, name);
                    ValidateSteps(otherwise, chapter, name);
                    break;
                case Arrive arrive:
                    RequireOnMap(arrive.X, arrive.Y, chapter, name);
                    RequireOnMap(arrive.FromX, arrive.FromY, chapter, name);
                    RequireArmy(arrive.Army);
                    break;
                case ArriveFromGroup(var unit, var walk):
                    RequireUnit(unit, walk, chapter.ArrivingUnits);
                    break;
                case ShowUnit(var unit, var walk):
                    RequireUnit(unit, walk, chapter.StartingUnits);
                    break;
                case GiveCastle(var army, var castle):
                    RequireArmy(army);
                    RequireCastle(castle);
                    break;
                case GuardCastle guard:
                    RequireCastle(guard.Castle);
                    break;
                case GoIntoCastle enter:
                    RequireCastle(enter.Castle);
                    break;
                case WalkAlong { Moves: null } or ScrollCameraAlong { Moves: null }:
                    Require(false, $"{name} has a walk without moves.");
                    break;
            }
        }

        void RequireArmy(int army) =>
            Require(army >= 0 && army < chapter.Armies.Length, $"{name} refers to army {army}, which does not exist.");

        void RequireCastle(int id) => Require(
            chapter.Locations.Any(place => place.Id == id && place.Kind == LocationKind.Castle),
            $"{name} refers to location {id}, which is not a castle.");

        void RequireUnit(int unit, ArrivalWalk? walk, UnitPlacement[] units)
        {
            Require(unit >= 0 && unit < units.Length, $"{name} refers to unit {unit} of a group of {units.Length}.");
            if (walk is not null)
            {
                RequireOnMap(walk.FromX, walk.FromY, chapter, name);
            }
        }
    }

    private static void RequireEvents(IEnumerable<int> numbers, string name)
    {
        foreach (var number in numbers)
        {
            Require(number is >= 0 and < EventCount, $"{name} has the event {number}, but they go from 0 to {EventCount - 1}.");
        }
    }

    private static void RequireOnMap(int x, int y, ChapterData chapter, string name) => Require(
        x >= 0 && x < chapter.MapWidth && y >= 0 && y < chapter.MapHeight,
        $"{name} uses ({x}, {y}), off the {chapter.MapWidth}x{chapter.MapHeight} map.");

    private static void Require(bool condition, string problem)
    {
        if (!condition)
        {
            throw new InvalidDataException(problem);
        }
    }
}

/// <summary>What happens when something else does.</summary>
/// <param name="When">
/// Null if it does not wait for anything, and only depends on <paramref name="If"/>. Then it is looked at whatever happens.
/// Of the rules that wait for the same action, only the first one runs. Several can run when a phase begins.
/// </param>
/// <param name="Once">An event that happens with the rule and keeps it from happening again. Null if it can repeat.</param>
/// <param name="If">All of them must hold.</param>
public sealed record EventRule(Occurrence? When, int? Once, EventCheck[] If, EventStep[] Then);

/// <param name="Event">Its number in the chapter.</param>
/// <param name="Happened">Whether it must have happened, or must not have.</param>
public sealed record EventCheck([property: JsonRequired] int Event, [property: JsonRequired] bool Happened);

/// <summary>Tiles that are replaced once something has happened.</summary>
/// <param name="Event">Its number in the chapter.</param>
public sealed record MapChangeRule([property: JsonRequired] int Event, TileChange Change);

/// <summary>Two characters that can talk until they do.</summary>
/// <param name="Event">The conversation, by its number in the chapter.</param>
/// <param name="CharacterId">Who can start it.</param>
public sealed record TalkPair(
    [property: JsonRequired] int Event, [property: JsonRequired] int CharacterId, [property: JsonRequired] int TargetId);

/// <summary>What a character says when it and who it loves meet at home.</summary>
/// <param name="Greeting">When it arrives. Where the ROM has it.</param>
/// <param name="Reply">When it was already there. Where the ROM has it.</param>
/// <param name="Event">
/// The conversation, by its number in the whole game, because each couple has it only once. Only women have it.
/// </param>
public sealed record HomeLines(
    [property: JsonRequired] int CharacterId, [property: JsonRequired] int Greeting, [property: JsonRequired] int Reply, int? Event);
