using Fe4.Core.Data;

namespace Fe4.Extractor;

/// <summary>Reads the tables that only matter in a fight.</summary>
/// <param name="data">Every character and class, to check what the tables name.</param>
public sealed class CombatExtractor(Rom rom, GameData data)
{
    private const int Bank = 0x870000;
    private const int ClassWeaknesses = 0x838016;
    private const int LeadershipBonuses = 0x84D9B0;
    private const int CriticalBonuses = 0x84DAEC;
    private const int Siblings = 0x87BCE8;
    private const int TriangleAttacks = 0x87BD8B;
    private const int TriangleAttackCount = 3;
    private const int EndOfTypes = 0xFF;

    private readonly OffsetTable _triangle = new(rom, 0x84FB37, CombatData.WeaponTypeCount);

    public CombatData Extract()
    {
        var combat = new CombatData(
            [.. data.Classes.Select(ReadWeaknesses)],
            [.. Enumerable.Range(0, _triangle.Count).Select(type => ReadTypes(_triangle[type]))],
            [.. rom.Bytes(LeadershipBonuses, CombatData.LeadershipCount).ToArray().Select(bonus => (int)bonus)],
            [.. SiblingAddresses().Select(address => ReadGroup(address, 2))],
            [
                .. Enumerable.Range(0, TriangleAttackCount)
                    .Select(i => ReadGroup(Bank | rom.Word(TriangleAttacks + i * 2), 3)),
            ],
            new CriticalBonuses(
                Sibling: rom.Byte(CriticalBonuses),
                Lover: rom.Byte(CriticalBonuses + 1),
                TriangleAttack: rom.Byte(CriticalBonuses + 2)));
        combat.Validate();
        return combat;
    }

    private Effectiveness[] ReadWeaknesses(ClassData unitClass)
    {
        var address = ClassWeaknesses + unitClass.Id;
        var bits = rom.Byte(address);
        var kinds = Enum.GetValues<Effectiveness>();
        if (bits >> kinds.Length != 0)
        {
            throw new RomException($"Unknown weakness ${bits:X2} at ${address:X6}: class {unitClass.Id}.");
        }

        return [.. kinds.Where(kind => (bits >> (int)kind & 1) != 0)];
    }

    private WeaponType[] ReadTypes(int address)
    {
        var types = new List<WeaponType>();
        for (; rom.Byte(address) != EndOfTypes; address++)
        {
            var type = (WeaponType)rom.Byte(address);
            if (!Enum.IsDefined(type) || types.Contains(type))
            {
                throw new RomException($"Unknown or repeated weapon type ${(int)type:X2} at ${address:X6}: the weapon triangle.");
            }

            types.Add(type);
        }

        return [.. types];
    }

    private IEnumerable<int> SiblingAddresses()
    {
        for (var pointer = Siblings; rom.Word(pointer) != 0; pointer += 2)
        {
            yield return Bank | rom.Word(pointer);
        }
    }

    private int[] ReadGroup(int address, int size)
    {
        var ids = new int[size];
        for (var i = 0; i < size; i++)
        {
            ids[i] = rom.Word(address + i * 2);
            if (data.Characters.All(character => character.Id != ids[i]))
            {
                throw new RomException($"Unknown character {ids[i]} at ${address + i * 2:X6}: a group that attacks together.");
            }
        }

        var end = address + size * 2;
        return rom.Word(end) == 0
            ? ids
            : throw new RomException($"The group at ${address:X6} has more than {size} characters.");
    }
}
