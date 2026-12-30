using Fe4.Core.Data;
using Fe4.Game.Opening;

namespace Fe4.Game.Tests;

public sealed class WorldMapStageTests
{
    private readonly WorldMapStage _stage = new(NarrationExample.Data);
    private int _counter;

    [Fact]
    public void TheMapMovesOnBothSidesAtOnceUntilEachOneGetsThere()
    {
        _stage.Place(100, 100);
        Assert.False(_stage.IsMoving);
        _stage.Scroll(104, 98);

        // It stops for a frame after the first step, as in the captures of the original.
        Assert.Equal([(101, 99), (101, 99), (102, 98), (103, 98), (104, 98), (104, 98)], Each(6, () => _stage.Camera));
        Assert.False(_stage.IsMoving);
    }

    [Fact]
    public void ARegionLightsUpAndGoesBackThroughTheSameLevels()
    {
        _stage.Do(new HighlightCue(MapRegion.Verdane));

        Assert.Equal([0, 0, 1, 1, 2, 2, 3, 3, 3, 3], Each(10, () => _stage.RegionLevel));
        _stage.Do(new EndHighlightCue());
        Assert.Equal([3, 3, 2, 2, 1, 1, 0], Each(7, () => _stage.RegionLevel));
        Assert.Equal(MapRegion.Verdane, _stage.Region);
        Run(1);
        Assert.Null(_stage.Region);
    }

    [Fact]
    public void ThePiecesOfAMarkerAppearOneByOneAndThenItsShadow()
    {
        _stage.Do(new ShowMarker(10, 20, 0, 1));
        var marker = Assert.Single(_stage.Markers);

        Assert.Equal([0, 1, 2, 3, 3, 3], Each(6, () => marker.Seen, every: 7));
        Assert.Equal(new WorldMapShadow("shadow", 100, 50), _stage.Shadow);
        // The last one came in 24: a step without changes, the 16 in which it goes on, one more, and one that only ends.
        Run(64 - _counter);
        Assert.InRange(_stage.ShadowLevels[31], 15, 18);
        Run(92 - _counter);
        Assert.Equal((31, 16, 0), (_stage.ShadowLevels[31], _stage.ShadowLevels[16], _stage.ShadowLevels[0]));
        Run(100 - _counter);
        Assert.Equal(31, _stage.ShadowLevels[31]);
        Run(104 - _counter);
        Assert.InRange(_stage.ShadowLevels[31], 28, 30);
        Run(140 - _counter);
        Assert.All(_stage.ShadowLevels, level => Assert.Equal(0, level));
    }

    [Fact]
    public void TheShadowGoesOnWithoutItsMarkerButOnlyIfItHadStarted()
    {
        _stage.Do(new ShowMarker(0, 0, 0, 1));
        Run(16);
        _stage.Do(new HideMarker(0));
        Run(60);
        Assert.Empty(_stage.Markers);
        Assert.Equal(0, _stage.ShadowLevels[31]);

        _stage.Do(new ShowMarker(0, 0, 0, 1));
        Run(26);
        _stage.Do(new HideMarker(0));
        Run(60);
        Assert.NotEqual(0, _stage.ShadowLevels[31]);
    }

    [Fact]
    public void OnlyOneThingIsLit()
    {
        _stage.Do(new HighlightCue(MapRegion.Verdane));
        // It has no shadow, and still takes the place.
        _stage.Do(new ShowMarker(0, 0, 0, 2));
        Assert.Equal((null, null), (_stage.Region, _stage.Shadow));

        _stage.Do(new ShowMarker(0, 0, 1, 1));
        Assert.NotNull(_stage.Shadow);
        _stage.Do(new HighlightCue(MapRegion.Verdane));
        Assert.Equal((MapRegion.Verdane, null), (_stage.Region, _stage.Shadow));
        _stage.PutOut();
        Assert.Null(_stage.Region);
        Assert.Equal(2, _stage.Markers.Count());
    }

    [Fact]
    public void APortraitComesFromAlmostWhiteAndGoesTheSameWay()
    {
        _stage.Do(new LoadMapPortrait(2, 77));
        Assert.Empty(_stage.Portraits);
        _stage.Do(new FadeInMapPortrait(2, 30, 40));
        var portrait = Assert.Single(_stage.Portraits);
        Assert.Equal((77, 30, 40, 20), (portrait.Id, portrait.X, portrait.Y, portrait.Floor));

        Assert.Equal([20, 20, 20, 20, 10, 10, 10, 10, 0, 0, 0, 0, 0], Each(13, () => portrait.Floor));
        Run(1);
        _stage.Do(new FadeOutMapPortrait(2));
        Assert.Equal([0, 0, 10, 10, 20, 20], Each(6, () => portrait.Floor));
        Run(1);
        Assert.Empty(_stage.Portraits);
    }

    [Fact]
    public void APortraitThatLeavesTooSoonIsAsWhiteAsEitherWaySays()
    {
        _stage.Do(new LoadMapPortrait(0, 77));
        _stage.Do(new FadeInMapPortrait(0, 0, 0));
        Run(6);
        var portrait = Assert.Single(_stage.Portraits);
        _stage.Do(new FadeOutMapPortrait(0));

        // It still gets darker until it is as white as what leaves.
        Assert.Equal([10, 10, 10, 10, 20, 20], Each(6, () => portrait.Floor));
    }

    [Fact]
    public void WhatIsNotOfTheMapIsAnError() => Assert.Throws<NotSupportedException>(() => _stage.Do(new LoadPortrait(1)));

    private void Run(int ticks)
    {
        for (var i = 0; i < ticks; i++)
        {
            _stage.Tick(++_counter);
        }
    }

    private T[] Each<T>(int count, Func<T> value, int every = 1) => [.. Enumerable.Range(0, count).Select(_ =>
    {
        Run(every);
        return value();
    })];
}
