using Fe4.Core.Data;

namespace Fe4.Extractor.Tests;

public sealed class CombatExtractorTests(ExtractedDataFixture fixture) : IClassFixture<ExtractedDataFixture>
{
    // Where each table is in the file, and where the made up ROM puts what they point to.
    private const int Weaknesses = 0x38016;
    private const int Triangle = 0x4FB37;
    private const int TriangleRow = 0x40;
    private const int Siblings = 0x7BCE8;
    private const int Trios = 0x7BD8B;
    private const int Pair = 0x7C000;
    private const int Trio = 0x7C100;

    [Fact]
    public void EveryClassHasItsWeaknesses()
    {
        var combat = fixture.Combat;

        Assert.Equal(fixture.JapaneseData.Classes.Count, combat.ClassWeaknesses.Length);
        Assert.Equal([Effectiveness.Cavalry], combat.ClassWeaknesses[0]);
        // Dragon riders.
        Assert.Equal([Effectiveness.Fliers, Effectiveness.Dragons], combat.ClassWeaknesses[18]);
    }

    [Fact]
    public void TheTablesAreTheOriginals()
    {
        var combat = fixture.Combat;

        Assert.True(combat.HasAdvantage(WeaponType.Lance, over: WeaponType.Sword));
        Assert.False(combat.HasAdvantage(WeaponType.Sword, over: WeaponType.Lance));
        Assert.Equal([WeaponType.Thunder, WeaponType.Light, WeaponType.Dark], combat.WeaponTriangle[(int)WeaponType.Fire]);
        Assert.Equal([0, 0, 10, 20, 30, 40], combat.LeadershipBonuses);
        Assert.Equal(17, combat.Siblings.Length);
        Assert.Equal([1, 17], combat.Siblings[0]); // Sigurd and Ethlyn
        Assert.Equal([[305, 306, 307], [338, 339, 340], [470, 471, 472]], combat.TriangleAttacks);
        Assert.Equal(new CriticalBonuses(Sibling: 20, Lover: 20, TriangleAttack: 100), combat.CriticalBonuses);
    }

    [Theory]
    [InlineData(Weaknesses, 0x20, "Unknown weakness $20 at $838016: class 0")]
    [InlineData(Triangle + TriangleRow, 10, "Unknown or repeated weapon type $0A at $84FB77")]
    [InlineData(Pair + 2, 99, "Unknown character 99 at $87C002")]
    [InlineData(Pair + 4, 3, "The group at $87C000 has more than 2 characters")]
    [InlineData(Trio + 6, 3, "The group at $87C100 has more than 3 characters")]
    public void UnknownValuesStopTheExtraction(int offset, byte value, string problem)
    {
        var image = Image();
        Assert.Equal([[1, 2]], Extract(image).Siblings);

        image[offset] = value;

        Assert.Contains(problem, Assert.Throws<RomException>(() => Extract(image)).Message);
    }

    private CombatData Extract(byte[] image)
    {
        var data = fixture.JapaneseData;
        return new CombatExtractor(new Rom(image), new GameData([.. data.Characters.Take(3)], [data.Classes[0]], [])).Extract();
    }

    /// <summary>A ROM with a pair of siblings, the same trio three times and nothing else.</summary>
    private static byte[] Image()
    {
        var image = new byte[0x80000];
        for (var type = 0; type < CombatData.WeaponTypeCount; type++)
        {
            image[Triangle + type * 2] = TriangleRow;
        }

        image[Triangle + TriangleRow + 1] = 0xFF;
        (image[Siblings], image[Siblings + 1]) = (0x00, 0xC0);
        (image[Pair], image[Pair + 2]) = (1, 2);
        for (var i = 0; i < 3; i++)
        {
            (image[Trios + i * 2], image[Trios + i * 2 + 1]) = (0x00, 0xC1);
            image[Trio + i * 2] = (byte)(i + 1);
        }

        return image;
    }
}
