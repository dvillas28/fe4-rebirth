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

    /// <summary>Throws an <see cref="IOException"/> or <see cref="InvalidDataException"/> if the files are not usable.</summary>
    public void Show(MapData map, string folder)
    {
        var animation = map.Animation;
        var still = LoadPicture(folder, "tiles.png", TilesPerRow, MapData.TileCount / TilesPerRow);
        var animated = LoadPicture(folder, "animated-tiles.png", animation.FrameCount, animation.Tiles.Length);

        var tiles = new TileSet { TileSize = new Vector2I(MapFrame.TileSize, MapFrame.TileSize) };
        tiles.AddSource(StillSource(still), StillTiles);
        tiles.AddSource(AnimatedSource(animated, animation), AnimatedTiles);
        TileSet = tiles;
        TextureFilter = TextureFilterEnum.Nearest;

        var animatedRows = animation.Tiles.Index().ToDictionary(entry => entry.Item, entry => entry.Index);
        Clear();
        for (var y = 0; y < map.Height; y++)
        {
            for (var x = 0; x < map.Width; x++)
            {
                var tile = map.Tiles[y][x];
                if (animatedRows.TryGetValue(tile, out var row))
                {
                    SetCell(new Vector2I(x, y), AnimatedTiles, new Vector2I(0, row));
                }
                else
                {
                    SetCell(new Vector2I(x, y), StillTiles, new Vector2I(tile % TilesPerRow, tile / TilesPerRow));
                }
            }
        }
    }

    private static ImageTexture? LoadPicture(string folder, string file, int columns, int rows)
    {
        // A map may have no animated tiles.
        if (rows == 0)
        {
            return null;
        }

        var path = Path.Combine(folder, file);
        var picture = new Image();
        if (picture.LoadPngFromBuffer(File.ReadAllBytes(path)) != Error.Ok)
        {
            throw new InvalidDataException($"{path} is not a valid picture.");
        }

        var size = new Vector2I(columns, rows) * MapFrame.TileSize;
        if (picture.GetSize() != size)
        {
            throw new InvalidDataException($"{path} measures {picture.GetSize()} instead of {size}.");
        }

        return ImageTexture.CreateFromImage(picture);
    }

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
