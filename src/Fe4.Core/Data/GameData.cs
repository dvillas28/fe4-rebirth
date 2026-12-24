using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fe4.Core.Data;

/// <summary>The game's tables, and the folder of JSON files they are kept in.</summary>
public sealed record GameData(
    IReadOnlyList<CharacterData> Characters,
    IReadOnlyList<ClassData> Classes,
    IReadOnlyList<ItemData> Items)
{
    private const string CharactersFile = "characters.json";
    private const string ClassesFile = "classes.json";
    private const string ItemsFile = "items.json";

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        // Leaves Japanese names readable. The files are never embedded in HTML.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        // An unknown value is an error, not a bare number.
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    public void Save(string folder)
    {
        Directory.CreateDirectory(folder);
        Write(folder, CharactersFile, Characters);
        Write(folder, ClassesFile, Classes);
        Write(folder, ItemsFile, Items);
    }

    public static GameData Load(string folder) => new(
        Read<CharacterData>(folder, CharactersFile),
        Read<ClassData>(folder, ClassesFile),
        Read<ItemData>(folder, ItemsFile));

    private static void Write<T>(string folder, string file, IReadOnlyList<T> rows)
    {
        using var stream = File.Create(Path.Combine(folder, file));
        JsonSerializer.Serialize(stream, rows, Options);
    }

    private static List<T> Read<T>(string folder, string file)
    {
        var path = Path.Combine(folder, file);
        using var stream = File.OpenRead(path);
        return JsonSerializer.Deserialize<List<T>>(stream, Options)
            ?? throw new InvalidDataException($"{path} is empty.");
    }
}
