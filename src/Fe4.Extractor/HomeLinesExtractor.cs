using Fe4.Core.Data;

namespace Fe4.Extractor;

/// <summary>Reads what the couples say to each other when one of them arrives home and finds the other.</summary>
/// <remarks>Only for those who are meant for each other in a chapter. The lines of the rest have names to fill in.</remarks>
public sealed class HomeLinesExtractor(Rom rom)
{
    // One entry for each character that can be in a couple, by its number, from 1.
    private const int CharacterCount = 63;
    private const int Events = 0x8CEE6A;
    private const int Greetings = 0x8CEEE8;
    private const int Replies = 0x8CEFA8;
    private const int BytesPerPointer = 3;
    private const int NoEvent = 0xFFFF;

    /// <param name="chapter">Those who start in it.</param>
    /// <param name="steps">Those who join in its events.</param>
    public HomeLines[] Extract(ChapterData chapter, IEnumerable<EventStep> steps, IReadOnlyList<CharacterData> characters)
    {
        var present = chapter.StartingUnits.Concat(chapter.ArrivingUnits)
            .Where(unit => unit.Army == ChapterData.PlayerArmy)
            .Select(unit => unit.CharacterId)
            .Concat(ArrivalsOf(steps))
            .ToHashSet();
        return
        [
            .. characters
                .Where(character => present.Contains(character.Id) && character.DestinedLoverId is { } lover && present.Contains(lover))
                .Select(character => Read(character.Id)),
        ];
    }

    /// <summary>Where the pointers to both lines are. They are in the same place in the English ROM.</summary>
    internal static int[] ReferencesOf(int characterId) =>
    [
        Greetings + (characterId - 1) * BytesPerPointer,
        Replies + (characterId - 1) * BytesPerPointer,
    ];

    private HomeLines Read(int characterId)
    {
        if (characterId is < 1 or > CharacterCount)
        {
            throw new RomException($"Character {characterId} is in a couple, but the ROM has no lines for it at home.");
        }

        var number = rom.Word(Events + (characterId - 1) * 2);
        var lines = ReferencesOf(characterId);
        return new HomeLines(characterId, rom.Pointer(lines[0]), rom.Pointer(lines[1]), number == NoEvent ? null : number);
    }

    private static IEnumerable<int> ArrivalsOf(IEnumerable<EventStep> steps) => steps.SelectMany<EventStep, int>(step => step switch
    {
        Arrive { Army: ChapterData.PlayerArmy } arrive => [arrive.CharacterId],
        IfHappened branch => ArrivalsOf(branch.Then.Concat(branch.Otherwise)),
        _ => [],
    });
}
