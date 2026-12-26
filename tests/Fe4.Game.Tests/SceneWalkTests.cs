using Fe4.Core.Data;
using Fe4.Game.Play;

namespace Fe4.Game.Tests;

public sealed class SceneWalkTests
{
    [Theory]
    [InlineData(1, 128)]
    [InlineData(2, 64)]
    [InlineData(3, 32)]
    [InlineData(4, 16)]
    [InlineData(5, 8)]
    public void EachSpeedIsTwiceTheOneBefore(int speed, int ticks)
    {
        var walk = SceneWalk.OfSprite(2, 3, [new(WalkAction.Right, 1)], speed);

        for (var tick = 1; tick <= ticks; tick++)
        {
            Assert.False(walk.IsOver);
            walk.Tick();
            Assert.Equal((32 + 16.0 * tick / ticks, 48), (walk.X, walk.Y));
        }

        Assert.Equal((true, 1), (walk.IsOver, walk.Facing));
    }

    [Fact]
    public void TheCameraGoesInPixelsAndDiagonally()
    {
        var walk = SceneWalk.OfCamera(100, 200, [new(WalkAction.UpRight, 1), new(WalkAction.Left, 1)], 3);

        walk.Tick();
        Assert.Equal((103, 197), (walk.X, walk.Y));
        walk.Hurry();
        Assert.Equal((100, 184), (walk.X, walk.Y));
        Assert.True(walk.IsOver);
    }

    [Fact]
    public void ItWaitsAndChangesItsSpeed()
    {
        var walk = SceneWalk.OfSprite(0, 0, [new(WalkAction.Pause, 5), new(WalkAction.ChangeSpeed, 5), new(WalkAction.Down, 1)], 4);

        for (var tick = 0; tick < 5; tick++)
        {
            walk.Tick();
            Assert.Equal(0, walk.Y);
        }

        for (var tick = 1; tick <= 8; tick++)
        {
            Assert.False(walk.IsOver);
            walk.Tick();
            Assert.Equal(2 * tick, walk.Y);
        }

        Assert.True(walk.IsOver);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EachStopNeedsItsOwnWord(bool isHurried)
    {
        var walk = SceneWalk.OfSprite(
            0, 0, [new(WalkAction.FaceUp), new(WalkAction.Stop), new(WalkAction.Stop), new(WalkAction.Left, 1)], 4);

        for (var stop = 0; stop < 2; stop++)
        {
            Go();
            Assert.Equal((true, false, true), (walk.IsStopped, walk.IsOver, walk.IsStill));
            Assert.Equal((0, 2), (walk.X, walk.Facing));
            walk.Resume();
        }

        Go();
        Assert.Equal((true, -16), (walk.IsOver, walk.X));

        void Go()
        {
            if (isHurried)
            {
                walk.Hurry();
            }

            for (var tick = 0; tick < 100; tick++)
            {
                walk.Tick();
            }
        }
    }

    [Fact]
    public void ItGoesThroughTiles()
    {
        var moves = SceneWalk.Through(1, 1, [(2, 1), (2, 2), (1, 2), (1, 1)]);

        Assert.Equal([WalkAction.Right, WalkAction.Down, WalkAction.Left, WalkAction.Up], moves.Select(move => move.Action));
    }

    [Fact]
    public void WithNowhereToGoItIsOver()
    {
        var walk = SceneWalk.OfSprite(4, 5, [], 4);
        walk.Tick();

        Assert.Equal((true, 64, 80), (walk.IsOver, walk.X, walk.Y));
    }
}
