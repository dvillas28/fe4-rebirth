using Fe4.Core.Data;

namespace Fe4.Extractor.Tests;

public class MapSpriteExtractorTests(ExtractedDataFixture fixture) : IClassFixture<ExtractedDataFixture>
{
    private const int KnightLord = 6;
    private const int MasterKnight = 8;
    private const int Child = 66;

    [Fact]
    public void EverySpriteHasAPictureOfItsSize()
    {
        var (data, pictures, _) = fixture.MapSprites;

        Assert.Equal((64, 31), (data.Sprites.Count(sprite => !sprite.IsTall), data.Sprites.Count(sprite => sprite.IsTall)));
        Assert.Equal(data.Sprites.Length, pictures.Count);
        foreach (var (sprite, picture) in data.Sprites.Zip(pictures))
        {
            var size = sprite.IsTall ? 32 : 24;
            Assert.Equal((4 * size, 5 * size), (picture.Width, picture.Height));
        }
    }

    [Fact]
    public void OnlyFramesTheGameNeverShowsAreEmpty()
    {
        var (data, pictures, _) = fixture.MapSprites;

        foreach (var (sprite, picture) in data.Sprites.Zip(pictures))
        {
            var size = sprite.IsTall ? 32 : 24;
            for (var cell = 0; cell < 20; cell++)
            {
                var row = cell / 4;
                var isExpected = sprite.Name switch
                {
                    // Oifey as a child is only seen walking right.
                    "short-63" => row == 2,
                    // The ballistas never move.
                    "tall-21" or "tall-22" or "tall-23" or "tall-24" => row < 2 && cell != 3,
                    _ => cell != 3,
                };
                Assert.True(isExpected == HasPixels(picture, cell % 4 * size, row * size, size), $"{sprite.Name}, cell {cell}");
            }
        }
    }

    [Fact]
    public void PicturesOnlyHaveThePlayersColors()
    {
        var (data, pictures, _) = fixture.MapSprites;

        var found = pictures.SelectMany(Pixels).Distinct().Where(pixel => pixel.Alpha != 0)
            .Select(pixel => $"#{pixel.Red:x2}{pixel.Green:x2}{pixel.Blue:x2}");

        Assert.Equal(data.Colors.Player.Order(), found.Order());
    }

    [Fact]
    public void SomeCharactersHaveTheirOwnSprite()
    {
        var data = fixture.MapSprites.Data;

        Assert.Equal("tall-10", data.SpriteOf(KnightLord, Gender.Male, characterId: 1).Name);
        Assert.Equal("tall-08", data.SpriteOf(KnightLord, Gender.Male, characterId: 25).Name);
        // The original goes on to the rules of the next class.
        Assert.Equal("tall-03", data.SpriteOf(KnightLord, Gender.Male, characterId: 2).Name);

        var oifey = data.SpriteOf(Child, Gender.Male, characterId: 220);
        Assert.Equal("short-63", oifey.Name);
        Assert.False(oifey.HasStandingFrames);
        Assert.Single(data.Sprites, sprite => !sprite.HasStandingFrames);
    }

    [Fact]
    public void GenderChangesTheSpriteOfSomeClasses()
    {
        var data = fixture.MapSprites.Data;

        Assert.NotEqual(
            data.SpriteOf(MasterKnight, Gender.Male, characterId: 0),
            data.SpriteOf(MasterKnight, Gender.Female, characterId: 0));
    }

    [Fact]
    public void CursorHasTwoLooksWithFourCorners()
    {
        var cursor = fixture.MapSprites.Cursor;

        Assert.Equal((16, 32), (cursor.Width, cursor.Height));
        for (var corner = 0; corner < 8; corner++)
        {
            Assert.True(HasPixels(cursor, corner % 2 * 8, corner / 2 * 8, 8), $"Corner {corner} is empty.");
        }

        var pixels = Pixels(cursor).ToList();
        Assert.NotEqual(pixels[..256], pixels[256..]);
    }

    private static IEnumerable<Rgba> Pixels(Image image) =>
        from y in Enumerable.Range(0, image.Height)
        from x in Enumerable.Range(0, image.Width)
        select image[x, y];

    private static bool HasPixels(Image image, int left, int top, int size) =>
        Enumerable.Range(0, size * size).Any(i => image[left + i % size, top + i / size].Alpha != 0);
}
