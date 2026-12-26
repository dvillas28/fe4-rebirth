using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fe4.Core.Data;

/// <summary>What the armies that the game controls want to do in a chapter.</summary>
/// <param name="Armies">
/// For each army, by its number, the plan of each of its groups. A unit follows the one of its
/// <see cref="UnitPlacement.Ai"/>. A group without a plan does nothing.
/// </param>
public sealed record PlanData(IReadOnlyDictionary<int, PlanStep[]>[] Armies)
{
    /// <summary>The original numbers the groups from 1 to this, and they act in that order.</summary>
    public const int GroupCount = 8;

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var stream = File.Create(path);
        JsonSerializer.Serialize(stream, this, JsonFormat.Options);
    }

    /// <param name="chapter">The one the plans are for.</param>
    public static PlanData Load(string path, ChapterData chapter)
    {
        try
        {
            using var stream = File.OpenRead(path);
            var plans = JsonSerializer.Deserialize<PlanData>(stream, JsonFormat.ExtractedData)
                ?? throw new InvalidDataException("It is empty.");
            plans.Validate(chapter);
            return plans;
        }
        catch (NotSupportedException error)
        {
            throw new InvalidDataException(
                $"{path} is incomplete. Plan steps require 'step'. {error.Message} Run the extractor again.",
                error);
        }
        catch (Exception error) when (error is JsonException or InvalidDataException)
        {
            throw new InvalidDataException(
                $"{path} does not have the plans of the armies. {error.Message} Run the extractor again, as the README says.",
                error);
        }
    }

    /// <summary>Throws if something is missing or refers to nothing in the chapter.</summary>
    public void Validate(ChapterData chapter)
    {
        Require(
            Armies?.Length == chapter.Armies.Length,
            $"armies needs {chapter.Armies.Length} armies, but has {Armies?.Length ?? 0}.");
        for (var army = 0; army < Armies!.Length; army++)
        {
            Require(Armies[army] is not null, $"armies[{army}] is empty.");
            foreach (var (group, steps) in Armies[army])
            {
                Require(group is >= 1 and <= GroupCount, $"armies[{army}] has group {group}, but they go from 1 to {GroupCount}.");
                ValidateSteps(steps, chapter, $"armies[{army}][{group}]");
            }
        }

        var lost = chapter.StartingUnits.Concat(chapter.ArrivingUnits)
            .FirstOrDefault(unit => unit.Ai is { } group && Armies[unit.Army].Count > 0 && !Armies[unit.Army].ContainsKey(group));
        Require(
            lost is null,
            $"Character {lost?.CharacterId} is in group {lost?.Ai} of army {lost?.Army}, which has no plan.");
    }

    private static void ValidateSteps(PlanStep[]? steps, ChapterData chapter, string name)
    {
        Require(steps is not null, $"{name} is empty.");
        foreach (var step in steps!)
        {
            Require(step is not null, $"{name} has an empty step.");
            switch (step)
            {
                case AttackCastle attack:
                    RequireCastle(attack.Castle);
                    break;
                case DefendCastle defend:
                    RequireCastle(defend.Castle);
                    break;
                case IfTurnReached turn:
                    ValidateSteps(turn.Then, chapter, name);
                    break;
                case IfEventHappened happened:
                    ValidateSteps(happened.Then, chapter, name);
                    break;
            }
        }

        void RequireCastle(int id) => Require(
            chapter.Locations.Any(place => place.Id == id && place.Kind == LocationKind.Castle),
            $"{name} refers to location {id}, which is not a castle.");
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
/// A step of a group's plan. Every phase the group starts from the first, and stops at the first one that gives it
/// something to do. If none does, it stays out of the phase.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "step")]
[JsonDerivedType(typeof(AttackCastle), "attackCastle")]
[JsonDerivedType(typeof(DefendCastle), "defendCastle")]
[JsonDerivedType(typeof(RaidVillages), "raidVillages")]
[JsonDerivedType(typeof(AttackFoes), "attackFoes")]
[JsonDerivedType(typeof(AttackOrHold), "attackOrHold")]
[JsonDerivedType(typeof(TalkTo), "talkTo")]
[JsonDerivedType(typeof(SetMode), "setMode")]
[JsonDerivedType(typeof(IfTurnReached), "ifTurnReached")]
[JsonDerivedType(typeof(IfEventHappened), "ifEventHappened")]
public abstract record PlanStep;

/// <summary>Goes to a castle, if an enemy has it.</summary>
/// <param name="Castle">The number of its location.</param>
/// <param name="Mode">How its units choose whom to attack, as a raw number.</param>
public sealed record AttackCastle([property: JsonRequired] int Castle, [property: JsonRequired] int Mode) : PlanStep;

/// <summary>Stays at a castle, if its own army has it.</summary>
/// <param name="Castle">The number of its location.</param>
/// <param name="Mode">How its units choose whom to attack, as a raw number.</param>
public sealed record DefendCastle([property: JsonRequired] int Castle, [property: JsonRequired] int Mode) : PlanStep;

/// <summary>Goes to the villages, if any is left. Each unit chooses its own.</summary>
public sealed record RaidVillages : PlanStep;

public sealed record AttackFoes : PlanStep;

/// <summary>Attacks if any of the group can fight someone this turn. Otherwise, nobody moves.</summary>
public sealed record AttackOrHold : PlanStep;

/// <summary>The leader goes to talk to a character, if it is on the map.</summary>
public sealed record TalkTo([property: JsonRequired] int CharacterId) : PlanStep;

/// <summary>Changes how the units choose whom to attack, and goes on.</summary>
/// <param name="Mode">As a raw number.</param>
public sealed record SetMode([property: JsonRequired] int Mode) : PlanStep;

/// <summary>From a turn on, what follows is another plan.</summary>
public sealed record IfTurnReached([property: JsonRequired] int Turn, PlanStep[] Then) : PlanStep;

/// <summary>Once something has happened in the chapter, what follows is another plan.</summary>
/// <param name="Event">Its number in the chapter.</param>
public sealed record IfEventHappened([property: JsonRequired] int Event, PlanStep[] Then) : PlanStep;
