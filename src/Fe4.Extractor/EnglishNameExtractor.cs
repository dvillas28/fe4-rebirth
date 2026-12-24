namespace Fe4.Extractor;

/// <summary>Finds the name that Project Naga gives to each character, class and item.</summary>
public sealed class EnglishNameExtractor(Rom english)
{
    private const int CharacterLabelsOffset = 0x500000;
    private const int CharacterLabelCount = 570;
    private const int ClassLabelsOffset = 0x502400;
    private const int ClassLabelCount = 72;
    private const int ItemLabelsOffset = 0x504000;
    private const int ItemLabelCount = 138;

    private readonly MenuLabelReader _labels = new(english);

    /// <param name="nameId">The name in the character's record, counted from 0.</param>
    public string OfCharacter(int id, int nameId) =>
        Names.English(english, id) ?? Label(CharacterLabelsOffset, CharacterLabelCount, nameId, $"character {id}");

    public string OfClass(int id) => Label(ClassLabelsOffset, ClassLabelCount, id, $"class {id}");

    /// <param name="nameId">The name in the item's record, counted from 0.</param>
    public string OfItem(int id, int nameId) => Label(ItemLabelsOffset, ItemLabelCount, nameId, $"item {id}");

    private string Label(int tableOffset, int count, int nameId, string owner) => nameId >= 0 && nameId < count
        ? _labels.Read(tableOffset + nameId * MenuLabelReader.RecordSize, owner)
        : throw new RomException(
            $"English name of {owner}: there is no name {nameId} among the {count} at 0x{tableOffset:X}.");
}
