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
        DeleteBrokenData();
        var folder = ProjectSettings.GlobalizePath(BrokenDataFolder);
        if (missing is null)
        {
            return folder;
        }

        foreach (var file in Directory.EnumerateFiles(DataFolder, "*", SearchOption.AllDirectories))
        {
            var name = Path.GetRelativePath(DataFolder, file);
            // The sounds are large, and nothing plays them yet.
            if (!name.StartsWith("audio", StringComparison.Ordinal))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(folder, name))!);
                File.Copy(file, Path.Combine(folder, name));
            }
        }

        // If it is called otherwise, this proves nothing.
        Check(File.Exists(Path.Combine(folder, missing)));
        File.Delete(Path.Combine(folder, missing));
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

        // The title does not need this one, so it stays.
        var screens = new GameScreens();
        AddChild(screens);
        screens.Open(DataWithout("map-sprites/cursor.png"));
        screens.Title!.Menu.Select(0);
        screens.Title.Menu.Choose();
        Check(screens is { Map: null, Title: not null } && screens.Title.Message.Contains("cursor.png") && LooseNodes == 0);
        screens.Free();
        Check(LooseNodes == 0);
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
}
