using Fe4.Core.Data;

namespace Fe4.Extractor.Tests;

public sealed class HolyBloodExtractorTests(ExtractedDataFixture fixture) : IClassFixture<ExtractedDataFixture>
{
    // Where the table is in the file, and where the made up ROM puts what it points to.
    private const int Table = 0x389C9;
    private const int RowOffset = 0x40;

    [Fact]
    public void BaldrGivesSwordsAndTyrfing()
    {
        var baldr = fixture.HolyBlood.Of(HolyBloodline.Baldr);

        Assert.Equal(WeaponType.Sword, baldr.WeaponType);
        Assert.Equal("ティルフィング", fixture.JapaneseData.Items[baldr.HolyItemId].JapaneseName);
        Assert.Equal(new Stats(20, 10, 0, 10, 0, 0, 0, 10), baldr.Growths);
        Assert.Equal(new Stats(0, 0, 0, 10, 10, 0, 20, 0), baldr.WeaponBonus);
    }

    [Fact]
    public void EachHolyWeaponPointsToItsBloodline()
    {
        // The bonus of an item is the number of its bloodline, counted from 1. The rules rely on it.
        var weapons = fixture.JapaneseData.Items.Where(item => item.StatBonusId is >= 1 and <= 13 && item.Weapon is not null);

        Assert.All(weapons, item => Assert.Equal(
            item.Id, fixture.HolyBlood.Of((HolyBloodline)(item.StatBonusId - 1)).HolyItemId));
    }

    [Fact]
    public void UnknownValuesStopTheExtraction()
    {
        var type = Assert.Throws<RomException>(() => ExtractWith(type: 10, item: 1));
        Assert.Contains("Unknown weapon type $0A at $838A09", type.Message);

        var item = Assert.Throws<RomException>(() => ExtractWith(type: 0, item: 2));
        Assert.Contains("Item $02 at $838A0A is not a holy weapon of type Sword", item.Message);
    }

    /// <summary>Every bloodline is the same row of a ROM with nothing else, and there are no items.</summary>
    private static HolyBloodData ExtractWith(byte type, byte item)
    {
        var image = new byte[0x40000];
        for (var i = 0; i < 13; i++)
        {
            image[Table + i * 2] = RowOffset;
        }

        image[Table + RowOffset] = type;
        image[Table + RowOffset + 1] = item;
        return new HolyBloodExtractor(new Rom(image), []).Extract();
    }
}
