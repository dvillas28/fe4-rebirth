using Fe4.Core.Data;

namespace Fe4.Extractor;

public sealed record ExtractedNarration(NarrationData Data, Dictionary<int, Image> Portraits)
{
    public void Save(string folder)
    {
        Data.Save(Path.Combine(folder, "chapters", "prologue-narration.json"));
        var portraits = Directory.CreateDirectory(Path.Combine(folder, "world-map", "portraits"));
        foreach (var (id, image) in Portraits)
        {
            PngWriter.Write(image, Path.Combine(portraits.FullName, $"{id}.png"));
        }
    }
}

/// <summary>
/// Reads what happens on the map of the continent before the prologue. The English ROM keeps the same script and only
/// changes where its texts are. A command that the prologue does not use is an error.
/// </summary>
public sealed class NarrationExtractor(Rom japanese, Rom? english = null)
{
    // One script for each chapter, as offsets in the bank of the list.
    private const int Scripts = 0x8DFC56;
    private const int Prologue = 0;

    // More than what the script has. A longer one would be a script that never ends.
    private const int MaxSteps = 256;

    private readonly DialogueReader _original = new(japanese, english: false, onWorldMap: true);
    private readonly DialogueReader? _translation = english is null ? null : new(english, english: true, onWorldMap: true);

    public ExtractedNarration ExtractPrologue()
    {
        var steps = Read(Scripts & 0xFF0000 | japanese.Word(Scripts + Prologue * 2));
        var portraits = new PortraitExtractor(japanese);
        var images = steps.OfType<Narrate>()
            .SelectMany(step => step.Text.Japanese.Concat(step.Text.English ?? []))
            .OfType<LoadMapPortrait>()
            .Select(cue => cue.Id)
            .Distinct()
            .ToDictionary(id => id, portraits.ExtractForWorldMap);
        return new ExtractedNarration(new NarrationData(steps), images);
    }

    public EventStep[] Read(int address)
    {
        var start = address;
        var steps = new List<EventStep>();
        while (steps.Count < MaxSteps)
        {
            if (japanese.Word(address) == 0xFFFF)
            {
                return steps.Count > 0
                    ? [.. steps]
                    : throw new RomException($"The narration at ${start:X6} is empty. Check the list of scripts at ${Scripts:X6}.");
            }

            var (step, length) = ReadStep(address);
            steps.Add(step);
            address += length;
        }

        throw new RomException($"The narration at ${start:X6} does not end. Check the list of scripts at ${Scripts:X6}.");
    }

    private (EventStep Step, int Length) ReadStep(int address) => japanese.Byte(address) switch
    {
        0x0E => (new PlayMusic(japanese.Byte(address + 1)), 2),
        0x12 => (new PlaySound(japanese.Word(address + 1)), 3),
        0x34 => (new Pause(japanese.Word(address + 1)), 3),
        0x3A when japanese.Byte(address + 1) < NarrationData.MapTiles && japanese.Byte(address + 2) < NarrationData.MapTiles =>
            (new PlaceCamera(japanese.Byte(address + 1), japanese.Byte(address + 2)), 3),
        0x4F => (new FadeInWorldMap(), 1),
        0x50 => (new FadeOutWorldMap(), 1),
        0x51 when japanese.Word(address + 1) < NarrationData.MapPixels && japanese.Word(address + 3) < NarrationData.MapPixels =>
            (new ScrollWorldMap(japanese.Word(address + 1), japanese.Word(address + 3)), 5),
        0x58 => (
            new Narrate(new Conversation(
                _original.Read(japanese.Pointer(address + 1)), _translation?.Read(english!.Pointer(address + 1)))),
            4),
        0x5A => (new ClearNarration(), 1),
        0x5B when Enum.IsDefined((MapRegion)japanese.Byte(address + 1)) =>
            (new HighlightRegion((MapRegion)japanese.Byte(address + 1)), 2),
        0xFD => (new WaitForScene(), 1),
        var command => throw new RomException(
            $"Unknown command ${command:X2} with ${japanese.Byte(address + 1):X2} at ${address:X6} in the narration. Check the script and its previous command."),
    };
}
