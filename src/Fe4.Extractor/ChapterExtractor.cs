using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;

namespace Fe4.Extractor;

/// <summary>Reads who is on the map of the prologue.</summary>
/// <param name="english">Where the English names of the armies and the castles come from, if given.</param>
public sealed class ChapterExtractor(Rom rom, Rom? english = null)
{
    private const int EventBank = 0x900000;
    private const int EndOfList = 0xFFFF;

    private const int ChapterScripts = 0x86C739;
    private const int ChapterDescriptions = 0x86C760;
    private const int ArmyDescriptions = 0x86C784;
    private const int ArmyDescriptionCount = 4; // The prologue's. The rest are of other chapters.
    private const int MaxArmies = 7;

    private const int UnitGroups = 0x81C000;
    private const int BytesPerUnit = 8;
    private const int MaxUnits = 72;
    private const int StartingGroup = 0;
    private const int ArrivingGroup = 1;
    private const int None = 0xFF;

    private const int CastleType = 0;
    private const int VillageType = 2;

    // Sigurd, Naoise and Alec are in no group: the opening event puts them on the map.
    private const int OpeningPlacements = 0xB18136;
    private const int OpeningPlacementCount = 3;
    private const int BytesPerPlacement = 7;

    // By the number of the castle's name. The other songs are of other chapters.
    private const int TownSongs = 0x8A9D79;
    private const int TownSongCount = 46;
    private const int GrannvaleTownSong = 0x6D;
    private const int VerdaneTownSong = 0x88;

    private readonly DamageExtractor _damage = new(rom);
    private readonly BannerExtractor _banners = new(rom);
    private readonly EnglishNameExtractor? _englishNames = english is null ? null : new EnglishNameExtractor(english);
    private readonly OffsetTable _armyNames = new(rom, 0x83D8E8, 55);
    private readonly OffsetTable _castleNames = new(rom, 0x83F517, 46);

    /// <param name="map">The prologue's.</param>
    public ChapterData ExtractPrologue(MapData map, IReadOnlyList<CharacterData> characters)
    {
        var (armyIds, relations, _, _) = ReadScript(OpeningList());
        var armies = armyIds.Select((id, number) => ReadArmy(id, relations[number])).ToArray();
        var chapter = new ChapterData(
            map.Width,
            map.Height,
            armies,
            ReadLocations(map, EventBank | rom.Word(PrologueDescription())),
            [.. ReadOpeningPlacements(armyIds[ChapterData.PlayerArmy]), .. ReadGroup(StartingGroup)],
            ReadGroup(ArrivingGroup));
        chapter.Validate();

        var known = characters.Select(character => character.Id).ToHashSet();
        var unknown = chapter.StartingUnits.Concat(chapter.ArrivingUnits)
            .FirstOrDefault(unit => !known.Contains(unit.CharacterId));
        return unknown is null
            ? chapter
            : throw new RomException($"The prologue uses character {unknown.CharacterId}, which does not exist.");
    }

    /// <summary>Returns where each army of the prologue is described, in the order of their numbers.</summary>
    internal int[] PrologueArmyAddresses() => [.. ReadScript(OpeningList()).Armies.Select(ArmyDescription)];

    /// <summary>Returns the number of the event that opens the prologue.</summary>
    internal int PrologueOpeningEvent()
    {
        var command = ReadScript(OpeningList()).FirstEvent;
        return rom.Byte(command + 1) == None
            ? rom.Word(command + 2)
            : throw new RomException("The opening of the prologue depends on what happened before.");
    }

    /// <summary>Returns what the prologue remembers for the rest of the game before it opens.</summary>
    internal int[] PrologueLastingEvents() => ReadScript(OpeningList()).LastingEvents;

    /// <summary>Returns where the prologue says what happens in its map, and when.</summary>
    internal int PrologueMapEvents() => rom.Pointer(rom.Pointer(ChapterScripts) + 5);

    /// <summary>Returns where the lists that describe the map of the prologue are.</summary>
    internal int PrologueDescription() => rom.Pointer(ChapterDescriptions);

    private int OpeningList() => rom.Pointer(rom.Pointer(ChapterScripts) + 2);

    /// <summary>Runs the commands that start a chapter, up to its first event.</summary>
    private (int[] Armies, Allegiance[][] Relations, int[] LastingEvents, int FirstEvent) ReadScript(int address)
    {
        var armies = new SortedDictionary<int, int>();
        var pairs = new List<(int One, int Other, Allegiance Relation)>();
        var lasting = new List<int>();
        while (true)
        {
            var command = rom.Byte(address);
            switch (command)
            {
                case 0x36: // Remembers something for the rest of the game.
                    lasting.Add(rom.Byte(address + 1));
                    address += 2;
                    break;
                case 0x4B: // Loads an army.
                    armies.Add(rom.Byte(address + 1), rom.Byte(address + 2));
                    address += 3;
                    break;
                case 0x4D: // Sets what two armies are to each other.
                    var relation = rom.Byte(address + 1) switch
                    {
                        1 => Allegiance.Enemy,
                        2 => Allegiance.Allied,
                        3 => Allegiance.Neutral,
                        var other => throw new RomException($"The armies of the prologue have the unknown relation {other}."),
                    };
                    pairs.Add((rom.Byte(address + 2), rom.Byte(address + 3), relation));
                    address += 4;
                    break;
                case 0x50: // Puts a unit in a castle, until the opening event takes it out.
                    address += 6;
                    break;
                case 0x30: // Runs an event.
                    return (Numbered(armies), Relations(armies.Count, pairs), [.. lasting], address);
                default:
                    throw new RomException($"The prologue starts with the unknown command ${command:X2}.");
            }
        }
    }

    private static int[] Numbered(SortedDictionary<int, int> armies) =>
        armies.Count <= MaxArmies && armies.Keys.SequenceEqual(Enumerable.Range(0, armies.Count))
            ? [.. armies.Values]
            : throw new RomException("The armies of the prologue are not numbered in order.");

    private static Allegiance[][] Relations(int count, List<(int One, int Other, Allegiance Relation)> pairs)
    {
        // Armies are neutral until the script says otherwise.
        var relations = Enumerable.Range(0, count)
            .Select(one => Enumerable.Range(0, count)
                .Select(other => one == other ? Allegiance.Own : Allegiance.Neutral)
                .ToArray())
            .ToArray();
        foreach (var (one, other, relation) in pairs)
        {
            if (one >= count || other >= count || one == other)
            {
                throw new RomException($"The prologue relates armies {one} and {other}, but has {count}.");
            }

            relations[one][other] = relation;
            relations[other][one] = relation;
        }

        return relations;
    }

    private ArmyData ReadArmy(int id, Allegiance[] relations)
    {
        var army = ArmyDescription(id);
        var name = rom.Byte(army);
        var homes = ReadList(rom.Word(army + 5));
        return homes.Length <= 1
            ? new ArmyData(
                name == None ? null : Names.Japanese(rom, _armyNames[name]),
                homes.Length == 0 ? null : homes[0],
                relations,
                name == None ? null : _englishNames?.OfArmy(id, name))
            : throw new RomException($"Army {id} starts with {homes.Length} castles instead of one.");
    }

    private int ArmyDescription(int id) => id < ArmyDescriptionCount
        ? rom.Pointer(ArmyDescriptions + id * 3)
        : throw new RomException($"The prologue has the unknown army {id}.");

    /// <summary>Reads a list of words in the bank of the events. Zero stands for no list.</summary>
    private int[] ReadList(int pointer)
    {
        var values = new List<int>();
        for (var address = EventBank | pointer; pointer != 0 && rom.Word(address) != EndOfList; address += 2)
        {
            if (values.Count == MaxUnits)
            {
                throw new RomException($"The list at ${EventBank | pointer:X6} does not end.");
            }

            values.Add(rom.Word(address));
        }

        return [.. values];
    }

    private LocationData[] ReadLocations(MapData map, int address)
    {
        // How far the castle goes to the left, up, right and down. The rules count on it.
        var area = DamageExtractor.TypeAddress(rom, CastleType) + 2;
        var reach = Enumerable.Range(0, 4).Select(i => (int)(sbyte)rom.Byte(area + i)).ToArray();
        return reach is [-Castles.SideReach, -Castles.UpperReach, Castles.SideReach, BattleState.GateDistance]
            ? [.. Enumerable.Range(0, rom.Byte(address)).Select(i => ReadLocation(map, address, i))]
            : throw new RomException($"The castles take an unknown area, ({string.Join(", ", reach)}), at ${area:X6}.");
    }

    private LocationData ReadLocation(MapData map, int list, int number)
    {
        var location = EventBank | rom.Word(list + 1 + number * 2);
        var (x, y) = (rom.Byte(location + 3), rom.Byte(location + 4));
        return rom.Byte(location + 2) switch
        {
            CastleType => new LocationData(
                rom.Byte(location),
                LocationKind.Castle,
                Names.Japanese(rom, _castleNames[rom.Byte(location + 1)]),
                x,
                y,
                GoldOf(CastleType),
                _damage.OfCastle(x, y),
                Services: ReadServices(location),
                Banner: _banners.Extract(map, x, y),
                TownSong: ReadTownSong(rom.Byte(location + 1)),
                EnglishName: _englishNames?.OfCastle(rom.Byte(location), rom.Byte(location + 1))),
            VillageType => new LocationData(
                rom.Byte(location),
                LocationKind.Village,
                null,
                x,
                y,
                GoldOf(VillageType),
                _damage.OfVillage(rom.Byte(location), x, y),
                _damage.OfClosedVillage(x, y)),
            var type => throw new RomException($"Location {number} of the prologue has the unknown type {type}."),
        };
    }

    /// <param name="castleName">The number of the castle's name. A castle keeps its song in every chapter.</param>
    private int ReadTownSong(int castleName)
    {
        var song = castleName < TownSongCount
            ? rom.Word(TownSongs + castleName * 2)
            : throw new RomException($"The name of castle {castleName} has no song for its town.");
        return song is GrannvaleTownSong or VerdaneTownSong
            ? song
            : throw new RomException($"The town of the castle with the name {castleName} has the song ${song:X2}, which is not extracted yet.");
    }

    private TownService[] ReadServices(int castle)
    {
        var bits = rom.Byte(castle + 5);
        var services = Enum.GetValues<TownService>().Where(service => (bits & (int)service) != 0).ToArray();
        if (services.Sum(service => (int)service) != bits)
        {
            throw new RomException($"Castle {rom.Byte(castle)} of the prologue has unknown services: ${bits:X2}.");
        }

        // No castle of the prologue has an item shop.
        return rom.Word(castle + 6) == 0
            ? services
            : throw new RomException($"Castle {rom.Byte(castle)} of the prologue has a list of items for sale, which is not read yet.");
    }

    private int GoldOf(int locationType) => rom.Word(DamageExtractor.TypeAddress(rom, locationType));

    private UnitPlacement[] ReadOpeningPlacements(int playerArmy)
    {
        var members = ReadList(rom.Word(ArmyDescription(playerArmy) + 3));
        return
        [
            .. Enumerable.Range(0, OpeningPlacementCount).Select(i =>
            {
                // "Run a command", "place a unit", who, no castle, and the tile.
                var address = OpeningPlacements + i * BytesPerPlacement;
                var character = rom.Word(address + 2);
                return rom.Word(address) == 0x504A && rom.Byte(address + 4) == None && members.Contains(character)
                    ? new UnitPlacement(
                        character,
                        rom.Byte(address + 5),
                        rom.Byte(address + 6),
                        ChapterData.PlayerArmy,
                        IsLeader: false,
                        Ai: null,
                        Formation: null)
                    : throw new RomException($"The prologue's opening does not place a unit at ${address:X6}.");
            }),
        ];
    }

    private UnitPlacement[] ReadGroup(int group)
    {
        var units = new List<UnitPlacement>();
        var address = UnitGroups + rom.Word(UnitGroups + group * 2);
        for (; rom.Word(address) != EndOfList; address += BytesPerUnit)
        {
            if (units.Count == MaxUnits)
            {
                throw new RomException($"The group of units {group} does not end.");
            }

            var formation = rom.Byte(address + 7);
            units.Add(new UnitPlacement(
                rom.Word(address),
                rom.Byte(address + 2),
                rom.Byte(address + 3),
                rom.Byte(address + 6),
                // The original only looks at the lowest bit.
                IsLeader: (rom.Byte(address + 4) & 1) != 0,
                rom.Byte(address + 5),
                formation == None ? null : formation));
        }

        return [.. units];
    }
}
