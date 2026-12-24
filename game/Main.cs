using Fe4.Game.Map;
using Godot;

namespace Fe4.Game;

/// <summary>Opens the prologue's map, or says why it cannot.</summary>
public partial class Main : Control
{
    // Only valid when run from the repository. Exported builds will need a user folder.
    private const string DataFolder = "res://../extracted";

    public override void _Ready()
    {
        var map = GD.Load<PackedScene>("res://Map/Map.tscn").Instantiate<MapScreen>();
        AddChild(map);
        try
        {
            map.Open(Path.Combine(ProjectSettings.GlobalizePath(DataFolder), "maps", "prologue"));
        }
        catch (Exception error) when (error is IOException or InvalidDataException)
        {
            map.Free();
            GetNode<Label>("Status").Text =
                $"The game's data is missing or damaged.\n{error.Message}\n\nRun the extractor, as the README explains.";
            GD.PushError(error.Message);
        }
    }
}
