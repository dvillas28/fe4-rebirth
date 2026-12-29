using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Saves;
using Fe4.Game.Map;
using Fe4.Game.Menus;
using Fe4.Game.Play;
using Godot;

namespace Fe4.Game.Tests;

/// <summary>The title, and the screens to save and to load.</summary>
public partial class InputCheck
{
    private static readonly string TitleMenu = "New game|Continue|Load game|Delete game|Options|Controls|Quit";

    private GameScreens Screens => GetChildren().OfType<Main>().Single().GetChildren().OfType<GameScreens>().Single();

    /// <summary>The window to save or to load, wherever it is.</summary>
    private SaveScreen Saves => Screens.Title?.Saves ?? _map.Interface.GetChildren().OfType<SaveScreen>().Single(screen => screen.Visible);

    private string TitleText => TextIn(Screens.Title!.Menu);

    private static string FileOf(int slot) => Path.Combine(ProjectSettings.GlobalizePath(SavesFolder), $"slot-{slot}.json");

    private static string TextIn(Node window) => string.Join("|", LabelsIn(window).Select(label => label.Text).Where(text => text.Length > 0));

    private static void DeleteSaves()
    {
        if (Directory.Exists(ProjectSettings.GlobalizePath(SavesFolder)))
        {
            Directory.Delete(ProjectSettings.GlobalizePath(SavesFolder), recursive: true);
        }
    }

    /// <summary>All that a saved game keeps, as text.</summary>
    private string Everything()
    {
        var file = FileOf(0);
        SaveFile.Write(file, _map.Battle.Save());
        var text = File.ReadAllText(file);
        File.Delete(file);
        return text;
    }

    private async Task GoToBattle()
    {
        await Frames(2);
        Check(Screens.Title is null);
        Screens.Opening?.End();
        _map = Screens.Map!;
        await UntilReady();
    }

    /// <summary>Starts, saves, leaves, opens the title anew, goes on, and saves again, with one device from beginning to end.</summary>
    private async Task CheckSaving(Device device)
    {
        DeleteSaves();
        await OpenTitle();
        var audio = Screens.Sound;
        Check(audio.Song == "title" && audio.Music.Playing);
        Check(AudioServer.GetBusIndex("Music") > 0 && AudioServer.GetBusIndex("Effects") > 0);
        Check(audio.Music.Bus == "Music" && audio.Menus.Bus == "Effects");
        Check(TitleText.StartsWith(TitleMenu));
        // Without saved games there is nothing to go on with.
        await device.ChooseInTitle("Continue");
        await device.ChooseInTitle("Load game");
        await device.ChooseInTitle("Delete game");
        Check(Screens.Title is { Saves: null } && TitleText == $"{TitleMenu}|There are no saved games");
        await device.ChooseInTitle("Options");
        Check(TitleText == OptionsText());
        await device.ChooseInTitle("Text speed");
        Check(TitleText == OptionsText(speed: "Fast") && GameSettings.Load().TextSpeed == TextSpeed.Fast);
        await device.ChooseInTitle("Text speed");
        await device.ChooseInTitle("Text speed");
        Check(GameSettings.Load().TextSpeed == TextSpeed.Normal);
        await CheckGeneralOptions(device, device.ChooseInTitle, () => Screens.Title!.Menu);
        await BackInTitle(device);
        Check(TitleText.StartsWith(TitleMenu));
        await device.ChooseInTitle("New game");
        await GoToBattle();

        Check(audio.Song == "prologue" && audio.Music.Playing);
        Check(audio.Music.Stream is AudioStreamWav { LoopMode: AudioStreamWav.LoopModeEnum.Forward, LoopBegin: > 0 } song
            && song.LoopEnd - song.LoopBegin == 1797552);
        Check(_map.Units.Footsteps(_map.Battle.State.Unit(0)) == "gallop");

        // Nothing would be lost yet.
        await device.OpenMapMenu();
        await device.ChooseOption("Return to title");
        await Frames(2);
        Check(audio.Song == "title" && audio.Music.Playing && !audio.IsWalking);
        Check(Screens is { Map: null, Title: not null } && Screens.GetChildCount() == 1);
        await device.ChooseInTitle("New game");
        await GoToBattle();

        await EndTurn(device);
        await device.OpenMapMenu();
        await device.ChooseOption("Save");
        Check(_map.Battle.Step == BattleStep.Saves);
        Check(TextIn(Saves).StartsWith("Save game|Back|Slot 1|Empty|Slot 2|Empty|Slot 3|Empty|Slot 4|Empty") && Saves.Selected == 0);
        await device.LeaveSaves();
        Check(_map.Battle.Step == BattleStep.Free && !File.Exists(FileOf(1)));
        var saved = Everything();
        await device.OpenMapMenu();
        await device.ChooseOption("Save");
        var sounds = Listen();
        await device.ChooseSlot(2);
        Check(sounds.Count(name => name == "save-write") == 1 && audio.Song == "prologue");
        Check(TextOf<MessageWindow>() == "Saved in slot 2");
        await UntilReady();
        Check(_map.Battle.Step == BattleStep.Free && File.ReadAllText(FileOf(2)) == saved);

        // What comes after saving is the same without loading and after it.
        await EndTurn(device);
        var next = Everything();
        await device.OpenMapMenu();
        await device.ChooseOption("Return to title");
        Check(MenuText == "What you did since the last save will be lost.|Keep playing|Return to title");
        await device.ChooseOption("Keep playing");
        Check(MenuText == MapMenu && Screens.Map == _map);
        await device.ChooseOption("Return to title");
        await device.ChooseOption("Return to title");
        await Frames(2);
        Check(Screens is { Map: null, Title: not null });

        await OpenTitle();
        Check(TitleText.StartsWith("New game|Continue|Prologue · Turn 2|Load game"));
        Check(Screens.Title!.Menu.SelectedText == "Continue");
        await device.ChooseInTitle("Continue");
        await Frames(2);
        _map = Screens.Map!;
        Check(Screens.Sound.Song == "prologue" && Screens.Sound.Music.Playing);
        Check(_map.Battle.Step == BattleStep.Free && Everything() == saved);
        Check(_map.Cursor.Tile == VectorOf(_map.Battle.State.Unit(0).Position));
        CheckThatTheMapIsRight();
        CheckTiles();
        await EndTurn(device);
        Check(Everything() == next);
        CheckThatTheMapIsRight();

        // Replacing one asks first, and starts on the answer that loses nothing.
        var before = File.ReadAllText(FileOf(2));
        await device.OpenMapMenu();
        await device.ChooseOption("Save");
        Check(TextIn(Saves).Contains("Slot 2|Prologue · Turn 2|Latest|") && Saves.Selected == 1);
        await device.ChooseSlot(2);
        Check(Saves is { IsAsking: true, IsYes: false });
        await device.AnswerInSaves(false);
        Check(_map.Battle.Step == BattleStep.Saves && !Saves.IsAsking && File.ReadAllText(FileOf(2)) == before);
        await device.ChooseSlot(2);
        await device.AnswerInSaves(true);
        await UntilReady();
        Check(File.ReadAllText(FileOf(2)) == next);

        // It has just been saved, so it does not ask.
        await device.OpenMapMenu();
        await device.ChooseOption("Return to title");
        await Frames(2);
        await device.ChooseInTitle("Load game");
        Check(TextIn(Saves).StartsWith("Load game|Back|Slot 1|Empty|Slot 2|Prologue · Turn 3|Latest|"));
        await device.ChooseSlot(1);
        Check(Screens.Title is { Saves: not null });
        await device.LeaveSaves();
        Check(Screens.Title is { Saves: null } && Screens.Title.Menu.SelectedText == "Load game");
        await device.ChooseInTitle("Load game");
        await device.ChooseSlot(2);
        await GoToBattle();
        Check(Everything() == next);

        // As in the original, not once someone has acted.
        await device.Choose(Sigurd);
        await device.Choose(new Vector2I(57, 13));
        await UntilReady();
        await device.ChooseOption("Wait");
        await UntilReady();
        await device.OpenMapMenu();
        await device.ChooseOption("Save");
        Check(_map.Battle.Step == BattleStep.Menu && MenuText == $"{MapMenu}|Saving is only possible before anyone acts");
        await device.Back();
        await CheckDeleting(device);
        DeleteSaves();
    }

    /// <summary>Deletes a whole game and a damaged one. Slot 2 has a game.</summary>
    private async Task CheckDeleting(Device device)
    {
        var game = await File.ReadAllTextAsync(FileOf(2));
        await File.WriteAllTextAsync(FileOf(3), "{");
        await OpenTitle();
        await device.ChooseInTitle("Delete game");
        // As in the original, it starts on the first one.
        Check(TextIn(Saves).StartsWith("Delete game|Back|Slot 1|Empty|Slot 2|Prologue · Turn 3|Latest|") && Saves.Selected == 0);
        await device.ChooseSlot(1);
        Check(!Saves.IsAsking);
        await device.ChooseSlot(2);
        Check(Saves is { IsAsking: true, IsYes: false, Message: "Delete the game in slot 2? It cannot be undone." });
        Check(TextIn(Saves).EndsWith("|Delete|Cancel"));
        await device.AnswerInSaves(false);
        Check(!Saves.IsAsking && await File.ReadAllTextAsync(FileOf(2)) == game);

        await device.ChooseSlot(3);
        Check(Saves is { IsAsking: true, IsYes: false });
        var sounds = Listen();
        await device.AnswerInSaves(true);
        Check(sounds.Count(name => name == "save-write") == 1 && Screens.Sound.Song == "title");
        Check(!Saves.IsAsking && Saves.Selected == 2 && !File.Exists(FileOf(3)));
        Check(TextIn(Saves).EndsWith("Slot 3|Empty|Slot 4|Empty| ") && await File.ReadAllTextAsync(FileOf(2)) == game);

        await device.LeaveSaves();
        Check(Screens.Title is { Saves: null } && Screens.Title.Menu.SelectedText == "Delete game");
        await device.ChooseInTitle("Delete game");
        await device.ChooseSlot(2);
        await device.AnswerInSaves(true);
        Check(!File.Exists(FileOf(2)) && TextIn(Saves).StartsWith("Delete game|Back|Slot 1|Empty|Slot 2|Empty|Slot 3|Empty|Slot 4|Empty"));
        // The new rows answer like those that were there.
        await device.ChooseSlot(4);
        Check(Saves is { IsAsking: false, Selected: 3 });
        await device.LeaveSaves();
        Check(TitleText.StartsWith(TitleMenu) && Screens.Title!.Menu.SelectedText == "New game");
    }

    private async Task BackInTitle(Device device)
    {
        if (device is Mouse mouse)
        {
            await mouse.Click(new Vector2(30, 30), MouseButton.Right);
        }
        else
        {
            await device.Back();
        }
    }

    /// <summary>A file that cannot be used says why, and the game goes on.</summary>
    private async Task CheckUnusableSaves()
    {
        await OpenGame();
        var keyboard = new Keyboard(this);
        var game = _map.Battle.Save();
        SaveFile.Write(FileOf(1), game);
        var text = File.ReadAllText(FileOf(1));
        await File.WriteAllTextAsync(FileOf(1), text.Replace("\"turn\":1", "\"turn\":9"));
        await File.WriteAllTextAsync(FileOf(2), text.Replace("\"version\": 1", "\"version\": 2"));
        Check(File.ReadAllText(FileOf(1)) != text && File.ReadAllText(FileOf(2)) != text);

        await OpenTitle();
        Check(TitleText.StartsWith("New game|Continue|Load game") && Screens.Title!.Menu.SelectedText == "New game");
        await keyboard.ChooseInTitle("Continue");
        Check(Screens.Title is not null && TitleText.EndsWith("No saved game can be loaded. Load game says why"));
        await keyboard.ChooseInTitle("Load game");
        Check(TextIn(Saves).Contains("Slot 1|Cannot be loaded|"));
        Check(Saves.Selected == 0 && Saves.Message.StartsWith("Slot 1 is damaged"));
        await keyboard.ChooseSlot(1);
        Check(Screens.Title is not null);
        await Tap(PhysicalKey(Key.Down));
        Check(Saves.Message.StartsWith("Slot 2 has the version 2"));
        await keyboard.LeaveSaves();

        // These can be read, but do not fit the game's data. The last one saved is the one to go on with.
        SaveFile.Write(FileOf(3), game with { Chapter = "../prologue" });
        SaveFile.Write(FileOf(4), game with { Units = [.. game.Units.Select(unit => unit with { Character = 9999 })] });
        File.SetLastWriteTime(FileOf(3), DateTime.Now.AddMinutes(-1));
        await OpenTitle();
        await keyboard.ChooseInTitle("Continue");
        await Frames(2);
        Check(Screens is { Map: null, Title: not null } && Screens.Title.Message.StartsWith("The saved game does not fit the data"));
        Check(Screens.GetChildCount() == 1);
        // This one takes two lines, and the notice below is still read.
        File.SetLastWriteTime(FileOf(3), DateTime.Now.AddMinutes(1));
        await OpenTitle();
        await keyboard.ChooseInTitle("Continue");
        await Frames(2);
        var labels = LabelsIn(Screens.Title!).ToArray();
        var message = labels.Single(label => label.Text == Screens.Title!.Message);
        Check(message.Text.Contains("does not have the chapter") && message.GetLineCount() == 2);
        Check(message.GetGlobalRect().End.Y <= labels.Single(label => label.Text == TitleScreen.Notice).GetGlobalRect().Position.Y);
        Check(labels.All(label => GetViewport().GetVisibleRect().Encloses(label.GetGlobalRect())));
        File.SetLastWriteTime(FileOf(3), DateTime.Now.AddMinutes(-1));
        await OpenTitle();
        await keyboard.ChooseInTitle("Load game");
        await keyboard.ChooseSlot(3);
        Check(Screens.Map is null && Saves.Message.Contains("does not have the chapter"));
        await keyboard.ChooseSlot(4);
        Check(Screens.Map is null && Saves.Message.StartsWith("The saved game does not fit the data"));
        Check(Saves.GetGlobalRect().End.Y <= GetViewport().GetVisibleRect().Size.Y);
        await keyboard.LeaveSaves();
        // It is whole, but nobody of the player's is there.
        SaveFile.Write(FileOf(4), game with { Units = [.. game.Units.Where(unit => unit.Army != ChapterData.PlayerArmy)] });
        await OpenTitle();
        await keyboard.ChooseInTitle("Continue");
        await Frames(2);
        Check(Screens is { Map: null, Title: not null } && Screens.Title.Message.Contains("The player has no units"));
        Check(Screens.GetChildCount() == 1);

        // Saving starts on the slot of the game that is being played, and not on the last one saved.
        File.Delete(FileOf(1));
        SaveFile.Write(FileOf(2), game);
        File.SetLastWriteTime(FileOf(2), DateTime.Now.AddMinutes(-2));
        await OpenTitle();
        await keyboard.ChooseInTitle("Load game");
        Check(Saves.Selected == 3);
        await keyboard.ChooseSlot(2);
        await GoToBattle();
        await Tap(PhysicalKey(Key.M));
        await keyboard.ChooseOption("Save");
        Check(Saves.Selected == 1);
        await keyboard.LeaveSaves();
        await OpenTitle();
        await keyboard.ChooseInTitle("New game");
        await GoToBattle();
        await Tap(PhysicalKey(Key.M));
        await keyboard.ChooseOption("Save");
        Check(Saves.Selected == 0);

        // Something else saves in an empty slot while the window is open.
        SaveFile.Write(FileOf(1), game with { Turn = 12 });
        await keyboard.ChooseSlot(1);
        Check(_map.Battle.Step == BattleStep.Saves && Saves.Message.StartsWith("Slot 1 has changed"));
        Check(SaveFile.Read(FileOf(1)).Turn == 12);
        await keyboard.LeaveSaves();

        // A direction at the same time as what opens the question does not mark the answer that loses the game.
        foreach (var isDeleting in new[] { false, true })
        {
            var before = await File.ReadAllTextAsync(FileOf(1));
            if (isDeleting)
            {
                await OpenTitle();
                await keyboard.ChooseInTitle("Delete game");
            }
            else
            {
                await Tap(PhysicalKey(Key.M));
                await keyboard.ChooseOption("Save");
            }

            foreach (var direction in new[] { Key.Down, Key.Right })
            {
                Check(Saves.Selected == 0);
                await Together(PhysicalKey(direction), PhysicalKey(Key.Enter));
                Check(Saves is { IsAsking: true, IsYes: false, Selected: 0 });
                await keyboard.Accept();
                Check(!Saves.IsAsking && await File.ReadAllTextAsync(FileOf(1)) == before);
            }

            await keyboard.LeaveSaves();
        }

        // Something else saves over a game, or deletes it, while the player is asked about deleting it.
        await OpenTitle();
        await keyboard.ChooseInTitle("Delete game");
        await keyboard.ChooseSlot(1);
        SaveFile.Write(FileOf(1), game with { Turn = 13 });
        await keyboard.AnswerInSaves(true);
        Check(Saves is { IsAsking: false } && Saves.Message.StartsWith("Slot 1 had changed") && TextIn(Saves).Contains("Slot 1|Prologue · Turn 13|"));
        Check(SaveFile.Read(FileOf(1)).Turn == 13);
        await keyboard.ChooseSlot(1);
        File.Delete(FileOf(1));
        await keyboard.AnswerInSaves(true);
        Check(Saves.Message.StartsWith("Slot 1 had changed") && TextIn(Saves).Contains("Slot 1|Empty|"));
        Directory.CreateDirectory(FileOf(1));
        await keyboard.LeaveSaves();
        await keyboard.ChooseInTitle("Delete game");
        await keyboard.ChooseSlot(1);
        await keyboard.AnswerInSaves(true);
        Check(Saves.Message.StartsWith("The game could not be deleted.") && Directory.Exists(FileOf(1)));
        Check(Saves.GetGlobalRect().End.Y <= GetViewport().GetVisibleRect().Size.Y);
        await keyboard.LeaveSaves();
        await keyboard.ChooseInTitle("New game");
        await GoToBattle();

        // A folder where the file goes cannot be replaced.
        DeleteSaves();
        Directory.CreateDirectory(FileOf(1));
        await Tap(PhysicalKey(Key.M));
        await keyboard.ChooseOption("Save");
        await keyboard.ChooseSlot(1);
        await keyboard.AnswerInSaves(true);
        Check(_map.Battle.Step == BattleStep.Saves && Saves.Message.StartsWith("The game could not be saved."));
        await keyboard.ChooseSlot(2);
        await UntilReady();
        Check(_map.Battle.Step == BattleStep.Free && File.Exists(FileOf(2)));
        DeleteSaves();
    }

    /// <summary>The tiles that a battle changed and who has each castle are there after loading.</summary>
    private async Task CheckChangedMap()
    {
        await OpenGame();
        var state = _map.Battle.State;
        var village = state.Locations.First(place => place.Kind == LocationKind.Village);
        var castle = state.Locations.Last(place => place.Kind == LocationKind.Castle);
        var changed = state.WithTiles(village.Damage![^1]).WithDestroyed(village.Id).WithCastleOwner(castle.Id, 0);
        var saved = _map.Battle.Save();
        _map.Battle.Restart(Home(changed.Unit(0)) is var sigurd ? changed.With(sigurd) : changed);
        SaveFile.Write(FileOf(1), _map.Battle.Save());
        Check(_map.Battle.Save().ReplacedTiles.Length > saved.ReplacedTiles.Length);

        await OpenTitle();
        await new Keyboard(this).ChooseInTitle("Continue");
        await GoToBattle();
        CheckTiles();
        CheckThatTheMapIsRight();
        // The leader is inside, so the cursor is on the gate.
        Check(_map.Cursor.Tile == HomeGate);
        DeleteSaves();
    }

    /// <summary>Checks every tile on the screen against the battle's.</summary>
    private void CheckTiles()
    {
        var folder = Path.Combine(DataFolder, "maps", "prologue");
        var map = MapData.Load(folder);
        var state = _map.Battle.State;
        var tiles = map.Tiles.SelectMany((row, y) => row.Select((number, x) => (Place: new Tile(x, y), number)))
            .ToDictionary(tile => tile.Place, tile => tile.number);
        foreach (var (place, number) in state.Map.ReplacedTiles)
        {
            tiles[place] = number;
        }

        foreach (var castle in state.Locations.Where(place => state.BannerOf(place) is not null))
        {
            tiles[new Tile(castle.Banner!.X, castle.Banner.Y)] = state.BannerOf(castle)!.Value;
        }

        var animated = map.Animation.Tiles.ToList();
        Check(tiles.All(tile =>
        {
            var place = VectorOf(tile.Key);
            var atlas = _map.View.GetCellAtlasCoords(place);
            return tile.Value == (_map.View.GetCellSourceId(place) == 0 ? atlas.Y * 32 + atlas.X : animated[atlas.Y]);
        }));
    }

    /// <summary>After the battle, the only thing to do is to go back to the title.</summary>
    private async Task CheckEndMenu(Keyboard keyboard)
    {
        await Tap(PhysicalKey(Key.M));
        Check(MenuText == "Return to title");
        await keyboard.Back();
        Check(_map.Battle.Step == BattleStep.Over);
        await keyboard.Accept();
        await keyboard.ChooseOption("Return to title");
        await Frames(2);
        Check(Screens is { Map: null, Title: not null });
    }
}
