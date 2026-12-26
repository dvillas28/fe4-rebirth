using Fe4.Core.Data;

namespace Fe4.Extractor;

public sealed record ExtractedDialogue(DialogueData Data, Dictionary<int, Image> Portraits)
{
    public void Save(string folder)
    {
        Data.Save(Path.Combine(folder, "chapters", "prologue-dialogue.json"));
        var portraits = Directory.CreateDirectory(Path.Combine(folder, "portraits"));
        foreach (var (id, image) in Portraits)
        {
            PngWriter.Write(image, Path.Combine(portraits.FullName, $"{id}.png"));
        }
    }
}

public sealed class DialogueExtractor(Rom japanese, Rom? english = null)
{
    // Corresponding pointer operands in both ROMs: battle quotes, chapter scripts, talk scripts and names of castles.
    // Naga moves the staged death quote, so use its duplicate in the battle table ($908143).
    private static readonly int[] References =
    [
        0x908116, 0x908127, 0x908137, 0x908143,
        0xB1809C, 0xB180EE, 0xB18175, 0xB18191, 0xB181CF, 0xB181E4, 0xB181FC, 0xB1820B,
        0xB182BE, 0xB1832D, 0xB18377, 0xB183AD, 0xB183E2, 0xB184C7, 0xB18511, 0xB1854A,
        0xB18592, 0xB185C3, 0xB185CB, 0xB185F3, 0xB18601, 0xB1860F, 0xB1861D, 0xB18630,
        0xB18654, 0xB186C5, 0xB2F7D9, 0xB2F7F3, 0xB2F80D, 0xB2F841,
        0xB1803F, 0xB180E7,
    ];

    public ExtractedDialogue ExtractPrologue(ChapterEvents events)
    {
        var original = new DialogueReader(japanese, false);
        var translation = english is null ? null : new DialogueReader(english, true);
        var conversations = new Dictionary<int, Conversation>();
        var portraits = new PortraitExtractor(japanese);
        var images = new Dictionary<int, Image>();
        var atHome = events.HomeLines.SelectMany(lines => HomeLinesExtractor.ReferencesOf(lines.CharacterId));
        foreach (var reference in References.Concat(atHome))
        {
            var id = japanese.Pointer(reference);
            var conversation = new Conversation(original.Read(id), translation?.Read(english!.Pointer(reference)));
            if (!conversations.TryAdd(id, conversation))
            {
                throw new RomException($"Duplicate dialogue ${id:X6}. Check the event pointer at ${reference:X6}.");
            }

            foreach (var cue in conversation.Japanese.Concat(conversation.English ?? []).OfType<LoadPortrait>())
            {
                if (!images.ContainsKey(cue.Id))
                {
                    images.Add(cue.Id, portraits.Extract(cue.Id));
                }
            }
        }

        // These lines do not say whose face goes with them: the game puts that of each one.
        foreach (var lines in events.HomeLines.Where(lines => !images.ContainsKey(lines.CharacterId)))
        {
            images.Add(lines.CharacterId, portraits.Extract(lines.CharacterId));
        }

        var expected = Addresses(events.Opening.Concat(events.Rules.SelectMany(rule => rule.Then)))
            .Concat(events.HomeLines.SelectMany(lines => new[] { lines.Greeting, lines.Reply }))
            .ToHashSet();
        if (!expected.SetEquals(conversations.Keys))
        {
            expected.SymmetricExceptWith(conversations.Keys);
            throw new RomException($"Dialogue ${expected.First():X6} differs from the prologue events. Check the pointer list.");
        }

        return new ExtractedDialogue(new DialogueData(conversations), images);
    }

    private static IEnumerable<int> Addresses(IEnumerable<EventStep> steps) => steps.SelectMany<EventStep, int>(step => step switch
    {
        Speak speak => [speak.Dialogue],
        ShowCastleName name => [name.Text],
        StageFight fight => [fight.Dialogue, fight.DeathDialogue],
        IfHappened branch => Addresses(branch.Then.Concat(branch.Otherwise)),
        _ => [],
    });
}
