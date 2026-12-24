using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fe4.Core.Data;

/// <summary>Writes each row on one line, for tables where some places have no value.</summary>
internal sealed class NullableRowsConverter : JsonConverter<int?[][]>
{
    public override int?[][]? Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
        JsonSerializer.Deserialize<int?[][]>(ref reader, options);

    public override void Write(Utf8JsonWriter writer, int?[][] rows, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        foreach (var row in rows)
        {
            var values = row.Select(value => value?.ToString(CultureInfo.InvariantCulture) ?? "null");
            writer.WriteRawValue($"\n    [{string.Join(", ", values)}]");
        }

        writer.WriteEndArray();
    }
}
