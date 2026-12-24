using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fe4.Core.Data;

/// <summary>Writes each row on one line, so the file reads like the map.</summary>
internal sealed class RowsConverter : JsonConverter<int[][]>
{
    public override int[][]? Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
        JsonSerializer.Deserialize<int[][]>(ref reader, options);

    public override void Write(Utf8JsonWriter writer, int[][] rows, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        foreach (var row in rows)
        {
            writer.WriteRawValue($"\n    [{string.Join(", ", row)}]");
        }

        writer.WriteEndArray();
    }
}
