using System.Text.Json;

namespace Fe4.Core.Data;

/// <summary>The game's tables, and the folder of JSON files they are kept in.</summary>
public sealed record GameData(
    IReadOnlyList<CharacterData> Characters,
    IReadOnlyList<ClassData> Classes,
    IReadOnlyList<ItemData> Items)
{
    private const string CharactersFile = "characters.json";
    private const string ClassesFile = "classes.json";
    private const string ItemsFile = "items.json";

    public void Save(string folder)
    {
        Directory.CreateDirectory(folder);
        Write(folder, CharactersFile, Characters);
        Write(folder, ClassesFile, Classes);
        Write(folder, ItemsFile, Items);
    }

    public static GameData Load(string folder) => new(
        Read<CharacterData>(folder, CharactersFile),
        Read<ClassData>(folder, ClassesFile),
        Read<ItemData>(folder, ItemsFile));

    private static void Write<T>(string folder, string file, IReadOnlyList<T> rows)
    {
        using var stream = File.Create(Path.Combine(folder, file));
        JsonSerializer.Serialize(stream, rows, JsonFormat.Options);
    }

    private static List<T> Read<T>(string folder, string file)
    {
        var path = Path.Combine(folder, file);
        try
        {
            using var stream = File.OpenRead(path);
            var rows = JsonSerializer.Deserialize<List<T>>(stream, JsonFormat.ExtractedData)
                ?? throw new JsonException("The table is empty.");
            for (var i = 0; i < rows.Count; i++)
            {
                ValidateRow(rows[i], i);
            }

            return rows;
        }
        catch (JsonException error)
        {
            throw new InvalidDataException($"{path} is not valid. {error.Message} Run the extractor again, as the README says.", error);
        }
    }

    // Some fields can be omitted only for particular kinds of rows.
    private static void ValidateRow(object? row, int index)
    {
        void Require(object? value, string field)
        {
            if (value is null)
            {
                throw new JsonException($"Row {index} is missing '{field}'.");
            }
        }

        switch (row)
        {
            case null:
                throw new JsonException($"Row {index} is empty.");
            case ClassData unitClass:
                Require(unitClass.WeaponRanks, "weaponRanks");
                foreach (var type in Enum.GetValues<WeaponType>())
                {
                    if (!unitClass.WeaponRanks.ContainsKey(type))
                    {
                        var key = JsonNamingPolicy.CamelCase.ConvertName(type.ToString());
                        throw new JsonException($"Row {index} is missing '{key}' in weaponRanks.");
                    }
                }

                break;
            case ItemData item when item.EquipmentType != EquipmentType.Ring:
                Require(item.Weapon, "weapon");
                Require(item.BrokenItemId, "brokenItemId");
                break;
            case CharacterData character:
                if (character.Kind is CharacterKind.Static or CharacterKind.Holy)
                {
                    Require(character.PersonalStats, "personalStats");
                    Require(character.PersonalGrowths, "personalGrowths");
                    Require(character.FatherId, "fatherId");
                    Require(character.RawMoney, "rawMoney");
                }

                if (character.Kind is CharacterKind.Static or CharacterKind.Child)
                {
                    Require(character.ItemNumbers, "itemNumbers");
                }

                if (character.Kind != CharacterKind.Enemy)
                {
                    Require(character.GenerationId, "generationId");
                }

                if (character.Kind != CharacterKind.Child)
                {
                    Require(character.LeadershipStars, "leadershipStars");
                }

                if (character.DropId is not null || character.DropItemId is not null)
                {
                    Require(character.DropId, "dropId");
                    Require(character.DropItemId, "dropItemId");
                }

                break;
        }
    }
}
