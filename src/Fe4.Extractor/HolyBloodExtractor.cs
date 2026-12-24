using Fe4.Core.Data;

namespace Fe4.Extractor;

/// <summary>Reads what each holy bloodline gives.</summary>
/// <param name="items">Every item, to check the holy weapons.</param>
public sealed class HolyBloodExtractor(Rom rom, IReadOnlyList<ItemData> items)
{
    private readonly OffsetTable _bloodlines = new(rom, 0x8389C9, HolyBloodData.BloodlineCount);

    public HolyBloodData Extract()
    {
        var blood = new HolyBloodData([.. Enum.GetValues<HolyBloodline>().Select(Read)]);
        blood.Validate();
        return blood;
    }

    private BloodlineData Read(HolyBloodline bloodline)
    {
        var address = _bloodlines[(int)bloodline];
        var type = (WeaponType)rom.Byte(address);
        if (!Enum.IsDefined(type))
        {
            throw new RomException($"Unknown weapon type ${(int)type:X2} at ${address:X6}: the blood of {bloodline}.");
        }

        var itemId = rom.Byte(address + 0x01);
        var item = items.FirstOrDefault(item => item.Id == itemId);
        if (item?.Rank != WeaponRank.Holy || item.Weapon?.Type != type)
        {
            throw new RomException(
                $"Item ${itemId:X2} at ${address + 1:X6} is not a holy weapon of type {type}: the blood of {bloodline}.");
        }

        var growths = new int[8];
        for (var i = 0; i < growths.Length; i++)
        {
            growths[i] = (sbyte)rom.Byte(address + 0x02 + i);
        }

        var bonus = rom.Bytes(address + 0x0A, 6);
        return new BloodlineData(
            bloodline,
            type,
            itemId,
            new Stats(
                growths[0], growths[1], growths[2], growths[3], growths[4], growths[5], growths[6], growths[7]),
            new Stats(0, bonus[0], bonus[1], bonus[2], bonus[3], bonus[4], bonus[5], 0));
    }
}
