using Fe4.Core.Data;

namespace Fe4.Extractor;

/// <summary>Reads the character, class and item tables of bank $83.</summary>
public sealed class TableExtractor
{
    private const int NoItem = 0xFF;
    private const int Unbreakable = 0xFF;
    private const int WeaponTypeCount = 10;

    private readonly Rom _japanese;
    private readonly EnglishNameExtractor? _englishNames;
    private readonly DescriptionExtractor _descriptions;
    private readonly OffsetTable _classNames;
    private readonly OffsetTable _classes;
    private readonly OffsetTable _characterNames;
    private readonly OffsetTable _characters;
    private readonly OffsetTable _itemNames;
    private readonly OffsetTable _items;
    private readonly OffsetTable _brokenItems;
    private readonly PlayerItems _playerItems;
    private readonly IReadOnlyDictionary<int, int> _destinedLovers;

    /// <param name="japanese">Where every value comes from.</param>
    /// <param name="english">Where English names and descriptions come from, if given.</param>
    public TableExtractor(Rom japanese, Rom? english = null)
    {
        _japanese = japanese;
        _englishNames = english is null ? null : new EnglishNameExtractor(english);
        _descriptions = new DescriptionExtractor(japanese, english);
        _classNames = new OffsetTable(japanese, 0x838AB3, 72);
        _classes = new OffsetTable(japanese, 0x838F35, 72);
        _characterNames = new OffsetTable(japanese, 0x839A59, 570);
        _characters = new OffsetTable(japanese, 0x83ADF5, 569);
        _itemNames = new OffsetTable(japanese, 0x83DC12, 138);
        _items = new OffsetTable(japanese, 0x83E9D0, 138);
        _brokenItems = new OffsetTable(japanese, 0x87E2DC, WeaponTypeCount);
        _playerItems = new PlayerItems(japanese);
        _destinedLovers = new LoverExtractor(japanese).ExtractDestined();
    }

    public GameData Extract() => new(
        [.. Enumerable.Range(1, _characters.Count).Select(ReadCharacter)],
        [.. Enumerable.Range(0, _classes.Count).Select(ReadClass)],
        [.. Enumerable.Range(0, _items.Count).Select(ReadItem)]);

    private CharacterData ReadCharacter(int id)
    {
        var address = _characters[id - 1];
        var kind = Defined<CharacterKind>(_japanese.Byte(address));
        var character = kind switch
        {
            CharacterKind.Static or CharacterKind.Holy => ReadFullCharacter(address, kind),
            CharacterKind.Child => ReadChild(address),
            _ => ReadEnemy(address),
        };

        return character.Id == id
            ? character
            : throw new RomException($"Character {id} is stored with ID {character.Id}.");
    }

    private CharacterData ReadFullCharacter(int address, CharacterKind kind)
    {
        var id = _japanese.Word(address + 0x0D);
        var nameId = _japanese.Word(address + 0x0F);
        // Only the player's units carry items that exist once in the whole game.
        var usesPlayerItems = kind == CharacterKind.Static;
        return new CharacterData
        {
            Id = id,
            Kind = kind,
            JapaneseName = CharacterName(nameId),
            EnglishName = _englishNames?.OfCharacter(id, nameId),
            PersonalStats = ReadStats(address + 0x01, hasLuck: true),
            ClassId = _japanese.Byte(address + 0x09),
            Level = _japanese.Byte(address + 0x0A),
            LeadershipStars = _japanese.Byte(address + 0x0B),
            RawMoney = _japanese.Byte(address + 0x0C),
            GenerationId = _japanese.Byte(address + 0x11),
            Gender = Defined<Gender>(_japanese.Byte(address + 0x12)),
            FatherId = _japanese.Byte(address + 0x13),
            PersonalGrowths = ReadStats(address + 0x14, hasLuck: true),
            Skills = SkillBits.OfCharacter(
                _japanese.Word(address + 0x1C) | _japanese.Byte(address + 0x1E) << 16),
            HolyBlood = ReadHolyBlood(address + 0x1F),
            ItemIds = ReadItems(address + 0x23, usesPlayerItems),
            ItemNumbers = usesPlayerItems ? ReadItems(address + 0x23, usesPlayerItems: false) : null,
            DestinedLoverId = _destinedLovers.TryGetValue(id, out var lover) ? lover : null,
            DropItemId = ReadDrop(address + 0x25) is { } drop ? _playerItems.ItemOf(drop) : null,
            DropId = ReadDrop(address + 0x25),
        };
    }

    private CharacterData ReadChild(int address)
    {
        var id = _japanese.Word(address + 0x03);
        var nameId = _japanese.Word(address + 0x05);
        return new CharacterData
        {
            Id = id,
            Kind = CharacterKind.Child,
            JapaneseName = CharacterName(nameId),
            EnglishName = _englishNames?.OfCharacter(id, nameId),
            ClassId = _japanese.Byte(address + 0x01),
            Level = _japanese.Byte(address + 0x02),
            GenerationId = _japanese.Byte(address + 0x07),
            Gender = Defined<Gender>(_japanese.Byte(address + 0x08)),
            ItemIds = ReadItems(address + 0x09, usesPlayerItems: true),
            ItemNumbers = ReadItems(address + 0x09, usesPlayerItems: false),
        };
    }

    private CharacterData ReadEnemy(int address)
    {
        var id = _japanese.Word(address + 0x01);
        var nameId = _japanese.Word(address + 0x03);
        return new CharacterData
        {
            Id = id,
            Kind = CharacterKind.Enemy,
            JapaneseName = CharacterName(nameId),
            EnglishName = _englishNames?.OfCharacter(id, nameId),
            ClassId = _japanese.Byte(address + 0x05),
            Gender = Defined<Gender>(_japanese.Byte(address + 0x06)),
            Level = _japanese.Byte(address + 0x07),
            LeadershipStars = _japanese.Byte(address + 0x08),
            ItemIds = ReadItems(address + 0x0A, usesPlayerItems: false),
            DropItemId = ReadDrop(address + 0x0C) is { } drop ? _playerItems.ItemOf(drop) : null,
            DropId = ReadDrop(address + 0x0C),
        };
    }

    private ClassData ReadClass(int id)
    {
        var address = _classes[id];
        return new ClassData
        {
            Id = id,
            JapaneseName = Names.Japanese(_japanese, _classNames[id]),
            EnglishName = _englishNames?.OfClass(id),
            PromotionLevel = _japanese.Byte(address),
            BaseStats = ReadStats(address + 0x01, hasLuck: false),
            Growths = ReadStats(address + 0x08, hasLuck: false),
            WeaponRanks = Enum.GetValues<WeaponType>().ToDictionary(
                type => type,
                type => Defined<WeaponRank>(_japanese.Byte(address + 0x0F + (int)type))),
            Movement = _japanese.Byte(address + 0x19),
            MovementType = Defined<MovementType>(_japanese.Byte(address + 0x1A)),
            TerrainAvoidTable = _japanese.Byte(address + 0x1B),
            Skills = SkillBits.OfClass(_japanese.Word(address + 0x1C)),
            RawMoney = _japanese.Byte(address + 0x1E),
        };
    }

    private ItemData ReadItem(int id)
    {
        var address = _items[id];
        var nameId = _japanese.Byte(address);
        var type = Defined<EquipmentType>(_japanese.Byte(address + 0x01));
        var durability = _japanese.Byte(address + 0x02);
        var rank = Defined<WeaponRank>(_japanese.Byte(address + 0x07));
        var weapon = type == EquipmentType.Ring ? null : ReadWeapon(address + 0x0A);
        return new ItemData
        {
            Id = id,
            JapaneseName = Names.Japanese(_japanese, _itemNames[nameId]),
            EnglishName = _englishNames?.OfItem(id, nameId),
            JapaneseDescription = _descriptions.OfItem(nameId),
            EnglishDescription = _descriptions.EnglishOfItem(id, nameId),
            EquipmentType = type,
            Durability = durability == Unbreakable ? null : durability,
            BrokenItemId = weapon is null ? null : ReadBrokenItem(id, weapon.Type, rank),
            Cost = _japanese.Word(address + 0x03),
            StatBonusId = _japanese.Byte(address + 0x05),
            StaffEffectId = _japanese.Byte(address + 0x06),
            Rank = rank,
            Skills = SkillBits.OfItem(_japanese.Word(address + 0x08)),
            Weapon = weapon,
        };
    }

    /// <summary>Each type has an item for the holy weapons and then one for each rank, from A to C.</summary>
    private int ReadBrokenItem(int id, WeaponType type, WeaponRank rank)
    {
        if (rank == WeaponRank.None)
        {
            throw new RomException($"Item {id} can break, but it has no rank that tells what it becomes.");
        }

        var broken = _japanese.Byte(_brokenItems[(int)type] + (rank == WeaponRank.Holy ? 0 : (int)rank + 1));
        return broken < _items.Count
            ? broken
            : throw new RomException($"Item {id} becomes the unknown item {broken} when it breaks.");
    }

    private int? ReadDrop(int address) => _japanese.Byte(address) is var drop && drop == NoItem ? null : drop;

    private WeaponData ReadWeapon(int address)
    {
        var effectiveness = _japanese.Byte(address + 0x06);
        return new WeaponData
        {
            Type = Defined<WeaponType>(_japanese.Byte(address)),
            Might = _japanese.Byte(address + 0x01),
            Accuracy = _japanese.Byte(address + 0x02),
            Weight = _japanese.Byte(address + 0x03),
            MinRange = _japanese.Byte(address + 0x04),
            MaxRange = _japanese.Byte(address + 0x05),
            EffectiveAgainst =
                [.. Enum.GetValues<Effectiveness>().Where(target => (effectiveness >> (int)target & 1) != 0)],
            Trait = Defined<WeaponTrait>(_japanese.Byte(address + 0x07)),
            AdditionalInfo = _japanese.Byte(address + 0x08),
        };
    }

    private Stats ReadStats(int address, bool hasLuck)
    {
        var values = _japanese.Bytes(address, hasLuck ? 8 : 7);
        return new Stats(
            values[0], values[1], values[2], values[3], values[4], values[5], values[6], hasLuck ? values[7] : 0);
    }

    /// <summary>Two bits a bloodline, minor then major, eight bloodlines a word.</summary>
    private List<HolyBlood> ReadHolyBlood(int address)
    {
        var bits = (uint)(_japanese.Word(address) | _japanese.Word(address + 2) << 16);
        var blood = new List<HolyBlood>();
        foreach (var bloodline in Enum.GetValues<HolyBloodline>())
        {
            var pair = bits >> ((int)bloodline * 2) & 0b11;
            if (pair != 0)
            {
                blood.Add(new HolyBlood(bloodline, IsMajor: (pair & 0b10) != 0));
            }
        }

        return blood;
    }

    private List<int> ReadItems(int address, bool usesPlayerItems)
    {
        var items = new List<int>();
        foreach (var item in _japanese.Bytes(address, 2))
        {
            if (item != NoItem)
            {
                items.Add(usesPlayerItems ? _playerItems.ItemOf(item) : item);
            }
        }

        return items;
    }

    private string CharacterName(int nameId) => Names.Japanese(_japanese, _characterNames[nameId]);

    private static T Defined<T>(int value) where T : struct, Enum
    {
        var result = (T)Enum.ToObject(typeof(T), value);
        return Enum.IsDefined(result)
            ? result
            : throw new RomException($"${value:X2} is not a known {typeof(T).Name}.");
    }
}
