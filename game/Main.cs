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
        AddChild(screens);
        try
        {
            screens.Open(folder);
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            screens.Free();
            if (OS.HasFeature("editor"))
            {
                GD.PushError(error.Message);
                GetNode<Label>("Status").Text =
                    $"Game data could not be opened. Run the extractor as described in the README.\n{error.Message}";
                return;
            }

            GD.PrintErr(error.Message);
            Setup("Game data could not be opened. Choose your ROMs to extract it again.");
        }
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
