using Fe4.Game.Menus;
using Godot;

namespace Fe4.Game;

/// <summary>Opens the title, or says why it cannot.</summary>
public partial class Main : Control
{
    // Only valid when run from the repository. Exported builds will need a user folder.
    private const string DataFolder = "res://../extracted";

    public override void _Ready()
    {
        var screens = new GameScreens();
        screens.TitleFailed += error => Fail(screens, error);
        AddChild(screens);
        try
        {
            screens.Open(ProjectSettings.GlobalizePath(DataFolder));
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Fail(screens, error);
        }
    }

    private void Fail(GameScreens screens, Exception error)
    {
        // The battle in it may be what is asking to leave, so it cannot go yet.
        screens.QueueFree();
        GetNode<Label>("Status").Text =
            $"The game's data is missing or damaged.\n{error.Message}\n\nRun the extractor, as the README explains.";
        GD.PushError(error.Message);
    }

    /// <summary>
    /// Godot sometimes crashes on closing if it meets textures or other resources that C# stopped using but
    /// has not collected, so this collects them first.
    /// </summary>
    public override void _ExitTree()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
    }
}
