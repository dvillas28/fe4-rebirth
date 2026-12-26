using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;

namespace Fe4.Core.Tests;

public sealed class SceneRouteTests
{
    private const int Plain = 1;
    private const int Wall = 20;

    [Fact]
    public void GoesAroundWhatCannotBeEntered()
    {
        // The wall closes everything but the last row before the edge.
        var route = Route(new Tile(1, 1), new Tile(3, 1), new Tile(2, 1), new Tile(2, 2), new Tile(2, 3));

        Assert.Equal(
            [new(1, 2), new(1, 3), new(1, 4), new(2, 4), new(3, 4), new(3, 3), new(3, 2), new(3, 1)],
            route);
    }

    [Theory]
    [InlineData(0, 2, 2, 2)]
    [InlineData(2, 2, 0, 2)]
    public void ComesFromTheEdgeAndGoesToIt(int fromX, int fromY, int toX, int toY)
    {
        var route = Route(new Tile(fromX, fromY), new Tile(toX, toY));

        Assert.Equal([new(1, 2), new(toX, toY)], route);
    }

    [Fact]
    public void GoesStraightIfThereIsNoWay()
    {
        var route = Route(new Tile(1, 1), new Tile(3, 2), [.. Enumerable.Range(0, 6).Select(y => new Tile(2, y))]);

        Assert.Equal([new(2, 1), new(3, 1), new(3, 2)], route);
    }

    [Fact]
    public void StaysIfItIsThere() => Assert.Empty(Route(new Tile(2, 2), new Tile(2, 2)));

    private static IEnumerable<Tile> Route(Tile from, Tile to, params Tile[] walls)
    {
        var tiles = Enumerable.Range(0, 6).Select(_ => Enumerable.Repeat(Plain, 8).ToArray()).ToArray();
        foreach (var wall in walls)
        {
            tiles[wall.Y][wall.X] = Wall;
        }

        int[] terrains = [.. Enumerable.Range(0, MapData.TileCount).Select(tile => tile % TerrainData.TerrainCount)];
        var map = BattleMap.From(new MapData(
            8, 6, tiles, [.. Enumerable.Range(0, 6).Select(_ => new int[8])], terrains, new TileAnimation(1, 1, [])));
        return SceneRoute.Between(map, TestData.Terrain, TestData.Class().MovementType, from, to);
    }
}
