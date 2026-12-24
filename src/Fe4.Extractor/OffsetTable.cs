namespace Fe4.Extractor;

/// <summary>A list of 16-bit offsets, each counted from the start of the list itself.</summary>
public sealed class OffsetTable(Rom rom, int address, int count)
{
    public int Count => count;

    public int this[int index]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, count);
            return address + rom.Word(address + index * 2);
        }
    }
}
