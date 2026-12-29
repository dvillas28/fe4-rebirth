using Fe4.Core.Battle;
using Fe4.Core.Data;
using Godot;

namespace Fe4.Game.Map;

/// <summary>Draws a map from its extracted files. It knows nothing of the camera or the controls.</summary>
public partial class MapView : TileMapLayer
{
    private const int TilesPerRow = 32;
    private const int StillTiles = 0;
    private const int AnimatedTiles = 1;
    private const float TicksPerSecond = 60;

    /// <summary>The place in the animation of each tile that moves.</summary>
    private Dictionary<int, int> _animatedRows = [];

    /// <summary>Throws an <see cref="IOException"/> or <see cref="InvalidDataException"/> if the files are not usable.</summary>
    /// <remarks>
    /// Godot leaves work on each source for the end of the frame. If the map closes before, only C# still has the source, and its
    /// collector would free it in another thread, maybe while Godot uses it. So C# lets go of all of them here, and only the map keeps them.
    /// </remarks>
    public void Show(MapData map, string folder)
    {
        var animation = map.Animation;
        using var still = LoadStill(folder);
        using var animated = LoadAnimated(folder, animation);

        using var tiles = new TileSet { TileSize = new Vector2I(MapFrame.TileSize, MapFrame.TileSize) };
        using var stillSource = StillSource(still);
        using var animatedSource = AnimatedSource(animated, animation);
        tiles.AddSource(stillSource, StillTiles);
        tiles.AddSource(animatedSource, AnimatedTiles);
        TileSet = tiles;
        TextureFilter = TextureFilterEnum.Nearest;

        _animatedRows = animation.Tiles.Index().ToDictionary(entry => entry.Item, entry => entry.Index);
        Clear();
        for (var y = 0; y < map.Height; y++)
        {
            for (var x = 0; x < map.Width; x++)
            {
                Put(x, y, map.Tiles[y][x]);
            }
        }
    }

    /// <summary>Replaces some tiles.</summary>
    public void Change(TileChange change)
    {
        foreach (var (x, y, number) in change.Changed)
        {
            Put(x, y, number);
        }
    }

    /// <summary>Puts the tiles that a battle has changed until now.</summary>
    public void ShowChanges(BattleMap battle)
    {
        foreach (var (place, number) in battle.ReplacedTiles)
        {
            Put(place.X, place.Y, number);
        }
    }

    /// <summary>Puts the banner of who has a castle.</summary>
    public void ShowBanner(LocationData castle, BattleState battle)
    {
        if (battle.BannerOf(castle) is { } tile)
        {
            Put(castle.Banner!.X, castle.Banner.Y, tile);
        }
    }

    private void Put(int x, int y, int tile)
    {
        if (_animatedRows.TryGetValue(tile, out var row))
        {
            SetCell(new Vector2I(x, y), AnimatedTiles, new Vector2I(0, row));
        }
        else
        {
            SetCell(new Vector2I(x, y), StillTiles, new Vector2I(tile % TilesPerRow, tile / TilesPerRow));
        }
    }

    /// <summary>Throws an <see cref="IOException"/> or <see cref="InvalidDataException"/> if the pictures of a map are not usable.</summary>
    public static void CheckPictures(MapData map, string folder)
    {
        using var still = LoadStill(folder);
        using var animated = LoadAnimated(folder, map.Animation);
    }

    private static ImageTexture? LoadStill(string folder) => LoadPicture(folder, "tiles.png", TilesPerRow, MapData.TileCount / TilesPerRow);

    private static ImageTexture? LoadAnimated(string folder, TileAnimation animation) =>
        LoadPicture(folder, "animated-tiles.png", animation.FrameCount, animation.Tiles.Length);

    /// <summary>A map may have no animated tiles, and then there is no picture.</summary>
    private static ImageTexture? LoadPicture(string folder, string file, int columns, int rows) =>
        rows == 0 ? null : PictureFile.Load(Path.Combine(folder, file), new Vector2I(columns, rows) * MapFrame.TileSize);

    private static TileSetAtlasSource StillSource(ImageTexture? picture)
    {
        var source = Source(picture);
        for (var tile = 0; tile < MapData.TileCount; tile++)
        {
            source.CreateTile(new Vector2I(tile % TilesPerRow, tile / TilesPerRow));
        }

        return source;
    }

    private static TileSetAtlasSource AnimatedSource(ImageTexture? picture, TileAnimation animation)
    {
        var source = Source(picture);
        for (var row = 0; row < animation.Tiles.Length; row++)
        {
            var tile = new Vector2I(0, row);
            source.CreateTile(tile);
            source.SetTileAnimationFramesCount(tile, animation.FrameCount);
            // Each frame lasts one second, so the speed is in frames per second.
            source.SetTileAnimationSpeed(tile, TicksPerSecond / animation.TicksPerFrame);
        }

        return source;
    }

    private static TileSetAtlasSource Source(ImageTexture? picture) => new()
    {
        Texture = picture,
        TextureRegionSize = new Vector2I(MapFrame.TileSize, MapFrame.TileSize),
    };
}
