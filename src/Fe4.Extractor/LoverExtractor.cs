namespace Fe4.Extractor;

/// <summary>Reads which couples of the first generation are already in love when they join the player.</summary>
internal sealed class LoverExtractor(Rom rom)
{
    private const int MenList = 0x83848D;
    private const int WomenList = 0x8384DB;
    private const int StartingLove = 0x83850F;
    private const int MenCount = 15;
    private const int WomenCount = 9;

    /// <summary>One point is missing for them to be a couple, and they get it without doing anything.</summary>
    private const int Destined = 0xFE;

    /// <summary>Returns the lover of each member of those couples, by their IDs.</summary>
    public Dictionary<int, int> ExtractDestined()
    {
        var lovers = new Dictionary<int, int>();
        for (var i = 0; i < WomenCount; i++)
        {
            var woman = rom.Word(WomenList + i * 2);
            var row = StartingLove + rom.Word(StartingLove + i * 2);
            for (var j = 0; j < MenCount; j++)
            {
                if (rom.Byte(row + j) != Destined)
                {
                    continue;
                }

                var man = rom.Word(MenList + j * 2);
                if (!lovers.TryAdd(woman, man) || !lovers.TryAdd(man, woman))
                {
                    throw new RomException($"Characters {woman} or {man} are destined to more than one lover.");
                }
            }
        }

        return lovers;
    }
}
