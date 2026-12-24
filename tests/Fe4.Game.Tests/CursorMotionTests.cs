using Fe4.Game.Map;

namespace Fe4.Game.Tests;

public class CursorMotionTests
{
    private const double Tick = 1.0 / 60;

    private readonly CursorMotion _cursor = new(64, 32);

    [Theory]
    [InlineData(false, 4)]
    [InlineData(true, 2)]
    public void TileTakesAsLongAsInTheOriginal(bool isFast, int ticks)
    {
        Advance(ticks - 1, 1, 0, isFast);
        Assert.True(_cursor.IsMoving);

        Advance(1, 1, 0, isFast);
        Assert.Equal((16, 0), (_cursor.X, _cursor.Y));
    }

    [Fact]
    public void ShortPressMovesOneTile()
    {
        Advance(1, 1, 0);
        Advance(30, 0, 0);

        Assert.Equal((1, 0), _cursor.Tile);
        Assert.False(_cursor.IsMoving);
    }

    [Fact]
    public void HoldingMovesOnAfterTheDelay()
    {
        Advance(10, 1, 0);
        Assert.Equal((1, 0), _cursor.Tile);

        // Then a tile every four ticks, without stopping.
        Advance(12, 1, 0);
        Assert.InRange(_cursor.Tile.X, 4, 5);
    }

    [Fact]
    public void HoldingTheFastButtonDoesNotWait()
    {
        Advance(10, 1, 0, isFast: true);

        Assert.Equal(5 * 16, _cursor.X, 6);
    }

    [Fact]
    public void PressingAgainDoesNotWait()
    {
        Advance(5, 1, 0);
        Advance(1, 0, 0);
        Advance(4, 1, 0);

        Assert.Equal((2, 0), _cursor.Tile);
    }

    [Fact]
    public void ReleasingOneSideOfADiagonalIsNotANewPress()
    {
        Advance(5, 1, 1);
        Assert.Equal((1, 1), _cursor.Tile);

        Advance(1, 1, 0);
        Assert.Equal((1, 1), _cursor.Tile);
    }

    [Fact]
    public void CursorStaysOnTheMap()
    {
        Advance(60, -1, -1);
        Assert.Equal((0, 0), _cursor.Tile);

        Advance(600, 1, 1, isFast: true);
        Assert.Equal((63, 31), _cursor.Tile);

        _cursor.Place(-4, 99);
        Assert.Equal((0, 31), _cursor.Tile);
    }

    [Fact]
    public void SpeedDoesNotDependOnTheFrameRate()
    {
        for (var i = 0; i < 24; i++)
        {
            _cursor.Advance(Tick / 2, 1, 0, isFast: true);
        }

        Assert.Equal(6 * 16, _cursor.X, 6);
    }

    private void Advance(int ticks, int x, int y, bool isFast = false)
    {
        for (var i = 0; i < ticks; i++)
        {
            _cursor.Advance(Tick, x, y, isFast);
        }
    }
}
