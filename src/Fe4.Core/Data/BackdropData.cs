using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fe4.Core.Data;

/// <summary>The pictures behind conversations. See <see cref="Backdrop.Picture"/>.</summary>
/// <remarks>Each is in a file with its number, with its frames one below the other.</remarks>
/// <param name="Pictures">By their numbers.</param>
public sealed record BackdropData(BackdropPicture[] Pictures)
{
    public const int Width = 256;
    public const int Height = 88;

    private const string FileName = "backdrops.json";

    public static string PictureFile(string folder, int number) => Path.Combine(folder, $"{number}.png");

    public void Save(string folder)
    {
        Directory.CreateDirectory(folder);
        using var stream = File.Create(Path.Combine(folder, FileName));
        JsonSerializer.Serialize(stream, this, JsonFormat.Options);
    }

    public static BackdropData Load(string folder)
    {
        var path = Path.Combine(folder, FileName);
        try
        {
            using var stream = File.OpenRead(path);
            var data = JsonSerializer.Deserialize<BackdropData>(stream, JsonFormat.ExtractedData);
            return data?.Pictures is { Length: > 0 } pictures && pictures.All(picture => picture is { Frames: > 0, TicksPerFrame: > 0 })
                ? data
                : throw new InvalidDataException("A picture is missing or has no frames.");
        }
        catch (Exception error) when (error is JsonException or InvalidDataException)
        {
            throw new InvalidDataException(
                $"{path} does not describe the backdrops. {error.Message} Run the extractor again, as the README says.", error);
        }
    }
}

/// <param name="TicksPerFrame">The original shows 60 ticks in a second.</param>
public sealed record BackdropPicture([property: JsonRequired] int Frames, [property: JsonRequired] int TicksPerFrame);
