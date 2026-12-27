using System.Collections.Immutable;
using Fe4.Core.Data;
using Fe4.Core.Rules;

namespace Fe4.Core.Battle;

/// <summary>Puts a chapter's units on its map, as they are in the first turn.</summary>
public sealed class BattleSetup(GameData data, HolyBloodData holyBlood)
{
    private const int GoldPerCharacterMoney = 1000;
    private const int GoldPerClassMoney = 100;

    private readonly Dictionary<int, CharacterData> _characters = data.Characters.ToDictionary(row => row.Id);
    private readonly Dictionary<int, ClassData> _classes = data.Classes.ToDictionary(row => row.Id);
    private readonly Dictionary<int, ItemData> _items = data.Items.ToDictionary(row => row.Id);

    public BattleState Start(ChapterData chapter, BattleMap map)
    {
        RequireMapOf(chapter, map);
        return new BattleState(
            map,
            chapter.Armies,
            chapter.StartingUnits.Select((placement, id) => Create(id, placement with { Formation = StartingSlot(placement) })),
            chapter.Locations);
    }

    // Group entries encode an unspecified slot as $FF. Deployment keeps its low five bits.
    // Individual arrivals have no such byte, so Create must not do this for every null.
    internal static int? StartingSlot(UnitPlacement placement) =>
        placement is { Ai: not null, Formation: null } ? 31 : placement.Formation;

    /// <summary>Throws <see cref="InvalidDataException"/> if a map does not have the size that a chapter needs.</summary>
    internal static void RequireMapOf(ChapterData chapter, BattleMap map)
    {
        if (map.Width != chapter.MapWidth || map.Height != chapter.MapHeight)
        {
            throw new InvalidDataException(
                $"The chapter needs a {chapter.MapWidth}x{chapter.MapHeight} map, but this one is {map.Width}x{map.Height}.");
        }
    }

    /// <summary>Creates a unit with all its HP and its first usable weapon equipped.</summary>
    /// <param name="id">Its number in the battle.</param>
    public BattleUnit Create(int id, UnitPlacement placement)
    {
        var character = Find(_characters, placement.CharacterId, "character");
        if (character.Kind == CharacterKind.Child)
        {
            throw new NotSupportedException(
                $"Character {character.Id} is a child of the second generation, whose stats come from the parents. "
                + "That is not implemented yet: it is part of milestone M5.");
        }

        var unitClass = Find(_classes, character.ClassId, "class");
        var unit = new BattleUnit
        {
            Id = id,
            Character = character,
            Class = unitClass,
            Level = character.Level,
            PersonalStats = character.PersonalStats,
            Hp = 0,
            Army = placement.Army,
            Position = new Tile(placement.X, placement.Y),
            Inventory = InventoryOf(character),
            Gold = character.Kind == CharacterKind.Static
                ? (character.RawMoney ?? 0) * GoldPerCharacterMoney
                : unitClass.RawMoney * GoldPerClassMoney,
            IsLeader = placement.IsLeader,
            Ai = placement.Ai,
            Formation = placement.Formation,
        };
        return unit with { Hp = UnitStats.MaxHp(unit), EquippedSlot = Equipment.FirstUsableWeapon(unit, holyBlood) };
    }

    private ImmutableArray<InventoryItem> InventoryOf(CharacterData character)
    {
        var items = character.ItemIds.Select((id, place) => (Id: id, Number: character.ItemNumbers?[place]));
        // An enemy also carries what it drops, which may already be among its items.
        if (character.DropItemId is { } drop && !character.ItemIds.Contains(drop))
        {
            items = items.Append((drop, character.DropId));
        }

        // The original only counts the uses of the player's items.
        var wearsOut = character.Kind == CharacterKind.Static;
        return
        [
            .. items.Select(carried => (Item: Find(_items, carried.Id, "item"), carried.Number))
                .Select(carried => new InventoryItem(
                    carried.Item, wearsOut ? carried.Item.Durability : null, Number: carried.Number)),
        ];
    }

    private static T Find<T>(Dictionary<int, T> rows, int id, string name) => rows.TryGetValue(id, out var row)
        ? row
        : throw new InvalidDataException($"There is no {name} {id}. Run the extractor again, as the README says.");
}
