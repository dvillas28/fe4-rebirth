using Fe4.Extractor;
using Fe4.Game.Menus;
using Godot;

namespace Fe4.Game;

/// <summary>Opens the title, or says why it cannot.</summary>
public partial class Main : Control
{
    private DataInstallation _data = null!;

    public override void _Ready()
    {
        _data = new DataInstallation(ProjectSettings.GlobalizePath("user://data"));
        try
        {
            var folder = OS.HasFeature("editor") ? ProjectSettings.GlobalizePath("res://../extracted") : _data.Current();
            if (folder is null)
            {
                Setup("");
                return;
            }

            Open(folder);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Setup($"Check access to the user folder and retry. {error.Message}");
        }
    }

    private void Setup(string message)
    {
        var center = new CenterContainer();
        AddChild(center);
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var setup = new RomSetup();
        center.AddChild(setup);
        setup.Configure(_data, message, Open);
    }

    private void Open(string folder)
    {
        var screens = new GameScreens();
        screens.TitleFailed += error => Fail(screens, error);
        AddChild(screens);
        try
        {
            screens.Open(folder);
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
        if (!OS.HasFeature("editor"))
        {
            GD.PrintErr(error.Message);
            Setup("Game data could not be opened. Choose your ROMs to extract it again.");
            return;
        }

        GetNode<Label>("Status").Text =
            $"The game's data is missing or damaged.\n{error.Message}\n\nRun the extractor, as the README explains.";
        GD.PushError(error.Message);
    }

    /// <summary>
    /// Godot sometimes crashes on closing if it meets textures or other resources that C# stopped using but
    /// has not collected, so this collects them first. By now every sound has stopped.
    /// </summary>
    public override void _ExitTree()
    {
        GameAudio.WaitForMixer();
        GC.Collect();
        GC.WaitForPendingFinalizers();
    }
}
