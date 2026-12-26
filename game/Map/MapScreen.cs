using Fe4.Core.Data;
using Fe4.Game.Play;
using Godot;

namespace Fe4.Game.Map;

/// <summary>A map with a battle to play.</summary>
public partial class MapScreen : Node
{
    public MapCamera Camera => GetNode<MapCamera>("Camera");

    public MapView View => GetNode<MapView>("View");

    public MapCursor Cursor => GetNode<MapCursor>("View/Cursor");

    public MapUnits Units => GetNode<MapUnits>("View/Units");

    public RangeOverlay Range => GetNode<RangeOverlay>("View/Range");

    public UnitPanel Panel => GetNode<UnitPanel>("Interface/UnitPanel");

    public CanvasLayer Interface => GetNode<CanvasLayer>("Interface");

    public BattleControl Battle => GetNode<BattleControl>("Battle");

    /// <summary>Returns where a tile is on the screen, in the units of the window.</summary>
    public Rect2 PlaceOf(Vector2I tile) =>
        Units.GetGlobalTransformWithCanvas() * new Rect2(tile * MapFrame.TileSize, MapFrame.TileSize, MapFrame.TileSize);

    /// <summary>Needs to be in the tree. Throws an <see cref="IOException"/> or <see cref="InvalidDataException"/> if the files are not usable.</summary>
    /// <param name="dataFolder">Where the extractor left its files.</param>
    /// <param name="name">What the files of the map and the chapter are called.</param>
    public void Open(string dataFolder, string name)
    {
        var folder = Path.Combine(dataFolder, "maps", name);
        var spriteFolder = Path.Combine(dataFolder, "map-sprites");
        var map = MapData.Load(folder);
        var sprites = MapSpriteData.Load(spriteFolder);
        var chapter = ChapterData.Load(Path.Combine(dataFolder, "chapters", $"{name}.json"));
        if ((chapter.MapWidth, chapter.MapHeight) != (map.Width, map.Height))
        {
            throw new InvalidDataException($"The map and the chapter {name} have different sizes.");
        }

        var session = BattleSession.Load(dataFolder, name, chapter, map);
        View.Show(map, folder);
        foreach (var place in session.State.Locations)
        {
            View.ShowBanner(place, session.State);
        }

        Camera.Start(View, map.Width, map.Height);
        Units.Show(session.State, sprites, spriteFolder);
        Cursor.LoadLook(sprites.Cursor, spriteFolder);
        Cursor.Start(Camera, map.Width, map.Height);
        Panel.Start(Units, Cursor, Camera);
        GD.Print($"Map {name}: {map.Width}x{map.Height} tiles, {chapter.StartingUnits.Length} units.");
        Battle.Start(this, session, GameSettings.Load(), dataFolder);
    }
}
