using Fe4.Game.Map;
using Fe4.Game.Menus;
using Godot;

namespace Fe4.Game.Tests;

/// <summary>What a title or a map that could not open leaves behind.</summary>
public partial class InputCheck
{
    private const string BrokenDataFolder = "user://input-check-data";

    /// <summary>The nodes that nothing would free, because they are in no other.</summary>
    private static int LooseNodes => (int)Performance.GetMonitor(Performance.Monitor.ObjectOrphanNodeCount);

    private static void DeleteBrokenData()
    {
        if (Directory.Exists(ProjectSettings.GlobalizePath(BrokenDataFolder)))
        {
            Directory.Delete(ProjectSettings.GlobalizePath(BrokenDataFolder), recursive: true);
        }
    }

    /// <summary>Copies the extracted files, but one, or none at all if there is no name.</summary>
    private string DataWithout(string? missing)
    {
        if (missing is null)
        {
            DeleteBrokenData();
            return ProjectSettings.GlobalizePath(BrokenDataFolder);
        }

        var folder = CopyOfData();
        // If it is called otherwise, this proves nothing.
        Check(File.Exists(Path.Combine(folder, missing)));
        File.Delete(Path.Combine(folder, missing));
        return folder;
    }

    private string CopyOfData()
    {
        DeleteBrokenData();
        var folder = ProjectSettings.GlobalizePath(BrokenDataFolder);
        foreach (var file in Directory.EnumerateFiles(DataFolder, "*", SearchOption.AllDirectories))
        {
            var name = Path.GetRelativePath(DataFolder, file);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(folder, name))!);
            File.Copy(file, Path.Combine(folder, name));
        }

        return folder;
    }

    private async Task CheckFailedOpenings()
    {
        await OpenTitle();
        Check(LooseNodes == 0);
        foreach (var missing in new[] { null, "maps/prologue/map.json", "maps/prologue/tiles.png" })
        {
            var folder = DataWithout(missing);
            CheckThatItFails(new GameScreens(), screens => screens.Open(folder));
            CheckThatItFails(NewMap(), map => map.Open(folder, "prologue"));
        }

        // As the ones above, all that the windows have is known before the title. A file of another version may lack some.
        foreach (var missing in new[] { "audio/prologue.wav", "windows/windows.json", "windows/menu-plain.png", "windows/unit-enemy.png", "icons/hand.png" })
        {
            CheckThatItFails(new GameScreens(), screens => screens.Open(DataWithout(missing)));
        }

        // The title does not need this one, so it stays.
        var screens = new GameScreens();
        AddChild(screens);
        screens.Open(DataWithout("map-sprites/cursor.png"));
        screens.Title!.Menu.Select(0);
        screens.Title.Menu.Choose();
        Check(screens is { Map: null, Title: not null } && screens.Title.Message.Contains("cursor.png") && LooseNodes == 0);
        screens.Free();
        Check(LooseNodes == 0);
        await CheckFailedReturn();
        DeleteBrokenData();

        static MapScreen NewMap() => GD.Load<PackedScene>("res://Map/Map.tscn").Instantiate<MapScreen>();

        void CheckThatItFails<T>(T screen, Action<T> open)
            where T : Node
        {
            AddChild(screen);
            try
            {
                open(screen);
                Check(false);
            }
            catch (IOException)
            {
                Check(true);
            }

            screen.Free();
            Check(LooseNodes == 0);
        }
    }

    /// <summary>The files of the title go missing during a battle.</summary>
    private async Task CheckFailedReturn()
    {
        var keyboard = new Keyboard(this);
        await OpenTitle();
        var main = GetChildren().OfType<Main>().Single();
        // The same screens, but with files that can be deleted.
        var folder = CopyOfData();
        Screens.Title!.Free();
        Screens.Open(folder);
        await keyboard.ChooseInTitle("New game");
        await GoToBattle();
        File.Delete(Path.Combine(folder, "maps/prologue/tiles.png"));
        await keyboard.OpenMapMenu();
        // It reports an error, as it should, but tools/check.sh would take it for one of its own.
        Engine.PrintErrorMessages = false;
        try
        {
            await keyboard.ChooseOption("Return to title");
            await Frames(2);
        }
        finally
        {
            Engine.PrintErrorMessages = true;
        }

        Check(!main.GetChildren().OfType<GameScreens>().Any() && LooseNodes == 0);
        var text = main.GetNode<Label>("Status").Text;
        Check(text.Contains("tiles.png") && text.Contains("Run the extractor"));
        // Nothing is left to answer to it.
        await keyboard.Accept();
    }
}
