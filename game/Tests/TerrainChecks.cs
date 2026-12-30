using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Game.Map;
using Fe4.Game.Play;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Tests;

/// <summary>The window that tells the terrain under the cursor.</summary>
public partial class InputCheck
{
    // Woods, a chapel, a wall of the castle and its keep, where nobody is but Arden in the last one.
    private static readonly Vector2I SomeWoods = new(60, 8);
    private static readonly Vector2I Chapel = new(26, 18);
    private static readonly Vector2I Wall = new(59, 10);

    // The widest of the castles, which are of other chapters, so they are not extracted yet.
    private static readonly string[] WidestCastles = ["Kapathogia", "Connaught", "Ganeishire", "Velthomer"];

    private static readonly string[] WidestJapaneseCastles = ["アンフォニー城", "ヴェルトマー城"];

    /// <summary>The name, and the avoid if it tells it.</summary>
    private string TerrainText => string.Join("|", LabelsIn(_map.Terrain).Select(label => label.Text).Where(text => text != ""));

    private int TerrainIcons => _map.Terrain.FindChildren("*", "Control", true, false).Count(node => node is PixelPicture { Visible: true });

    /// <summary>It goes with the cursor, and hides whenever the player is not on the map.</summary>
    private async Task CheckTerrainWindow(Device device)
    {
        await OpenGame();
        await PointAt(device, SomeWoods);
        Check(_map.Terrain.Visible && TerrainText == "Woods|+20%" && TerrainIcons == 1, TerrainText);
        Check(_map.Terrain.Theme == Screens.Style!.ThemeOf(WindowLook.Terrain, null));
        await PointAt(device, SomeWoods + Vector2I.Right);
        Check(TerrainText == "Plain|0%" && TerrainIcons == 1, TerrainText);
        await PointAt(device, Wall);
        Check(TerrainText == "Chalphy" && TerrainIcons == 0, TerrainText);
        Check(_map.Terrain.Theme == Screens.Style.ThemeOf(WindowLook.Terrain, Allegiance.Own));

        // Both windows at once, and the hand of a menu instead of them.
        await PointAt(device, Post);
        Check(TerrainText == "Chalphy|+30%" && TerrainIcons == 2 && _map.Panel.Visible, TerrainText);
        await device.OpenMapMenu();
        await Frames(2);
        Check(!_map.Terrain.Visible);
        await device.Back();
        await Frames(2);
        Check(_map.Terrain.Visible);

        // It goes on while choosing where to move, and while looking at where an enemy can go.
        await device.Choose(Sigurd);
        await PointAt(device, SomeWoods);
        Check(_map.Battle.Step == BattleStep.Moving && _map.Terrain.Visible && TerrainText == "Woods|+20%", TerrainText);
        await device.Back();
        await device.Choose(Barbarian);
        await Frames(2);
        Check(_map.Battle.Step == BattleStep.Looking && _map.Terrain.Visible);
        await device.Back();

        // Then a fight, and the turn of the enemies.
        await device.Choose(Sigurd);
        await device.Choose(Barbarian);
        await Frames(2);
        Check(_map.Battle.Step == BattleStep.Forecast && !_map.Terrain.Visible);
        await device.Confirm(Barbarian);
        await UntilReadyWithoutTerrain();
        // Sigurd could move again. Going back is staying there.
        await device.Back();
        await device.ChooseOption("Wait");
        await UntilReadyWithoutTerrain();
        await device.OpenMapMenu();
        await device.ChooseOption("End turn");
        await UntilReadyWithoutTerrain();
        await Frames(2);
        Check(_map.Battle.State.Turn == 2 && _map.Terrain.Visible);

        async Task UntilReadyWithoutTerrain()
        {
            var seen = 0;
            for (var i = 0; _map.Battle.Step == BattleStep.Busy && i < 20_000; i++)
            {
                _map.Battle.Playback.Scene.SkipEvent();
                await Frames(1);
                seen += _map.Battle.Step == BattleStep.Busy && _map.Terrain.Visible ? 1 : 0;
            }

            Check(_map.Battle.Step != BattleStep.Busy && seen == 0, $"The terrain was seen in {seen} frames of what an order did");
        }
    }

    private async Task PointAt(Device device, Vector2I tile)
    {
        _map.Camera.CenterOn(tile.X * MapFrame.TileSize, tile.Y * MapFrame.TileSize);
        if (device is Mouse)
        {
            await MoveMouse(ScreenPosition(tile), Vector2.One);
        }
        else
        {
            // One step with its own buttons.
            _map.Cursor.PlaceAt(tile + Vector2I.Left);
            await Tap(device is Keyboard ? PhysicalKey(Key.Right) : new InputEventJoypadButton { ButtonIndex = JoyButton.DpadRight });
            await Seconds(0.2);
        }

        await Frames(2);
        Check(_map.Cursor.Tile == tile);
    }

    /// <summary>In every size it covers neither the cursor nor the window of the unit, and it is always as large.</summary>
    private async Task CheckTerrainInPlace()
    {
        await OpenGame();
        var terrains = TerrainData.Load(Path.Combine(DataFolder, "terrain.json")).Terrains;
        // The letters of each language have their own height, but the data has the names of only one.
        string[][] languages =
        [
            [.. terrains.Select(terrain => terrain.EnglishName!), .. WidestCastles],
            [.. terrains.Select(terrain => terrain.JapaneseName), .. WidestJapaneseCastles],
        ];
        foreach (var size in StyleSizes)
        {
            GetWindow().Size = size;
            await Frames(3);
            foreach (var zoom in new[] { _map.Camera.Frame.MinZoom, 3, _map.Camera.Frame.MaxZoom })
            {
                Frame.ZoomBy(zoom - Frame.Zoom, 0, 0);
                foreach (var tile in new Vector2I[] { new(0, 0), new(63, 0), new(0, 31), new(63, 31), Sigurd, Barbarian, new(30, 1), new(33, 1), Post })
                {
                    _map.Cursor.PlaceAt(tile);
                    await Frames(2);
                    var place = _map.Terrain.GetGlobalRect();
                    var where = $"{tile} in {size} at {zoom}";
                    Check(_map.Terrain.Visible && !place.Intersects(_map.PlaceOf(tile)), $"The terrain at {place} covers the cursor, {where}");
                    Check(!_map.Panel.Visible || !place.Intersects(_map.Panel.GetGlobalRect()), $"The terrain at {place} covers the unit, {where}");
                    CheckStyled(_map.Terrain, $"terrain, {where}");
                }
            }

            var label = LabelsIn(_map.Terrain).First();
            foreach (var names in languages)
            {
                var sizes = new HashSet<Vector2>();
                foreach (var name in names)
                {
                    label.SetGameText(name);
                    await Frames(1);
                    sizes.Add(_map.Terrain.GetCombinedMinimumSize().Round());
                    CheckStyled(_map.Terrain, $"{name}, {size}");
                }

                Check(sizes.Count == 1 && sizes.Single().X == 240, $"The terrain takes {string.Join(" or ", sizes)} in {size}");
            }
        }
    }

    /// <summary>It has the color of who has the castle now, and tells what the map has become.</summary>
    private async Task CheckTerrainOfCastles()
    {
        await OpenGame();
        var state = _map.Battle.State;
        _map.Cursor.PlaceAt(new Vector2I(33, 23));
        await Frames(2);
        Check(TerrainText == "Jungby|+30%" && LookIs(Allegiance.Allied), TerrainText);
        _map.Cursor.PlaceAt(new Vector2I(5, 13));
        await Frames(2);
        Check(TerrainText == "Evans|+30%" && LookIs(Allegiance.Enemy) && _map.Panel.Visible, TerrainText);
        _map.Cursor.PlaceAt(Chapel);
        await Frames(2);
        Check(TerrainText == "Chapel|0%" && TerrainIcons == 2, TerrainText);

        // The same tile, with another battle.
        Restart(state.WithTiles(new TileChange(Chapel.X, Chapel.Y, [[TileNumberAt(SomeWoods)]])));
        await Frames(2);
        Check(TerrainText == "Woods|+20%", TerrainText);

        bool LookIs(Allegiance side) => _map.Terrain.Theme == Screens.Style!.ThemeOf(WindowLook.Terrain, side);
    }

    private static int TileNumberAt(Vector2I tile) => MapData.Load(Path.Combine(DataFolder, "maps", "prologue")).Tiles[tile.Y][tile.X];

    /// <summary>It is on until the player turns it off, also for who already had options.</summary>
    private async Task CheckTerrainOption(Device device)
    {
        DeleteSettings();
        var old = GameSettings.Load();
        old.ShowsDanger = true;
        old.Save();
        var file = ProjectSettings.GlobalizePath(SettingsFile);
        File.WriteAllLines(file, File.ReadAllLines(file).Where(line => !line.StartsWith("terrain_window")));
        Check(GameSettings.Load() is { ShowsTerrain: true, ShowsDanger: true });

        await OpenGame();
        Check(_map.Terrain.Visible);
        await Toggle("Off");
        Check(!_map.Terrain.Visible && GameSettings.Load() is { ShowsTerrain: false, ShowsDanger: true });
        // The one of the unit is another.
        await PointAt(device, Sigurd);
        Check(!_map.Terrain.Visible && _map.Panel.Visible);
        await OpenGame();
        await Frames(2);
        Check(!_map.Terrain.Visible);
        await Toggle("On");
        Check(_map.Terrain.Visible && GameSettings.Load().ShowsTerrain);
        DeleteSettings();

        async Task Toggle(string value)
        {
            await device.OpenMapMenu();
            await device.ChooseOption("Options");
            await device.ChooseOption("Terrain window");
            Check(MenuText == OptionsText(danger: "On", terrain: value));
            await device.Back();
            await device.Back();
            await Frames(2);
        }
    }

    /// <summary>As the extractor leaves it with only the Japanese ROM.</summary>
    private async Task CheckTerrainWithoutEnglish()
    {
        await OpenTitle();
        var folder = CopyOfData();
        var terrain = TerrainData.Load(Path.Combine(folder, "terrain.json"));
        (terrain with { Terrains = [.. terrain.Terrains.Select(row => row with { EnglishName = null })] }).Save(Path.Combine(folder, "terrain.json"));
        var file = Path.Combine(folder, "chapters", "prologue.json");
        var chapter = ChapterData.Load(file);
        (chapter with { Locations = [.. chapter.Locations.Select(place => place with { EnglishName = null })] }).Save(file);

        var screens = Screens;
        foreach (var old in screens.GetChildren())
        {
            old.QueueFree();
        }

        _map = GD.Load<PackedScene>("res://Map/Map.tscn").Instantiate<MapScreen>();
        screens.AddChild(_map);
        _map.Open(folder, "prologue");
        await UntilReady();
        foreach (var (tile, text) in new[] { (SomeWoods, "もり|+20%"), (Wall, "シアルフィ城") })
        {
            _map.Cursor.PlaceAt(tile);
            await Frames(2);
            Check(TerrainText == text, TerrainText);
            CheckStyled(_map.Terrain, text);
        }

        DeleteBrokenData();
    }

    /// <summary>It is written only when what it says changes, however much the mouse moves.</summary>
    private async Task CheckTerrainIsSteady()
    {
        await OpenGame();
        await PointAt(new Mouse(this), SomeWoods);
        var writes = 0;
        var label = LabelsIn(_map.Terrain).First();
        label.Draw += () => writes++;
        for (var i = 0; i < 30; i++)
        {
            await MoveMouse(ScreenPosition(SomeWoods) + new Vector2(i % 5, i % 3), Vector2.One);
            Check(_map.Terrain.Visible && TerrainText == "Woods|+20%");
        }

        Check(writes == 0, $"It was written {writes} times over the same tile");
        for (var i = 0; i < 40; i++)
        {
            await MoveMouse(new Vector2(100 + i * 25, 200 + i * 7), new Vector2(25, 7));
            Check(_map.Terrain.Visible);
        }
    }
}
