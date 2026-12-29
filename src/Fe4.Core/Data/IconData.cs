using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fe4.Core.Data;

/// <summary>The icons that the windows share.</summary>
/// <remarks>
/// Each sheet has its icons in rows of <see cref="Columns"/>, or in a single row if there are fewer. Those of the types of weapon are in the
/// order of <see cref="WeaponType"/>, and those of the options in the order of the original's menu.
/// </remarks>
/// <param name="Items">Which icon each item has, by the number of the item.</param>
/// <param name="Skills">Which icon each skill has. Those that are not here have none.</param>
public sealed record IconData(int[] Items, SkillIcon[] Skills)
{
    public const int Size = 16;
    public const int Columns = 8;

    private const string FileName = "icons.json";

    public static string PictureFile(string folder, string name) => Path.Combine(folder, $"{name}.png");

    public void Save(string folder)
    {
        Directory.CreateDirectory(folder);
        using var stream = File.Create(Path.Combine(folder, FileName));
        JsonSerializer.Serialize(stream, this, JsonFormat.Options);
    }

    public static IconData Load(string folder)
    {
        var path = Path.Combine(folder, FileName);
        try
        {
            using var stream = File.OpenRead(path);
            var data = JsonSerializer.Deserialize<IconData>(stream, JsonFormat.ExtractedData);
            return data is { Items.Length: > 0, Skills.Length: > 0 }
                && data.Items.All(icon => icon >= 0)
                && data.Skills.All(skill => skill is { Icon: >= 0 })
                ? data
                : throw new InvalidDataException("An icon is missing.");
        }
        catch (Exception error) when (error is JsonException or InvalidDataException)
        {
            throw new InvalidDataException(
                $"{path} does not describe the icons. {error.Message} Run the extractor again, as the README says.", error);
        }
    }
}

public sealed record SkillIcon([property: JsonRequired] Skill Skill, [property: JsonRequired] int Icon);
