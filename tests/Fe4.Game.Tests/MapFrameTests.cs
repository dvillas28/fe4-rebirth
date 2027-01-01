using Fe4.Game.Map;

namespace Fe4.Game.Tests;

public class MapFrameTests
{
    private const int MapWidth = 64 * 16;
    private const int MapHeight = 32 * 16;

    public static TheoryData<int, int> Screens => new()
    {
        { 1280, 720 },
        { 1920, 1080 },
        { 2560, 1080 },
        { 3440, 1440 },
        { 3840, 2160 },
        { 1920, 1020 },
        { 2080, 1080 },
        { 1024, 768 },
        { 1366, 768 },
        { 1080, 1920 },
        { 200, 100 },
    };

    [Theory]
    [InlineData(1280, 720, 3, 240)]
    [InlineData(1920, 1080, 5, 216)]
    [InlineData(2560, 1080, 5, 216)]
    public void StartsAboutAsCloseAsTheOriginal(int width, int height, int zoom, double visibleHeight)
    {
        var frame = Frame(width, height);

        Assert.Equal(zoom, frame.Zoom);
        Assert.Equal(visibleHeight, frame.Height);
    }

    [Theory]
    [MemberData(nameof(Screens))]
    public void BarsAreEqualAndAtMostOneTileWide(int width, int height)
    {
        var frame = Frame(width, height);
        foreach (var steps in new[] { 0, -100, 1, 100 })
        {
            frame.ZoomBy(steps, width, 0);
            foreach (var (x, y) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
            {
                frame.Pan(x * 1e6, y * 1e6);

                AssertPlace(x, frame.Left, frame.Width, MapWidth, frame.Zoom);
                AssertPlace(y, frame.Top, frame.Height, MapHeight, frame.Zoom);
            }
        }

        static void AssertPlace(int direction, double start, double length, double mapLength, int zoom)
        {
            if (length <= mapLength)
            {
                Assert.Equal(direction < 0 ? 0 : mapLength - length, start, 6);
                return;
            }

            // With an odd number of screen pixels, one side has one more.
            var (before, after) = (-start * zoom, (start + length - mapLength) * zoom);
            Assert.InRange(Math.Abs(before - after), 0, 1 + 1e-6);
            Assert.InRange(Math.Max(before, after), 0, 16 * zoom);
        }
    }

    [Theory]
    [InlineData(1920, 1020, 2, 0)]
    [InlineData(1920, 1080, 2, 28)]
    [InlineData(3840, 2160, 4, 56)]
    // One tile, and one pixel more.
    [InlineData(1920, 1088, 2, 32)]
    [InlineData(1920, 1089, 3, 0)]
    // These leave more than a tile at a smaller zoom.
    [InlineData(2560, 1440, 3, 0)]
    [InlineData(2560, 1080, 3, 0)]
    public void FarthestZoomLeavesNarrowBars(int width, int height, int zoom, int bar)
    {
        var frame = Frame(width, height);

        frame.ZoomBy(-100, 0, 0);

        Assert.Equal(zoom, frame.Zoom);
        Assert.Equal(bar, Math.Max(-frame.Top * zoom, 0), 6);
        Assert.True(frame.Left >= 0);
    }

    [Fact]
    public void FullScreenKeepsTheZoomOfAMaximizedWindow()
    {
        var frame = Frame(1920, 1020);
        frame.ZoomBy(-100, 0, 0);
        frame.CenterOn(500, 250);

        frame.Resize(1920, 1080);

        Assert.Equal((2, -14, 500), (frame.Zoom, frame.Top, frame.Center.X));
        frame.Resize(1920, 1020);
        Assert.Equal((2, 500), (frame.Zoom, frame.Center.X));
    }

    [Fact]
    public void BarsAreNotOnTheMap()
    {
        var frame = Frame(1920, 1080);
        frame.ZoomBy(-100, 0, 0);

        Assert.False(frame.IsOnMap(900, 27.9));
        Assert.True(frame.IsOnMap(900, 28));
        Assert.True(frame.IsOnMap(900, 1051.9));
        Assert.False(frame.IsOnMap(900, 1052));
        // The cursor stays on the map.
        Assert.Equal(0, frame.TileAt(900, 0).Y);
        Assert.Equal(1, frame.TileAt(900, 28 + 32).Y);
        Assert.Equal(31, frame.TileAt(900, 1079).Y);
        Assert.Equal(0, frame.NearestVisible(20, 0).Y);
        Assert.Equal(31, frame.NearestVisible(20, 31).Y);
    }

    [Fact]
    public void BarsCanAlsoBeAtTheSides()
    {
        var frame = Frame(2080, 1080);
        frame.ZoomBy(-100, 0, 0);

        Assert.Equal((2, -8, -14), (frame.Zoom, frame.Left, frame.Top));
        Assert.False(frame.IsOnMap(15.9, 500));
        Assert.True(frame.IsOnMap(16, 500));
        Assert.True(frame.IsOnMap(2063.9, 500));
        Assert.False(frame.IsOnMap(2064, 500));
    }

    [Fact]
    public void MapWithBarsMovesOnlyTheOtherWay()
    {
        var frame = Frame(1920, 1080);
        frame.ZoomBy(-100, 0, 0);

        frame.Follow(0, 0);
        Assert.Equal((0, -14), (frame.Left, frame.Top));
        frame.Follow(63 * 16, 31 * 16);
        Assert.Equal((MapWidth - 960, -14), (frame.Left, frame.Top));
        frame.CenterOn(480, 0);
        Assert.Equal((0, -14), (frame.Left, frame.Top));
    }

    [Theory]
    [MemberData(nameof(Screens))]
    public void ResizingKeepsTheZoomInItsLimits(int width, int height)
    {
        var frame = Frame(1280, 720);
        frame.Pan(1e6, 1e6);

        frame.Resize(width, height);

        Assert.InRange(frame.Zoom, frame.MinZoom, frame.MaxZoom);
    }

    [Fact]
    public void LosingTheBottomKeepsTheRestInPlace()
    {
        var frame = Frame(1280, 720);
        frame.CenterOn(500, 250);
        var (left, top, zoom) = (frame.Left, frame.Top, frame.Zoom);

        frame.Resize(1280, 682, keepsTop: true);

        Assert.Equal((left, top, zoom), (frame.Left, frame.Top, frame.Zoom));
        frame.Resize(1280, 720, keepsTop: true);
        Assert.Equal((left, top, zoom), (frame.Left, frame.Top, frame.Zoom));

        // At the end of the map, what comes back has to be of the map too.
        frame.Resize(1280, 682, keepsTop: true);
        frame.Pan(0, 1e6);
        Assert.Equal(512, frame.Top + frame.Height, 6);
        frame.Resize(1280, 720, keepsTop: true);
        Assert.Equal(512, frame.Top + frame.Height, 6);
    }

    [Fact]
    public void TheBottomGivesTheZoomBack()
    {
        var frame = Frame(1920, 1080);
        frame.ZoomBy(100, 0, 0);
        frame.CenterOn(700, 250);
        var (left, top) = (frame.Left, frame.Top);
        Assert.Equal(8, frame.Zoom);

        frame.Resize(1920, 1023, keepsTop: true);
        Assert.Equal(7, frame.Zoom);
        frame.Resize(1920, 1080, keepsTop: true);
        Assert.Equal((8, left, top), (frame.Zoom, frame.Left, frame.Top));

        // Not if the player has gone somewhere else meanwhile.
        frame.Resize(1920, 1023, keepsTop: true);
        frame.Pan(-50, 0);
        var moved = frame.Left;
        frame.Resize(1920, 1080, keepsTop: true);
        Assert.Equal((7, moved), (frame.Zoom, frame.Left));
    }

    [Fact]
    public void ResizingKeepsTheCenter()
    {
        var frame = Frame(1280, 720);
        var center = (frame.Left + frame.Width / 2, frame.Top + frame.Height / 2);

        frame.Resize(1920, 1080);

        Assert.Equal(center, (frame.Left + frame.Width / 2, frame.Top + frame.Height / 2));
    }

    [Fact]
    public void MinimizedWindowIsAccepted() => Frame(1280, 720).Resize(0, 0);

    [Theory]
    [InlineData(500, 260, 500, 260)]
    [InlineData(0, 0, 213.33, 120)]
    [InlineData(5000, 5000, 810.67, 392)]
    public void CanBeCenteredButNotOutsideTheMap(double x, double y, double centerX, double centerY)
    {
        var frame = new MapFrame(64, 32, 1280, 720);

        frame.CenterOn(x, y);

        Assert.Equal((centerX, centerY), (Math.Round(frame.Center.X, 2), Math.Round(frame.Center.Y, 2)));
    }

    [Fact]
    public void ZoomingKeepsWhatIsUnderTheMouse()
    {
        var frame = Frame(1920, 1080);
        var before = PointAt(frame, 700, 400);

        frame.ZoomBy(1, 700, 400);

        Assert.Equal(6, frame.Zoom);
        Assert.Equal(before.X, PointAt(frame, 700, 400).X, 0.5 / frame.Zoom);
        Assert.Equal(before.Y, PointAt(frame, 700, 400).Y, 0.5 / frame.Zoom);
    }

    [Fact]
    public void ZoomStaysBetweenItsLimits()
    {
        var frame = Frame(1920, 1080);

        frame.ZoomBy(-100, 0, 0);
        Assert.Equal(2, frame.Zoom);
        frame.ZoomBy(100, 0, 0);
        Assert.Equal(8, frame.Zoom);
    }

    [Fact]
    public void PositionFallsOnAWholeScreenPixel()
    {
        var frame = Frame(1920, 1080);

        frame.Pan(0.123, 7.77);

        Assert.Equal(Math.Round(frame.Left * frame.Zoom), frame.Left * frame.Zoom, 6);
        Assert.Equal(Math.Round(frame.Top * frame.Zoom), frame.Top * frame.Zoom, 6);
    }

    [Fact]
    public void FollowedTileStaysThreeTilesFromTheSide()
    {
        var frame = Frame(1920, 1080);
        frame.Pan(-1e6, -1e6);

        // The screen shows 24 tiles: 0 to 23. Tile 20 leaves three after it.
        frame.Follow(20 * 16, 0);
        Assert.Equal(0, frame.Left);
        frame.Follow(21 * 16, 0);
        Assert.Equal(16, frame.Left);
        frame.Follow(4 * 16, 0);
        Assert.Equal(16, frame.Left);
        frame.Follow(3 * 16, 0);
        Assert.Equal(0, frame.Left);
        frame.Follow(63 * 16, 31 * 16);
        Assert.Equal((MapWidth - 384, MapHeight - 216), (frame.Left, frame.Top));
    }

    [Fact]
    public void AnyTileCanBeFollowedOnAnySmallScreen()
    {
        for (var size = 1; size < 200; size++)
        {
            var frame = Frame(size, size);
            for (var position = 0.0; position <= 31 * 16; position += 0.37)
            {
                frame.Follow(position, position);
            }
        }
    }

    [Theory]
    [InlineData(0, 0, 0, 0)]
    [InlineData(79, 79, 0, 0)]
    [InlineData(80, 79, 1, 0)]
    [InlineData(1919, 1079, 23, 13)]
    [InlineData(-50, 1e6, 0, 31)]
    public void PointIsTurnedIntoATile(double x, double y, int tileX, int tileY)
    {
        var frame = Frame(1920, 1080);
        frame.Pan(-1e6, -1e6);

        Assert.Equal((tileX, tileY), frame.TileAt(x, y));
    }

    [Fact]
    public void HiddenTileIsReplacedByTheNearestVisible()
    {
        var frame = Frame(1920, 1080);
        frame.Pan(-1e6, -1e6);
        frame.Pan(8, 0);

        Assert.Equal((1, 5), frame.NearestVisible(0, 5));
        Assert.Equal((23, 12), frame.NearestVisible(40, 31));
    }

    [Fact]
    public void LeftHalfOfTheScreenMovesWithTheMap()
    {
        var frame = Frame(1920, 1080);

        // The screen shows 24 tiles.
        frame.Pan(-1e6, 0);
        Assert.True(frame.IsOnLeft(11));
        Assert.False(frame.IsOnLeft(12));
        frame.Pan(10 * 16, 0);
        Assert.True(frame.IsOnLeft(21));
        Assert.False(frame.IsOnLeft(22));
    }

    private static MapFrame Frame(int width, int height) => new(64, 32, width, height);

    private static (double X, double Y) PointAt(MapFrame frame, double x, double y) =>
        (frame.Left + x / frame.Zoom, frame.Top + y / frame.Zoom);
}
