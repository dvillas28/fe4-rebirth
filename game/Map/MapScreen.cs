using Fe4.Core.Data;
using Godot;

namespace Fe4.Game.Map;

/// <summary>A map that can be explored.</summary>
public partial class MapScreen : Node
{
    public MapCamera Camera => GetNode<MapCamera>("Camera");

    public MapCursor Cursor => GetNode<MapCursor>("View/Cursor");

    public MapUnits Units => GetNode<MapUnits>("View/Units");

    public UnitPanel Panel => GetNode<UnitPanel>("Interface/UnitPanel");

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

        var view = GetNode<MapView>("View");
        view.Show(map, folder);
        Camera.Start(view, map.Width, map.Height);
        Units.Show(chapter, GameData.Load(dataFolder), sprites, spriteFolder);
        Cursor.LoadLook(sprites.Cursor, spriteFolder);
        Cursor.Start(Camera, map.Width, map.Height);
        Panel.Start(Units, Cursor, Camera);
        GD.Print($"Map {name}: {map.Width}x{map.Height} tiles, {chapter.StartingUnits.Length} units.");
    }
}
