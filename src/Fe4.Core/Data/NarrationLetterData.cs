using System.Text.Json;

namespace Fe4.Core.Data;

/// <summary>The letters with which the original writes the texts of <see cref="NarrationData"/>.</summary>
/// <param name="English">Null without the English ROM.</param>
public sealed record NarrationLetterData(LetterSheet Japanese, LetterSheet? English)
{
    private const string FileName = "letters.json";

    public void Save(string folder)
    {
        Directory.CreateDirectory(folder);
        using var stream = File.Create(Path.Combine(folder, FileName));
        JsonSerializer.Serialize(stream, this, JsonFormat.Options);
    }

    /// <param name="folder">That of <see cref="WorldMapData"/>, which also has the pictures.</param>
    public static NarrationLetterData Load(string folder)
    {
        var path = Path.Combine(folder, FileName);
        try
        {
            using var stream = File.OpenRead(path);
            var data = JsonSerializer.Deserialize<NarrationLetterData>(stream, JsonFormat.ExtractedData)
                ?? throw new InvalidDataException("It is empty.");
            return IsValid(data.Japanese) && (data.English is null || IsValid(data.English))
                ? data
                : throw new InvalidDataException("A sheet of letters has no picture, lacks a width, or has a pair of an unknown letter.");
        }
        catch (Exception error) when (error is JsonException or InvalidDataException)
        {
            throw new InvalidDataException(
                $"{path} does not describe the letters of the narration. {error.Message} Run the extractor again, as the README says.", error);
        }
    }

    private static bool IsValid(LetterSheet? sheet) =>
        sheet is { Picture.Length: > 0, Letters.Length: > 0, Widths: not null, Closer: not null }
        && sheet.Letters.Distinct().Count() == sheet.Letters.Length
        && sheet.Widths.Length == sheet.Letters.Length && sheet.Widths.All(width => width is > 0 and <= LetterSheet.Size)
        && sheet.Closer.All(pair => pair is { Length: 2 } && pair.All(sheet.Letters.Contains));
}

/// <param name="Picture">
/// See <see cref="WorldMapData.PictureFile"/>. It has a square of <see cref="Size"/> pixels for each letter, with the colors of
/// <see cref="WorldMapBox.Text"/>. Where two letters touch, a soft pixel and one of stroke make one of
/// outline, and outline stays over the others.
/// </param>
/// <param name="Letters">In the order of the picture.</param>
/// <param name="Widths">How far the next letter goes from each one.</param>
/// <param name="Closer">Two letters that go together with one pixel less between them.</param>
public sealed record LetterSheet(string Picture, string Letters, int[] Widths, string[] Closer)
{
    public const int Size = 16;
}
