using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Fe4.Core.Data;

namespace Fe4.Core.Saves;

/// <summary>
/// The file of a saved game: JSON with a version, a checksum and the game. The name and the version stay the same in every
/// version, so that any of them can tell what it is reading.
/// </summary>
public static class SaveFile
{
    /// <summary>The only one that this version of the game reads.</summary>
    public const int Version = 1;

    private const string Format = "fe4-remake-save";
    private const string FormatKey = "format";
    private const string VersionKey = "version";
    private const string ChecksumKey = "sha256";
    private const string GameKey = "game";

    /// <summary>How the name of a file ends while it is being written.</summary>
    private const string UnfinishedSuffix = ".tmp";

    // Something missing or unknown is an error, never a default value.
    private static readonly JsonSerializerOptions Options = new(JsonFormat.Options)
    {
        WriteIndented = false,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    /// <summary>
    /// Saves a game. The one that was there is only replaced once the new one is whole on the disk, so nothing that stops this
    /// halfway damages it. Throws <see cref="IOException"/> or <see cref="UnauthorizedAccessException"/> if it cannot be written.
    /// </summary>
    public static void Write(string path, SavedGame game)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(path))!;
        Directory.CreateDirectory(folder);
        // A name that no other file has, so that it never replaces any. It does not depend on the other name, which can be long.
        var unfinished = Path.Combine(folder, $"{Guid.NewGuid():N}{UnfinishedSuffix}");
        try
        {
            using (var stream = new FileStream(unfinished, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(Serialize(game));
                stream.Flush(flushToDisk: true);
            }

            File.Move(unfinished, path, overwrite: true);
        }
        finally
        {
            // It is only still there if something failed.
            File.Delete(unfinished);
        }
    }

    /// <summary>
    /// Reads a saved game. Throws <see cref="InvalidDataException"/> if it is damaged or of another version, and
    /// <see cref="IOException"/> or <see cref="UnauthorizedAccessException"/> if it cannot be read.
    /// </summary>
    public static SavedGame Read(string path) => Parse(File.ReadAllBytes(path), path);

    /// <summary>Reads a saved game that is already in memory. Throws <see cref="InvalidDataException"/> as <see cref="Read"/> does.</summary>
    /// <param name="path">Where it comes from, for the errors.</param>
    public static SavedGame Parse(byte[] bytes, string path)
    {
        try
        {
            return Deserialize(bytes, path);
        }
        // The last one is for text that is not valid Unicode.
        catch (Exception error) when (error is JsonException or InvalidOperationException)
        {
            throw Damaged(path, error);
        }
    }

    private static byte[] Serialize(SavedGame game)
    {
        var content = JsonSerializer.SerializeToUtf8Bytes(game, Options);
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteString(FormatKey, Format);
            writer.WriteNumber(VersionKey, Version);
            writer.WriteString(ChecksumKey, ChecksumOf(content));
            writer.WritePropertyName(GameKey);
            writer.WriteRawValue(content);
            writer.WriteEndObject();
        }

        return buffer.ToArray();
    }

    private static SavedGame Deserialize(byte[] bytes, string path)
    {
        using var document = JsonDocument.Parse(bytes);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty(FormatKey, out var format)
            || format.ValueKind != JsonValueKind.String
            || format.GetString() != Format)
        {
            throw new InvalidDataException($"{path} is not a saved game of this remake. Choose another file.");
        }

        if (!root.TryGetProperty(VersionKey, out var key) || key.ValueKind != JsonValueKind.Number || !key.TryGetInt32(out var version))
        {
            throw Damaged(path);
        }

        if (version != Version)
        {
            throw new InvalidDataException(
                $"{path} has the version {version} of the saved games, and this version of the game only reads the version {Version}. "
                + $"Open it with {(version > Version ? "a newer" : "the older")} version of the game{(version > Version ? "" : " that saved it")}.");
        }

        if (!root.TryGetProperty(ChecksumKey, out var checksum)
            || checksum.ValueKind != JsonValueKind.String
            || !root.TryGetProperty(GameKey, out var game))
        {
            throw Damaged(path);
        }

        var content = JsonMarshal.GetRawUtf8Value(game);
        return checksum.GetString() == ChecksumOf(content)
            ? JsonSerializer.Deserialize<SavedGame>(content, Options) ?? throw Damaged(path)
            : throw Damaged(path);
    }

    private static string ChecksumOf(ReadOnlySpan<byte> content) => Convert.ToHexStringLower(SHA256.HashData(content));

    private static InvalidDataException Damaged(string path, Exception? cause = null) => new(
        $"{path} is damaged: it is not as the game saved it. It cannot be recovered, so use another saved game.", cause);
}
