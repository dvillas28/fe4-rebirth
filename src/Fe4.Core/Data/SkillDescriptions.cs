using System.Text.Json;

namespace Fe4.Core.Data;

/// <summary>What the original says that a skill does.</summary>
/// <param name="English">Only known with the English ROM.</param>
public sealed record SkillDescription(Skill Skill, string Japanese, string? English);

/// <summary>The descriptions of the skills. The original describes only some of them.</summary>
public sealed record SkillDescriptions(SkillDescription[] Skills)
{
    /// <summary>Returns null if the original does not describe the skill.</summary>
    public SkillDescription? Of(Skill skill) => Skills.FirstOrDefault(description => description.Skill == skill);

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var stream = File.Create(path);
        JsonSerializer.Serialize(stream, this, JsonFormat.Options);
    }

    public static SkillDescriptions Load(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            var descriptions = JsonSerializer.Deserialize<SkillDescriptions>(stream, JsonFormat.ExtractedData)
                ?? throw new InvalidDataException("It is empty.");
            descriptions.Validate();
            return descriptions;
        }
        catch (Exception error) when (error is JsonException or InvalidDataException)
        {
            throw new InvalidDataException(
                $"{path} does not describe the skills. {error.Message} Run the extractor again, as the README says.",
                error);
        }
    }

    /// <summary>Throws if a description is missing or repeated.</summary>
    public void Validate()
    {
        if (Skills is not { Length: > 0 })
        {
            throw new InvalidDataException("There are no skills.");
        }

        if (Skills.Any(description => string.IsNullOrEmpty(description?.Japanese)))
        {
            throw new InvalidDataException("A skill is missing 'japanese'.");
        }

        if (Skills.DistinctBy(description => description.Skill).Count() != Skills.Length)
        {
            throw new InvalidDataException("A skill is repeated.");
        }
    }
}
