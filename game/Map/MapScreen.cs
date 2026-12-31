using Fe4.Core.Data;
using Fe4.Core.Saves;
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

    public DangerOverlay Danger => GetNode<DangerOverlay>("View/Danger");

    /// <summary>The same, but only of the marked enemies.</summary>
    public DangerOverlay MarkedDanger => GetNode<DangerOverlay>("View/MarkedDanger");

    public MarkedEnemies Marked => GetNode<MarkedEnemies>("View/Marked");

    public TalkMarks Talks => GetNode<TalkMarks>("View/Talks");

    public UnitPanel Panel => GetNode<UnitPanel>("Interface/UnitPanel");

    public TerrainPanel Terrain => GetNode<TerrainPanel>("Interface/TerrainPanel");

    /// <summary>What each button does now, if the player wants to see it.</summary>
    public ControlStrip Strip => GetNode<ControlStrip>("Interface/Strip");

    public CanvasLayer Interface => GetNode<CanvasLayer>("Interface");

    public BattleControl Battle => GetNode<BattleControl>("Battle");

    /// <summary>The player wants to go back to the title.</summary>
    public event Action? Left;

    public void Leave() => Left?.Invoke();

    /// <summary>Returns where a tile is on the screen, in the units of the window.</summary>
    public Rect2 PlaceOf(Vector2I tile) =>
        Units.GetGlobalTransformWithCanvas() * new Rect2(tile * MapFrame.TileSize, MapFrame.TileSize, MapFrame.TileSize);

    /// <summary>
    /// Returns the place on the screen of a unit on a tile, with the head of a rider, which goes over the tile above, and the corners
    /// of the cursor around it.
    /// </summary>
    public Rect2 BodyOf(Vector2I tile)
    {
        var place = PlaceOf(tile);
        return place.Grow(place.Size.X / 4);
    }

    /// <summary>
    /// Reads what a battle needs, but only the pictures of its map and of the sheets of its units. Throws an <see cref="IOException"/> or <see cref="InvalidDataException"/> if it
    /// is not usable.
    /// </summary>
    /// <param name="dataFolder">Where the extractor left its files.</param>
    /// <param name="name">What the files of the map and the chapter are called.</param>
    public static void CheckFiles(string dataFolder, string name)
    {
        var (_, map, _) = Load(dataFolder, name, null);
        MapView.CheckPictures(map, Path.Combine(dataFolder, "maps", name));
        UnitPortrait.CheckPictures(UnitPortrait.FolderOf(dataFolder));
    }

    /// <summary>Needs to be in the tree. Throws an <see cref="IOException"/> or <see cref="InvalidDataException"/> if the files are not usable.</summary>
    /// <param name="dataFolder">Where the extractor left its files.</param>
    /// <param name="name">What the files of the map and the chapter are called.</param>
    /// <param name="saved">What to go on with, or null to start the chapter.</param>
    /// <param name="isWaiting">Whether something covers it for now, so nothing happens until <see cref="Begin"/>.</param>
    public void Open(string dataFolder, string name, SavedGame? saved = null, bool isWaiting = false)
    {
        var (session, map, sprites) = Load(dataFolder, name, saved);
        var folder = Path.Combine(dataFolder, "maps", name);
        var spriteFolder = SpriteFolderOf(dataFolder);
        View.Show(map, folder);
        View.ShowChanges(session.State.Map);
        foreach (var place in session.State.Locations)
        {
            View.ShowBanner(place, session.State);
        }

        Camera.Taken = () => Strip.PixelHeight;
        Camera.Start(View, map.Width, map.Height);
        GetNode<MapBars>("View/Bars").Start(map.Width, map.Height);
        Units.Show(session.State, sprites, spriteFolder);
        Cursor.LoadLook(sprites.Cursor, spriteFolder);
        Cursor.Start(Camera, map.Width, map.Height);
        Marked.Start(Units, Talks, map.Width, map.Height);
        Talks.Start(Units, map.Width, map.Height);
        var settings = GameSettings.Load();
        Panel.Start(Units, Cursor, Camera, session.SideOf);
        Terrain.Start(session, settings, Cursor, Camera);
        GD.Print($"Map {name}: {map.Width}x{map.Height} tiles, {session.State.AllUnits.Count()} units, turn {session.State.Turn}.");
        Battle.Start(this, session, settings, dataFolder);
        Strip.Start(this, settings);
        if (isWaiting)
        {
            ProcessMode = ProcessModeEnum.Disabled;
        }
        else
        {
            Battle.Begin();
        }
    }

    /// <summary>The map is seen now, if it was waiting.</summary>
    public void Begin()
    {
        ProcessMode = ProcessModeEnum.Inherit;
        Battle.Begin();
    }

    private static string SpriteFolderOf(string dataFolder) => Path.Combine(dataFolder, "map-sprites");

    private static (BattleSession Session, MapData Map, MapSpriteData Sprites) Load(string dataFolder, string name, SavedGame? saved)
    {
        var map = MapData.Load(Path.Combine(dataFolder, "maps", name));
        var sprites = MapSpriteData.Load(SpriteFolderOf(dataFolder));
        var chapter = ChapterData.Load(Path.Combine(dataFolder, "chapters", $"{name}.json"));
        if ((chapter.MapWidth, chapter.MapHeight) != (map.Width, map.Height))
        {
            throw new InvalidDataException($"The map and the chapter {name} have different sizes.");
        }

        return (BattleSession.Load(dataFolder, name, chapter, map, saved), map, sprites);
    }
}
