using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fe4.Core.Data;

/// <summary>The letters of the original.</summary>
/// <param name="English">Null without the English ROM.</param>
public sealed record LetterData(LetterSheet Japanese, LetterSheet? English)
{
    private const string FileName = "letters.json";

    public static string PictureFile(string folder, string name) => Path.Combine(folder, $"{name}.png");

    public void Save(string folder)
    {
        Directory.CreateDirectory(folder);
        using var stream = File.Create(Path.Combine(folder, FileName));
        JsonSerializer.Serialize(stream, this, JsonFormat.Options);
    }

    public static LetterData Load(string folder)
    {
        var path = Path.Combine(folder, FileName);
        try
        {
            using var stream = File.OpenRead(path);
            var data = JsonSerializer.Deserialize<LetterData>(stream, JsonFormat.ExtractedData)
                ?? throw new InvalidDataException("It is empty.");
            return IsValid(data.Japanese) && (data.English is null || IsValid(data.English))
                ? data
                : throw new InvalidDataException("A sheet of letters has no picture, lacks a width or the blank, or puts together a letter that it does not have.");
        }
        catch (Exception error) when (error is JsonException or InvalidDataException)
        {
            throw new InvalidDataException(
                $"{path} does not describe the letters. {error.Message} Run the extractor again, as the README says.", error);
        }
    }

    private static bool IsValid(LetterSheet? sheet) =>
        sheet is { Picture.Length: > 0, Letters.Length: > 0, Widths: not null, Closer: not null }
        && sheet.Blank >= 0
        && sheet.Letters.Distinct().Count() == sheet.Letters.Length
        && sheet.Widths.Length == sheet.Letters.Length && sheet.Widths.All(width => width is > 0 and <= LetterSheet.Size)
        && sheet.Closer.All(pair => pair is { Before.Length: > 0 } && sheet.Letters.Contains(pair.Next) && pair.Before.All(letter => sheet.Letters.Contains(letter)));
}

/// <param name="Picture">
/// See <see cref="LetterData.PictureFile"/>. It has a square of <see cref="Size"/> pixels for each letter, in rows of
/// <see cref="Columns"/>. White is the stroke, gray what smooths it and black what surrounds it, for the colors of
/// <see cref="WindowText"/>.
/// </param>
/// <param name="Letters">In the order of the picture.</param>
/// <param name="Widths">How far the next letter goes from each one.</param>
/// <param name="Closer">Which letters go with one pixel less between them.</param>
public sealed record LetterSheet(string Picture, string Letters, int[] Widths, CloserLetters[] Closer)
{
    public const int Size = 16;
    public const int Columns = 32;

    /// <summary>The place of the blank, which each language has as another character, or -1 if there is none.</summary>
    [JsonIgnore]
    public int Blank => Letters.AsSpan().IndexOfAny(' ', '\u3000');

    /// <summary>How many rows the picture has.</summary>
    [JsonIgnore]
    public int Rows => (Letters.Length + Columns - 1) / Columns;
}

/// <param name="Before">The letters that are one pixel closer to <paramref name="Next"/> when it follows them.</param>
public sealed record CloserLetters([property: JsonRequired] char Next, string Before);
