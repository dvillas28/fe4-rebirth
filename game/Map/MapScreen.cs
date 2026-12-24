using Fe4.Core.Data;
using Godot;

namespace Fe4.Game.Map;

/// <summary>A map that can be explored.</summary>
public partial class MapScreen : Node
{
    public MapCamera Camera => GetNode<MapCamera>("Camera");

    public MapCursor Cursor => GetNode<MapCursor>("View/Cursor");

    /// <summary>Needs to be in the tree. Throws an <see cref="IOException"/> or <see cref="InvalidDataException"/> if the files are not usable.</summary>
    public void Open(string folder)
    {
        var map = MapData.Load(folder);
        var view = GetNode<MapView>("View");
        view.Show(map, folder);
        Camera.Start(view, map.Width, map.Height);
        Cursor.Start(Camera, map.Width, map.Height);
        GD.Print($"Map {Path.GetFileName(folder)}: {map.Width}x{map.Height} tiles.");
    }
}
