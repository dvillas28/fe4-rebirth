namespace Fe4.Extractor;

/// <summary>Reads the numbers that are in the code of the original, and not in a table.</summary>
internal static class Instructions
{
    public const byte LoadA = 0xA9;
    public const byte CompareA = 0xC9;
    public const byte CompareX = 0xE0;
    public const byte CompareY = 0xC0;
    public const byte And = 0x29;
    public const byte Add = 0x69;
    public const byte LoadFrom = 0xBF;
    public const byte LoadFromY = 0xB9;
    public const byte AddFromY = 0x79;
    public const byte CompareWith = 0xDF;
    public const byte Call = 0x22;

    /// <summary>The number of two bytes after an instruction.</summary>
    public static int Number(this Rom rom, int address, byte instruction) => rom.Check(address, instruction).Word(address + 1);

    /// <summary>The number of one byte after an instruction.</summary>
    public static int SmallNumber(this Rom rom, int address, byte instruction) => rom.Check(address, instruction).Byte(address + 1);

    /// <summary>The address of three bytes after an instruction.</summary>
    public static int Target(this Rom rom, int address, byte instruction) => rom.Check(address, instruction).Pointer(address + 1);

    /// <summary>The address that two instructions load in two parts, the bank first.</summary>
    public static int LoadedAddress(this Rom rom, int address)
    {
        const int next = 5;
        return (rom.Number(address, LoadA) & 0xFF00) << 8 | rom.Number(address + next, LoadA);
    }

    /// <summary>Checks that something is where it is known to be. Read from another place, it would be something else that looks right.</summary>
    public static int In(this int address, int known) =>
        address == known ? address : throw new RomException($"The original reads from the unknown address ${address:X6}. Check the ROM.");

    /// <summary>A time, which cannot be nothing.</summary>
    public static int Ticks(this Rom rom, int address, byte instruction) =>
        rom.Number(address, instruction) is var ticks and > 0 and < 256
            ? ticks
            : throw new RomException($"There is an unknown time at ${address:X6}. Check the ROM.");

    /// <summary>Checks code whose numbers are not read, because what it does is written in the extractor.</summary>
    public static void Expect(this Rom rom, int address, params ReadOnlySpan<byte> code)
    {
        if (!rom.Bytes(address, code.Length).SequenceEqual(code))
        {
            throw new RomException($"The original does something unknown at ${address:X6}. Check the ROM.");
        }
    }

    private static Rom Check(this Rom rom, int address, byte instruction) =>
        rom.Byte(address) == instruction
            ? rom
            : throw new RomException($"There is another instruction at ${address:X6}: ${rom.Byte(address):X2} instead of ${instruction:X2}. Check the ROM.");
}
