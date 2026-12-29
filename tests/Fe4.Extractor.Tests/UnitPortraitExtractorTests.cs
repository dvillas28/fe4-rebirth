using Fe4.Core.Data;

namespace Fe4.Extractor.Tests;

public sealed class UnitPortraitExtractorTests(ExtractedDataFixture fixture) : IClassFixture<ExtractedDataFixture>
{
    private const int Barbarian = 69;
    private const int Brigand = 71;

    [Fact]
    public void EveryUnitOfThePrologueHasOne()
    {
        var extracted = new UnitPortraitExtractor(fixture.Original).ExtractPrologue(fixture.Prologue, fixture.PrologueEvents, fixture.Data.Characters);
        // Those of 5, 6, 10, 14, 17 and 260 come in its events.
        Assert.Equal(
            [1, 2, 3, 4, 5, 6, 7, 10, 14, 17, 64, 65, 66, 67, 68, 69, 70, 71, 77, 260],
            extracted.Portraits.Keys.Order());
        var folder = Directory.CreateTempSubdirectory();
        try
        {
            extracted.Save(folder.FullName);
            Assert.Equal(20, folder.GetFiles("*.png").Length);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public void AFaceIsThatOfTheConversationsWithOneColorChanged()
    {
        var face = Extract(1);
        var talking = new PortraitExtractor(fixture.Original).Extract(1);
        Assert.Equal((48, 64), (face.Width, face.Height));
        var changes = Pixels(face).Zip(Pixels(talking)).Where(pair => pair.First != pair.Second).Distinct();
        Assert.Equal((new Rgba(107, 107, 107, 255), new Rgba(24, 24, 24, 255)), Assert.Single(changes));
    }

    [Fact]
    public void TheRestHaveTheCardOfTheirClass()
    {
        Assert.Equal(Pixels(Extract(Barbarian)), Pixels(Extract(66)));
        Assert.Equal((default, new Rgba(41, 24, 8, 255)), (Extract(Barbarian)[0, 0], Extract(Barbarian)[1, 0]));
        // The same drawing in other colors.
        Assert.NotEqual(Pixels(Extract(Barbarian)), Pixels(Extract(Brigand)));
    }

    [Fact]
    public void AClassWithoutACardStops()
    {
        // Sigurd's.
        var lord = CharacterOf(Barbarian) with { ClassId = 6 };
        Assert.Contains("has no card", Assert.Throws<RomException>(() => new UnitPortraitExtractor(fixture.Original).Extract(lord)).Message);
        var unknown = lord with { ClassId = 72 };
        Assert.Contains("unknown class 72", Assert.Throws<RomException>(() => new UnitPortraitExtractor(fixture.Original).Extract(unknown)).Message);
    }

    private Image Extract(int id) => new UnitPortraitExtractor(fixture.Original).Extract(CharacterOf(id));

    private CharacterData CharacterOf(int id)
    {
        _ = fixture.Original;
        return fixture.JapaneseData.Characters.Single(character => character.Id == id);
    }

    private static IEnumerable<Rgba> Pixels(Image image) =>
        from y in Enumerable.Range(0, UnitPortraitExtractor.Height)
        from x in Enumerable.Range(0, UnitPortraitExtractor.Width)
        select image[x, y];
}
