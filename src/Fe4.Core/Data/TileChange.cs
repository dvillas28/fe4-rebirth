using System.Text.Json.Serialization;

namespace Fe4.Core.Data;

/// <summary>Tiles that replace those of a map while it is played.</summary>
/// <param name="X">Where the first column goes.</param>
/// <param name="Y">Where the first row goes.</param>
/// <param name="Tiles">Tile numbers, by row and then by column. The map keeps its own where there is null.</param>
public sealed record TileChange(
    int X, int Y, [property: JsonConverter(typeof(NullableRowsConverter))] int?[][] Tiles)
{
    /// <summary>Returns each position that changes, with the number of its new tile.</summary>
    [JsonIgnore]
    public IEnumerable<(int X, int Y, int Number)> Changed =>
        from y in Enumerable.Range(0, Tiles.Length)
        from x in Enumerable.Range(0, Tiles[y].Length)
        where Tiles[y][x] is not null
        select (X + x, Y + y, Tiles[y][x]!.Value);
}
