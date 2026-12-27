using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Fe4.Core.Data;

/// <summary>How every data file is written.</summary>
internal static class JsonFormat
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        // Leaves Japanese names readable. The files are never embedded in HTML.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        // An unknown value is an error, not a bare number.
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    // The extractor omits nulls. Every other writable property must be present,
    // even when zero or false is a valid value. Saves have their own contract.
    public static readonly JsonSerializerOptions ExtractedData = new(Options)
    {
        TypeInfoResolver = new DefaultJsonTypeInfoResolver().WithAddedModifier(type =>
        {
            foreach (var property in type.Properties)
            {
                if (property.Set is not null && !property.IsSetNullable)
                {
                    property.IsRequired = true;
                }
            }
        }),
    };
}
