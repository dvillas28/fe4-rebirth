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
    public void NothingOutsideTheMapIsEverShown(int width, int height)
    {
        var frame = Frame(width, height);
        foreach (var steps in new[] { 0, -100, 100, -1 })
        {
            frame.ZoomBy(steps, width, 0);
            foreach (var (x, y) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
            {
                frame.Pan(x * 1e6, y * 1e6);

                Assert.Equal(x < 0 ? 0 : MapWidth - frame.Width, frame.Left, 6);
                Assert.Equal(y < 0 ? 0 : MapHeight - frame.Height, frame.Top, 6);
                Assert.True(frame.Width <= MapWidth && frame.Height <= MapHeight);
            }
        }
    }

    [Theory]
    [MemberData(nameof(Screens))]
    public void ResizingKeepsTheMapOnScreen(int width, int height)
    {
        var frame = Frame(1280, 720);
        frame.Pan(1e6, 1e6);

        frame.Resize(width, height);

        Assert.InRange(frame.Left, 0, MapWidth - frame.Width + 1e-6);
        Assert.InRange(frame.Top, 0, MapHeight - frame.Height + 1e-6);
        Assert.InRange(frame.Zoom, frame.MinZoom, frame.MaxZoom);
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
        Assert.Equal(3, frame.Zoom);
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
