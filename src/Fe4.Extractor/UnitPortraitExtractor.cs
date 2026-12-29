using Fe4.Core.Data;

namespace Fe4.Extractor;

/// <param name="Portraits">By the number of the character.</param>
public sealed record ExtractedUnitPortraits(IReadOnlyDictionary<int, Image> Portraits)
{
    public void Save(string folder)
    {
        Directory.CreateDirectory(folder);
        foreach (var (id, image) in Portraits)
        {
            PngWriter.Write(image, Path.Combine(folder, $"{id}.png"));
        }
    }
}

/// <summary>Assembles the portrait that the sheet of each unit shows.</summary>
/// <remarks>
/// Those with a name have a face of their own, and the rest the card of their class. They are not those of the conversations: the sheet
/// changes one color of the faces, as the narration does, but none of the cards. Julia has another one as an enemy, and she is not in the prologue.
/// </remarks>
public sealed class UnitPortraitExtractor(Rom rom)
{
    public const int Width = 48;
    public const int Height = 64;

    private const int ClassCards = 0x8B9FF8;
    private const int ClassCount = 72;

    // Part of the instruction that replaces one color of the palette.
    private const int ColorOnSheet = 0x89A186;

    private readonly PortraitExtractor _portraits = new(rom);

    /// <summary>One for each character that is a unit in the prologue, also of those who come in its events.</summary>
    public ExtractedUnitPortraits ExtractPrologue(ChapterData chapter, ChapterEvents events, IReadOnlyList<CharacterData> characters)
    {
        var ids = chapter.StartingUnits.Concat(chapter.ArrivingUnits)
            .Select(unit => unit.CharacterId)
            .Concat(ArrivalsOf(events.Opening.Concat(events.Rules.SelectMany(rule => rule.Then))))
            .Distinct();
        return new(ids.ToDictionary(id => id, id => Extract(characters.Single(character => character.Id == id))));
    }

    public Image Extract(CharacterData character)
    {
        var index = _portraits.IndexOf(character.Id);
        var sheet = index == PortraitExtractor.ClassCard
            ? _portraits.Read(CardOf(character), character.Id)
            : _portraits.Read(index, character.Id, ColorOnSheet);
        // Without the mouths, which are at the right.
        var image = new Image(Width, Height);
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                image[x, y] = sheet[x, y];
            }
        }

        return image;
    }

    private int CardOf(CharacterData character)
    {
        if (character.ClassId is < 0 or >= ClassCount)
        {
            throw new RomException($"Character {character.Id} has the unknown class {character.ClassId}. Check the table of characters.");
        }

        var card = rom.Word(ClassCards + character.ClassId * 2);
        return card != PortraitExtractor.ClassCard
            ? card
            : throw new RomException($"Class {character.ClassId} of character {character.Id} has no card. Check the table of portraits.");
    }

    private static IEnumerable<int> ArrivalsOf(IEnumerable<EventStep> steps) => steps.SelectMany<EventStep, int>(step => step switch
    {
        Arrive arrive => [arrive.CharacterId],
        IfHappened branch => ArrivalsOf(branch.Then.Concat(branch.Otherwise)),
        _ => [],
    });
}
