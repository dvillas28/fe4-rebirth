using System.Text.Json.Nodes;

namespace Fe4.Core.Tests;

internal static class MissingField
{
    public static string Check(string path, Func<JsonNode, JsonNode?> parent, string field, Action load)
    {
        load();
        var json = JsonNode.Parse(File.ReadAllText(path))!;
        Assert.True(parent(json)!.AsObject().Remove(field));
        File.WriteAllText(path, json.ToJsonString());

        var error = Assert.Throws<InvalidDataException>(load);
        Assert.Contains(path, error.Message);
        Assert.Contains($"'{field}'", error.Message);
        Assert.Contains("Run the extractor again", error.Message);
        return error.Message;
    }
}
