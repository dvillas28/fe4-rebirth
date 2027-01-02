using Fe4.Extractor;
using Fe4.Game.Menus;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game;

/// <summary>Opens the title, or says why it cannot.</summary>
public partial class Main : Control
{
    private readonly bool _onPhone = OS.HasFeature("android");
    private DataInstallation _data = null!;

    public override void _Ready()
    {
        // A cursor in project.godot loads before the first import has prepared the texture.
        if (!_onPhone)
        {
            using var pointer = GD.Load<Texture2D>("res://Style/MousePointer.png");
            Input.SetCustomMouseCursor(pointer, hotspot: Vector2.One);
        }

        _data = new DataInstallation(ProjectSettings.GlobalizePath("user://data"));
        if (_onPhone)
        {
            RemoveUnusedData();
        }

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

    /// <summary>Android can close the game while it extracts, and only one copy of the game runs there.</summary>
    private void RemoveUnusedData()
    {
        try
        {
            _data.RemoveUnused();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // It only takes space, so the game can go on.
            GD.PrintErr(error.Message);
        }
    }

    /// <summary>Asks for the ROMs, over the whole screen.</summary>
    internal void Setup(string message)
    {
        // The window that asks is inside, so it takes this away with it.
        var backdrop = new PixelPanel { TextureFilter = TextureFilterEnum.Nearest };
        backdrop.AddThemeStyleboxOverride("panel", SetupStyle.Backdrop());
        AddChild(backdrop);
        backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var center = new CenterContainer();
        backdrop.AddChild(center);
        var setup = new RomSetup(_onPhone);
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
            Setup("Game data could not be opened. Choose your files to extract it again.");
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
