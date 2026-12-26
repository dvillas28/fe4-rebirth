using Fe4.Core.Data;

namespace Fe4.Extractor;

/// <summary>Reads the commands with which the narrator's text changes the map of the continent.</summary>
internal static class MapCueReader
{
    private const int First = 0x80;
    private const int Last = 0x87;

    public static bool Reads(int code) => code is >= First and <= Last;

    /// <param name="next">Reads one more byte of the script.</param>
    /// <param name="unknown">The error for the last byte that was read.</param>
    public static DialogueCue Read(int code, Func<int> next, Func<string, int, RomException> unknown)
    {
        return code switch
        {
            0x80 => new ShowMarker(
                X: next(), Y: next(), Half("marker slot", NarrationData.MarkerSlots), Half("marker", NarrationData.Markers)),
            0x81 => new HideMarker(Half("marker slot", NarrationData.MarkerSlots)),
            0x82 => new LoadMapPortrait(PortraitSlot(), next() | next() << 8),
            0x83 => new FadeInMapPortrait(PortraitSlot(), X: next(), Y: next()),
            0x84 => new FadeOutMapPortrait(PortraitSlot()),
            0x86 => next() is var region && Enum.IsDefined((MapRegion)region)
                ? new HighlightCue((MapRegion)region)
                : throw unknown("region", region),
            0x87 => new EndHighlightCue(),
            // $85 moves a portrait. The prologue does not use it.
            _ => throw unknown("map command", code),
        };

        int PortraitSlot() => Half("portrait slot", NarrationData.PortraitSlots);

        // The original doubles these numbers, because they are positions in lists of words.
        int Half(string kind, int count) =>
            next() is var value && value % 2 == 0 && value / 2 < count ? value / 2 : throw unknown(kind, value);
    }
}
