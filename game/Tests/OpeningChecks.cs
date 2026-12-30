using Fe4.Core.Data;
using Fe4.Game.Map;
using Fe4.Game.Menus;
using Fe4.Game.Opening;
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
        foreach (var missing in new[] { "audio/prologue.wav", "audio/title.wav", "title/title.json", "title/background.png", "audio/jugdral-history.wav", "opening/opening.json", "opening/history-paper.png", "opening/card-0-english.png", "audio/world-map.wav", "chapters/prologue-narration.json", "world-map/world-map.json", "world-map/map-english.png", "world-map/region-verdane.png", "world-map/letters.json", "world-map/letters-english.png", "world-map/portraits/77.png", "windows/windows.json", "windows/menu-plain.png", "windows/unit-enemy.png", "icons/hand.png", "screens/screens.json", "screens/sheet-body.png" })
        {
            CheckThatItFails(new GameScreens(), screens => screens.Open(DataWithout(missing)));
        }

        // A picture with the size of another one, whose parts would only be missed when the sheet opens.
        var mixed = DataWithout("screens/mark-star.png");
        File.Copy(Path.Combine(mixed, "screens/mark-order.png"), Path.Combine(mixed, "screens/mark-star.png"));
        CheckThatItFails(new GameScreens(), screens => screens.Open(mixed));
        // The one of a conversation also has the mouths.
        mixed = DataWithout("unit-portraits/1.png");
        File.Copy(Path.Combine(mixed, "portraits/1.png"), Path.Combine(mixed, "unit-portraits/1.png"));
        CheckThatItFails(new GameScreens(), screens => screens.Open(mixed));
        // The same with what is said of them: a screen without its layer, one with more lines than its picture, and two of the same name.
        foreach (var change in new Func<ScreenData, ScreenData>[]
            {
                data => WithLayers(data, "sheet", layers => [.. layers.Where(layer => layer.Picture != "sheet-body")]),
                data => WithLayers(data, "sheet", layers => [.. layers.Select(layer => layer.Picture == "sheet-header" ? layer with { Lines = 89 } : layer)]),
                data => data with { Pictures = [.. data.Pictures, data.Pictures[0]] },
            })
        {
            var changed = Path.Combine(CopyOfData(), "screens");
            change(ScreenData.Load(changed)).Save(changed);
            CheckThatItFails(new GameScreens(), screens => screens.Open(Path.GetDirectoryName(changed)!));
        }

        // The title does not need this one, so it stays.
        var screens = new GameScreens();
        AddChild(screens);
        screens.Open(DataWithout("map-sprites/cursor.png"));
        screens.Title!.ShowMenu();
        screens.Title.Menu.Select(0);
        screens.Title.Menu.Choose();
        Check(screens is { Map: null, Title: not null } && screens.Title.Message.Contains("cursor.png") && LooseNodes == 0);
        screens.Free();
        Check(LooseNodes == 0);
        CheckFailedNewGame();
        await CheckFailedReturn();
        DeleteBrokenData();

        static ScreenData WithLayers(ScreenData data, string name, Func<ScreenLayer[], ScreenLayer[]> change) => data with
        {
            Screens = [.. data.Screens.Select(screen => screen.Name == name ? screen with { Layers = change(screen.Layers) } : screen)],
        };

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
            catch (Exception error) when (error is IOException or InvalidDataException)
            {
                Check(true);
            }

            screen.Free();
            Check(LooseNodes == 0);
        }
    }

    /// <summary>A file of what comes before the map goes missing with the title open. The title stays, and says which.</summary>
    private void CheckFailedNewGame()
    {
        foreach (var missing in new[] { "audio/jugdral-history.wav", "audio/chapter-intro.wav", "opening/history-paper.png", "opening/card-texture.png", "audio/world-map.wav", "audio/narration-text.wav", "world-map/lines.png" })
        {
            var folder = CopyOfData();
            var screens = new GameScreens();
            AddChild(screens);
            screens.Open(folder);
            File.Delete(Path.Combine(folder, missing));
            screens.Title!.ShowMenu();
            screens.Title.Menu.Select(0);
            screens.Title.Menu.Choose();
            Check(screens is { Map: null, Opening: null, Title: { } title } && title.Message.Contains(Path.GetFileName(missing)), $"Without {missing}, a new game starts");
            Check(LooseNodes == 0 && screens.Sound.Song == "title");
            screens.Free();
        }

        // Trying again after the other song goes missing, with the first one already open from before.
        var again = CopyOfData();
        var second = new GameScreens();
        AddChild(second);
        second.Open(again);
        second.Title!.ShowMenu();
        foreach (var missing in new[] { "chapter-intro.wav", "jugdral-history.wav" })
        {
            var (file, away) = (Path.Combine(again, "audio", missing), Path.Combine(again, missing));
            File.Move(file, away);
            second.Title!.Menu.Select(0);
            second.Title.Menu.Choose();
            Check(second is { Map: null, Opening: null, Title: { } title } && title.Message.Contains(missing), $"Trying again without {missing}, a new game starts");
            File.Move(away, file);
        }

        second.Free();
    }

    /// <summary>What a map and the light of a staff show goes away with them, in the main thread.</summary>
    /// <remarks>
    /// If C# still had it, its collector would free it later in another thread, and Godot sometimes crashes when that happens at the end
    /// of the frame. That crash is too rare to look for it here.
    /// </remarks>
    private async Task CheckNothingIsLeftToCollect()
    {
        var folder = Path.Combine(DataFolder, "maps", "prologue");
        var view = new MapView();
        AddChild(view);
        view.Show(MapData.Load(folder), folder);
        CheckThatItGoesWith(
            view, "tile_set", "tile_set.get_source(0)", "tile_set.get_source(0).texture", "tile_set.get_source(1)", "tile_set.get_source(1).texture");

        var glow = new HealGlow();
        AddChild(glow);
        CheckThatItGoesWith(glow, "material", "_light", "_light.gradient");

        var stage = new TitleStage();
        AddChild(stage);
        stage.Load(Path.Combine(DataFolder, "title"));
        CheckThatItGoesWith(stage, "_background", "_copyright", "_emblem._white");

        var opening = OpeningData.Load(Path.Combine(DataFolder, "opening"));
        foreach (var screen in new OpeningScreen[] { new HistoryScreen(opening.History), new CardScreen(opening.Card, opening.Card.Chapters[0]) })
        {
            screen.Load(Path.Combine(DataFolder, "opening"));
            AddChild(screen);
            await Frames(3);
            CheckThatItGoesWith(screen, "_image", "_texture");
        }

        var map = Path.Combine(DataFolder, "world-map");
        var narration = NarrationScreen.Open(PrologueNarration, map);
        narration.Load(map);
        AddChild(narration);
        await Frames(3);
        CheckThatItGoesWith(narration, "_image", "_texture");

        void CheckThatItGoesWith(Node node, params string[] resources)
        {
            // Asking for one from C#, even with IsInstanceIdValid, gives C# an object that keeps it. Godot only says its number.
            var numbers = resources.Select(NumberOf).ToArray();
            node.Free();
            foreach (var (resource, number) in resources.Zip(numbers))
            {
                Check(!GodotObject.IsInstanceIdValid(number), $"{resource} is still there after closing what had it");
            }

            ulong NumberOf(string resource)
            {
                using var expression = new Expression();
                Check(expression.Parse($"node.{resource}.get_instance_id()", ["node"]) == Error.Ok);
                var number = expression.Execute([node]).AsUInt64();
                Check(!expression.HasExecuteFailed() && number != 0);
                return number;
            }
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
        Screens.Title!.ShowMenu();
        await keyboard.ChooseInTitle("New game");
        await GoToBattle();
        File.Delete(Path.Combine(folder, "title/background.png"));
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
        Check(text.Contains("background.png") && text.Contains("Run the extractor"));
        // Nothing is left to answer to it.
        await keyboard.Accept();
    }
}
