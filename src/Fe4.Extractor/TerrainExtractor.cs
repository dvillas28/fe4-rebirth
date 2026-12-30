using Fe4.Core.Data;

namespace Fe4.Extractor;

/// <summary>Reads the terrains and their effect on movement and avoid.</summary>
/// <param name="english">Where their English names come from, if given.</param>
public sealed class TerrainExtractor(Rom rom, Rom? english = null)
{
    private const int MoveCosts = 0x87B8EE;
    private const int CannotEnter = 0x80;

    private readonly EnglishNameExtractor? _englishNames = english is null ? null : new EnglishNameExtractor(english);
    private readonly OffsetTable _names = new(rom, 0x83837B, TerrainData.TerrainCount);
    private readonly OffsetTable _moveCostIndexes = new(rom, 0x83987D, TerrainData.MovementTypeCount);
    private readonly OffsetTable _avoid = new(rom, 0x839A21, TerrainData.AvoidTableCount);

    public TerrainData Extract()
    {
        var terrain = new TerrainData(
            [.. Enumerable.Range(0, _names.Count).Select(id => new TerrainInfo(id, Names.Japanese(rom, _names[id]), _englishNames?.OfTerrain(id)))],
            [.. Enumerable.Range(0, TerrainData.MoveCostCount).Select(index => rom.Word(MoveCosts + index * 2))],
            [.. Enumerable.Range(0, _moveCostIndexes.Count).Select(ReadMoveCostIndexes)],
            [.. Enumerable.Range(0, _avoid.Count).Select(ReadAvoid)]);
        terrain.Validate();
        return terrain;
    }

    private int?[] ReadMoveCostIndexes(int row)
    {
        var address = _moveCostIndexes[row];
        var indexes = new int?[TerrainData.TerrainCount];
        for (var terrain = 0; terrain < indexes.Length; terrain++)
        {
            var value = rom.Byte(address + terrain);
            indexes[terrain] = value switch
            {
                CannotEnter => null,
                < TerrainData.MoveCostCount => value,
                _ => throw new RomException(
                    $"Unknown movement cost ${value:X2} at ${address + terrain:X6}: "
                    + $"row {row} ({(MovementType)row}), terrain {terrain}."),
            };
        }

        return indexes;
    }

    private int[] ReadAvoid(int row)
    {
        var address = _avoid[row];
        return [.. Enumerable.Range(0, TerrainData.TerrainCount).Select(terrain => (int)(sbyte)rom.Byte(address + terrain))];
    }
}
