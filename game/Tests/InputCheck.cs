using System.Runtime.CompilerServices;
using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;
using Fe4.Game.Map;
using Fe4.Game.Menus;
using Fe4.Game.Play;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Tests;

/// <summary>Plays the map with made-up input and checks where the camera and the cursor end up.</summary>
/// <remarks>
/// Its checks are divided in the parts of CheckParts.cs. <c>tools/check_game.py</c> runs each one in a game of its own, and
/// <c>tools/check_game.py map</c> only one. After <c>--</c>, Godot takes the names of the parts to run, all of them if there are none,
/// or <c>--list</c> to say which there are.
/// </remarks>
public partial class InputCheck : Node
{
    private readonly List<string> _failures = [];
    private int _checks;
    private int _openings;
    private MapScreen _map = null!;

    private MapFrame Frame => _map.Camera.Frame;

    public override async void _Ready()
    {
        var names = OS.GetCmdlineUserArgs();
        if (names is ["--list"])
        {
            GD.Print($"Parts: {string.Join(" ", Parts.Select(part => part.Name))}");
            GetTree().Quit();
            return;
        }

        if (names.FirstOrDefault(name => Parts.All(part => part.Name != name)) is { } unknown)
        {
            GD.PrintErr($"There is no part {unknown}. There are: {string.Join(" ", Parts.Select(part => part.Name))}.");
            GetTree().Quit(1);
            return;
        }

        // After the game. See _afterFrame.
        ProcessPriority = int.MaxValue;
        // The player's own must stay as they are.
        GameSettings.DefaultFile = SettingsFile;
        SaveScreen.Folder = SavesFolder;
        var hasFailed = false;
        foreach (var (name, check) in Parts.Where(part => names.Length == 0 || names.Contains(part.Name)))
        {
            (_checks, _openings) = (0, 0);
            _failures.Clear();
            await CheckPart(check);
            foreach (var failure in _failures)
            {
                GD.PrintErr($"FAILED: {failure}");
            }

            // tools/check_game.py looks for this line, which is only there if the part got to its end.
            GD.Print($"{name}: {_checks} input checks, {_failures.Count} failures.");
            hasFailed |= _failures.Count > 0;
        }

        GetTree().Quit(hasFailed ? 1 : 0);
    }

    private async Task CheckPart(Func<Task> check)
    {
        try
        {
            // Without a screen, the window starts almost without size.
            GetWindow().Size = new Vector2I(1280, 720);
            // They play a lot, and almost nothing depends on how long it takes. What does sets its own.
            Engine.TimeScale = 4;
            DeleteSettings();
            DeleteSaves();
            await check();
        }
        catch (Exception error)
        {
            _failures.Add(error.ToString());
        }

        DeleteSettings();
        DeleteSaves();
        DeleteBrokenData();
    }

    /// <summary>Runs one of the checks of a part, which fails if it checks nothing by itself.</summary>
    private async Task Run(Func<Task> check, [CallerArgumentExpression(nameof(check))] string name = "")
    {
        var before = _checks - _openings;
        await check();
        if (_checks - _openings == before)
        {
            _failures.Add($"{name} checked nothing.");
        }
    }

    private Task Run(Action check, [CallerArgumentExpression(nameof(check))] string name = "") => Run(
        () =>
        {
            check();
            return Task.CompletedTask;
        },
        name);

    private async Task CheckCursorLook()
    {
        // It is closed for 8 ticks and open for 24.
        var seen = new HashSet<bool>();
        for (var i = 0; i < 20; i++)
        {
            await Seconds(0.05);
            seen.Add(_map.Cursor.IsOpen);
        }

        Check(seen.Count == 2);
    }

    private async Task CheckCursorKeys()
    {
        var start = _map.Cursor.Tile;
        await Tap(PhysicalKey(Key.Right));
        Check(_map.Cursor.Tile == start + Vector2I.Right);
        await Tap(PhysicalKey(Key.Up));
        Check(_map.Cursor.Tile == start + new Vector2I(1, -1));

        await Hold(PhysicalKey(Key.Left), 6);
        Check(_map.Cursor.Tile.X == 0);
        Check(Frame.Left == 0);
        await Hold(PhysicalKey(Key.Down), 6);
        Check(_map.Cursor.Tile == new Vector2I(0, 31));
        Check(Math.Abs(Frame.Top + Frame.Height - 512) < 0.01);

        // In the same time it goes farther with the fast button.
        var steps = new List<int>();
        foreach (var fast in new InputEvent?[] { null, PhysicalKey(Key.Shift), new InputEventJoypadButton { ButtonIndex = JoyButton.X } })
        {
            _map.Cursor.PlaceAt(new Vector2I(0, 31));
            if (fast is not null)
            {
                await Send(fast, true);
            }

            await Hold(PhysicalKey(Key.Right), 1);
            steps.Add(_map.Cursor.Tile.X);
            if (fast is not null)
            {
                await Send(fast, false);
            }
        }

        Check(steps[1] > steps[0] * 3 / 2 && steps[2] == steps[1], $"In one second the cursor moves {string.Join(", ", steps)} tiles");
        _map.Cursor.PlaceAt(new Vector2I(0, 31));
    }

    private async Task CheckCameraKeys()
    {
        // The cursor is at the bottom left and comes along when it would be left behind.
        await Hold(PhysicalKey(Key.D), 0.5);
        Check(Frame.Left > 100);
        Check(_map.Cursor.Tile.X * 16 >= Frame.Left);
        await Hold(PhysicalKey(Key.W), 3);
        Check(Frame.Top == 0);
        await Hold(PhysicalKey(Key.A), 3);
        Check(Frame.Left == 0);
    }

    private async Task CheckZoomKeys()
    {
        var zoom = Frame.Zoom;
        await Tap(new InputEventKey { Keycode = Key.Plus });
        Check(Frame.Zoom == zoom + 1);
        await Tap(new InputEventKey { Keycode = Key.Minus });
        Check(Frame.Zoom == zoom);
    }

    private async Task CheckMouse()
    {
        var center = GetViewport().GetVisibleRect().Size / 2;
        await MoveMouse(center, Vector2.One);
        Check(_map.Cursor.Tile == _map.Camera.TileAt(center));

        // A click that barely moves does not drag.
        var left = Frame.Left;
        var tile = _map.Cursor.Tile;
        await Press(MouseButton.Left, center, true);
        await MoveMouse(center + new Vector2(-3, 0), new Vector2(-3, 0));
        Check(!_map.Camera.IsDragging && Frame.Left == left);
        await MoveMouse(center + new Vector2(-150, -90), new Vector2(-147, -90));
        Check(_map.Camera.IsDragging);
        Check(_map.Cursor.Tile == tile);
        Check(Math.Abs(Frame.Left - left - 150.0 / Frame.Zoom) < 1);
        await Press(MouseButton.Left, center, false);
        Check(!_map.Camera.IsDragging);

        // The wheel zooms on the mouse, so the tile under it stays.
        var zoom = Frame.Zoom;
        var point = center + new Vector2(200, 100);
        await MoveMouse(point, Vector2.One);
        tile = _map.Cursor.Tile;
        await Press(MouseButton.WheelUp, point, true);
        await Press(MouseButton.WheelUp, point, false);
        Check(Frame.Zoom == zoom + 1);
        Check(_map.Cursor.Tile == tile);

        // At the edge of the window the camera goes on. Without a screen, the window may not have the focus.
        if (GetWindow().HasFocus())
        {
            left = Frame.Left;
            await MoveMouse(new Vector2(GetViewport().GetVisibleRect().Size.X - 2, center.Y), Vector2.One);
            await Seconds(0.2);
            Check(Frame.Left > left + 20);
            await MoveMouse(new Vector2(2, center.Y), Vector2.One);
            while (Frame.Left > left)
            {
                await Frames(1);
            }

            await MoveMouse(point, Vector2.One);
            tile = _map.Cursor.Tile;
        }
        else
        {
            GD.Print("The edge of the window was not checked: it has no focus.");
        }

        // An arrow takes the cursor from the mouse, and the mouse takes it back.
        await Tap(PhysicalKey(Key.Right));
        Check(_map.Camera.Mouse is null && _map.Cursor.Tile == tile + Vector2I.Right);
        await MoveMouse(point, Vector2.One);
        Check(_map.Cursor.Tile == tile);
    }

    private async Task CheckGamepad()
    {
        var tile = _map.Cursor.Tile;
        await Tap(new InputEventJoypadButton { ButtonIndex = JoyButton.DpadRight });
        Check(_map.Cursor.Tile == tile + Vector2I.Right);
        await Tilt(JoyAxis.LeftX, -1);
        await Frames(2);
        await Tilt(JoyAxis.LeftX, 0);
        await Seconds(0.2);
        Check(_map.Cursor.Tile == tile);

        // A trigger zooms once, however many events it sends.
        var zoom = Frame.Zoom;
        foreach (var value in new[] { 0.3f, 0.6f, 0.8f, 1, 0.7f, 0 })
        {
            await Tilt(JoyAxis.TriggerLeft, value);
        }

        Check(Frame.Zoom == zoom - 1);

        var left = Frame.Left;
        await Tilt(JoyAxis.RightX, 1);
        await Seconds(0.3);
        await Tilt(JoyAxis.RightX, 0);
        Check(Frame.Left > left + 50);
    }

    private async Task CheckUnitPanel()
    {
        // Sigurd starts at (60, 13), near the right side of the map. The mouse takes the cursor to him.
        var sigurd = new Vector2I(60, 13);
        _map.Camera.Follow(sigurd.X * MapFrame.TileSize, sigurd.Y * MapFrame.TileSize);
        await MoveMouse(ScreenPosition(sigurd), Vector2.One);
        Check(_map.Cursor.Tile == sigurd);
        Check(_map.Panel.Visible);
        Check(PanelText == "Sigurd|Knight Lord|Lv 5|HP 35/35");
        Check(_map.Panel.GetGlobalRect().Position.X < 100);

        await Tap(PhysicalKey(Key.Down));
        Check(_map.Cursor.Tile == sigurd + Vector2I.Down);
        Check(!_map.Panel.Visible);
        await Tap(PhysicalKey(Key.Up));
        Check(_map.Panel.Visible);

        // On the left half of the screen, the panel goes to the right.
        var gerrard = new Vector2I(5, 13);
        _map.Camera.Follow(gerrard.X * MapFrame.TileSize, gerrard.Y * MapFrame.TileSize);
        await MoveMouse(ScreenPosition(gerrard), Vector2.One);
        Check(PanelText == "Gerrard|Fighter|Lv 20|HP 55/55");
        var screen = GetViewport().GetVisibleRect().Size;
        var panel = _map.Panel.GetGlobalRect();
        Check(panel.End.X > screen.X - 100 && panel.End.X <= screen.X && panel.End.Y <= screen.Y);

        // The panel does not keep the mouse from the map. It hides when the mouse leaves the unit, so its place is what counts.
        var point = panel.GetCenter();
        await MoveMouse(point, Vector2.One);
        Check(_map.Cursor.Tile == _map.Camera.TileAt(point));
        await MoveMouse(ScreenPosition(gerrard), Vector2.One);
        await Press(MouseButton.Left, point, true);
        await MoveMouse(point + new Vector2(-50, 0), new Vector2(-50, 0));
        Check(_map.Camera.IsDragging);
        await Press(MouseButton.Left, point, false);
    }

    private async Task CheckPanelWithoutEnglishNames()
    {
        // As older files had them, without the English names of the classes.
        var data = GameData.Load(DataFolder);
        var japaneseClasses = data with { Classes = [.. data.Classes.Select(row => row with { EnglishName = null })] };
        await CheckPanelWith(japaneseClasses, "Sigurd|ロードナイト|Lv 5|HP 35/35", "Gerrard|アクスファイター|Lv 20|HP 55/55");

        // As the extractor leaves them with only the Japanese ROM.
        var japanese = japaneseClasses with { Characters = [.. data.Characters.Select(row => row with { EnglishName = null })] };
        await CheckPanelWith(japanese, "シグルド|ロードナイト|Lv 5|HP 35/35", "ゲラルド|アクスファイター|Lv 20|HP 55/55");
        CheckJapaneseFont(data);
    }

    private void CheckJapaneseFont(GameData data)
    {
        // Checking Label.Text alone would pass even if the player saw boxes.
        var japanese = GD.Load<FontFile>("res://Fonts/NotoSansJP-Regular.otf");
        // The name and the class.
        foreach (var label in LabelsIn(_map.Panel).Take(2))
        {
            var fonts = label.GetThemeFont("font").GetRids();
            Check(fonts[0] == ThemeDB.FallbackFont.GetRids()[0]);
            Check(fonts.Contains(japanese.GetRids()[0]));
            label.SetGameText("Knight Lord");
            Check(label.GetThemeFont("font") == ThemeDB.FallbackFont);
        }

        var names = data.Characters.Select(row => row.JapaneseName)
            .Concat(data.Classes.Select(row => row.JapaneseName))
            .Concat(data.Items.Select(row => row.JapaneseName))
            .Concat(data.Items.Select(row => row.JapaneseDescription ?? ""))
            .Concat(SkillTexts.Skills.Select(row => row.Japanese))
            .Append("áéíóúüñÁÉÍÓÚÜÑ¿¡");
        foreach (var rune in string.Concat(names).EnumerateRunes().Distinct())
        {
            Check(japanese.HasChar(rune.Value), $"Noto Sans JP is missing U+{rune.Value:X4}. Check the bundled font.");
        }
    }

    private async Task CheckMenuFonts()
    {
        Check(LabelText.FontFor("Turn 1\nPlayer phase") == ThemeDB.FallbackFont);

        const string reason = "シグルド has already acted this turn";
        var menu = new ChoiceMenu([new Choice("First", () => { }), new Choice("Second", () => { }, Problem: reason)]);
        _map.Interface.AddChild(menu);
        menu.PlaceAt(Vector2.Zero);
        await Frames(3);
        var original = menu.GetGlobalRect();
        menu.Move(1);
        await Frames(3);
        Check(MenuText.EndsWith(reason));
        Check(menu.GetGlobalRect() == original);
        menu.Move(-1);
        await Frames(3);
        Check(menu.GetGlobalRect() == original);
        menu.Free();
    }

    private async Task CheckPanelWith(GameData data, string sigurd, string gerrard)
    {
        var sprites = Path.Combine(DataFolder, "map-sprites");
        var chapter = ChapterData.Load(Path.Combine(DataFolder, "chapters", "prologue.json"));
        var map = BattleMap.From(MapData.Load(Path.Combine(DataFolder, "maps", "prologue")));
        var setup = new BattleSetup(data, HolyBloodData.Load(Path.Combine(DataFolder, "holy-blood.json")));
        _map.Units.Show(setup.Start(chapter, map), MapSpriteData.Load(sprites), sprites);
        foreach (var (tile, text) in new[] { (new Vector2I(60, 13), sigurd), (new Vector2I(5, 13), gerrard) })
        {
            _map.Camera.Follow(tile.X * MapFrame.TileSize, tile.Y * MapFrame.TileSize);
            await MoveMouse(ScreenPosition(tile), Vector2.One);
            Check(PanelText == text);
        }
    }

    /// <summary>Attacks, moves again, waits and ends the turn, with one device from beginning to end.</summary>
    private async Task CheckTurn(Device device)
    {
        await OpenGame();
        Check(_map.Battle.State.Turn == 1 && _map.Battle.State.ActiveArmy == 0);

        // The enemy, without choosing a tile before.
        await device.Choose(Sigurd);
        Check(_map.Battle.Step == BattleStep.Moving && _map.Range.HasRange);
        await device.Choose(Barbarian);
        Check(_map.Battle.Step == BattleStep.Forecast);
        // What Fe4.Core forecasts from the tile that takes the least movement.
        Check(_map.Units.GhostTile == new Vector2I(51, 13));
        Check(ForecastText.StartsWith("Verdane|Barbarian  Lv 1|Iron axe|HP|36|Might|19|Defense|5|Hit|25|"));
        Check(ForecastText.EndsWith("Steel sword|›|HP|35|Might|24|Defense|9|Hit|100|Attack|Back"));
        Check(_map.Battle.State.Unit(0).Position == new Tile(60, 13));
        await device.Confirm(Barbarian);
        await UntilReady();
        var sigurd = _map.Battle.State.Unit(0);
        Check(sigurd is { Position: { X: 51, Y: 13 }, Experience: > 0, HasActed: false });
        Check(_map.Battle.State.UnitAt(new Tile(51, 14)) is null && _map.Units.At(Barbarian) is null);

        // Sigurd is a rider, so he moves again.
        Check(_map.Battle.Step == BattleStep.Moving);
        await device.Choose(new Vector2I(52, 13));
        await UntilReady();
        Check(MenuText == "Wait|Equip");
        await device.ChooseOption("Wait");
        await UntilReady();
        Check(_map.Battle.State.Unit(0) is { Position: { X: 52, Y: 13 }, HasActed: true });
        Check(_map.Units.Of(0).IsGray && _map.Units.Of(0).Tile == new Vector2I(52, 13));

        // Noish only moves.
        await device.Choose(new Vector2I(59, 12));
        await device.Choose(new Vector2I(58, 12));
        await UntilReady();
        await device.ChooseOption("Wait");
        await UntilReady();
        Check(_map.Battle.State.UnitAt(new Tile(58, 12)) is { HasActed: true });

        await device.OpenMapMenu();
        Check(MenuText == $"{MapMenu}| ");
        await device.ChooseOption("End turn");
        await UntilReady();
        Check(_map.Battle.State.Turn == 2 && _map.Battle.State.ActiveArmy == 0);
        Check(_map.Battle.State.Units.All(unit => !unit.HasActed) && !_map.Units.Of(0).IsGray);
        Check(_map.Battle.Step == BattleStep.Free);

        // The enemies have had their turn. One raids the village it starts on, and the others leave their tiles.
        var village = _map.Battle.State.Locations.Single(place => (place.X, place.Y) == (49, 7));
        Check(_map.Battle.State.GoldLeft[village.Id] == village.Gold - 500);
        Check(_map.Battle.State.UnitAt(new Tile(43, 26)) is null && _map.Units.At(new Vector2I(43, 26)) is null);
        // The events took the castle of Yngvi, whose guard left, and brought two friends.
        Check(_map.Battle.State.UnitAt(new Tile(33, 23))?.Character.Id == 65);
        Check(new[] { 7, 77 }.All(gone => _map.Battle.State.Units.All(unit => unit.Character.Id != gone)));
        Check(_map.Units.At(new Vector2I(44, 3))?.Unit.Character.Id == 10 && _map.Units.At(new Vector2I(43, 3))?.Unit.Character.Id == 14);
        Check(_map.Battle.State.Units.All(unit => _map.Units.Of(unit.Id).Tile == new Vector2I(unit.Position.X, unit.Position.Y)));
        Check(_map.Units.GetChildCount() == _map.Battle.State.Units.Length);
    }

    private async Task CheckRoute()
    {
        await OpenGame();
        var mouse = new Mouse(this);
        await mouse.Choose(Sigurd);
        await mouse.Point(new Vector2I(57, 13));
        Check(_map.Range.Route.SequenceEqual([new(60, 13), new(59, 13), new(58, 13), new(57, 13)]));
        // Over an enemy, it goes to where the attack would be from.
        await mouse.Point(Barbarian);
        Check(_map.Range.Route[^1] == new Tile(51, 13));
        // Out of reach.
        await mouse.Point(new Vector2I(47, 5));
        Check(_map.Range.Route.Count == 0);
        await mouse.Choose(new Vector2I(47, 5));
        Check(_map.Battle.Step == BattleStep.Moving);
        // The gate of the home castle, to go in or guard.
        Check(_map.Range.IsMarkedToMove(new Tile(60, 12)) && _map.Range.IsMarkedToMove(new Tile(60, 14)));
        await mouse.Point(HomeGate);
        Check(_map.Range.Route[^1] == new Tile(60, 12));
        await mouse.Back();
        Check(_map.Battle.Step == BattleStep.Free && !_map.Range.HasRange);
    }

    private async Task CheckClassicAttack()
    {
        await OpenGame();
        var keyboard = new Keyboard(this);
        // To the woods, from where the enemy cannot hit him.
        await keyboard.Choose(Sigurd);
        await keyboard.Choose(new Vector2I(52, 14));
        await UntilReady();
        Check(_map.Units.Of(0).Tile == new Vector2I(52, 14));
        Check(_map.Battle.State.Unit(0).Position == new Tile(60, 13));
        Check(MenuText == "Attack|Wait|Equip");
        var menu = _map.Interface.GetChildren().OfType<ChoiceMenu>().Single(window => window.Visible);
        Check(!menu.GetGlobalRect().Intersects(_map.PlaceOf(Barbarian)) && !menu.GetGlobalRect().Intersects(_map.PlaceOf(new Vector2I(52, 14))));
        await keyboard.ChooseOption("Attack");
        Check(MenuText == "Steel sword|50|Iron lance|50");
        await Tap(PhysicalKey(Key.Down));
        Check(TextOf<WeaponWindow>() == "Might|26|▲|Hit|102|Avoid|27|▼");
        // Back from the list, the unit stays where it went.
        await keyboard.Back();
        Check(MenuText == "Attack|Wait|Equip" && _map.Units.Of(0).Tile == new Vector2I(52, 14));
        await keyboard.ChooseOption("Attack");
        await Tap(PhysicalKey(Key.Down));
        await keyboard.Accept();
        Check(_map.Battle.Step == BattleStep.Forecast);
        Check(ForecastText.Contains("Hit|53|") && ForecastText.Contains("Iron lance|›|HP|35|Might|26|"));
        // One step back is the menu, as in the original.
        await keyboard.Back();
        Check(MenuText == "Attack|Wait|Equip");
        await keyboard.ChooseOption("Attack");
        await keyboard.ChooseOption("Steel sword");
        Check(ForecastText.Contains("Hit|0|"));
        await keyboard.Accept();
        // Sigurd is right next to the enemy, and the damage does not cover him.
        Label? damage = null;
        for (var i = 0; damage is null && i < 200; i++)
        {
            await Frames(1);
            damage = _map.Interface.GetChildren().OfType<Label>().FirstOrDefault(label => label.Text.StartsWith('−'));
        }

        await Frames(1);
        Check(damage?.GetGlobalRect().Intersects(_map.PlaceOf(new Vector2I(52, 14))) == false);
        await UntilReady();
        Check(_map.Battle.State.Unit(0) is { Hp: 35, Experience: > 0 });
    }

    private async Task CheckCanceling()
    {
        await OpenGame();
        var before = _map.Battle.State;
        foreach (var device in new Device[] { new Mouse(this), new Keyboard(this), new Gamepad(this) })
        {
            await device.Choose(Sigurd);
            await device.Choose(new Vector2I(57, 13));
            await UntilReady();
            Check(_map.Units.Of(0).Tile == new Vector2I(57, 13));
            await device.Back();
            Check(_map.Units.Of(0).Tile == Sigurd && _map.Battle.Step == BattleStep.Moving && _map.Range.HasRange);
            await device.Choose(Barbarian);
            await device.Back();
            Check(_map.Battle.Step == BattleStep.Moving && _map.Units.GhostTile is null);
            await device.Back();
            Check(_map.Battle.Step == BattleStep.Free);
            await device.OpenMapMenu();
            await device.Back();
            Check(_map.Battle.Step == BattleStep.Free);
            Check(ReferenceEquals(before, _map.Battle.State));
        }

        // A click out of the windows also goes back, for screens without a second button.
        var mouse = new Mouse(this);
        await mouse.Choose(Sigurd);
        await mouse.Choose(Barbarian);
        await mouse.Choose(new Vector2I(51, 17));
        Check(_map.Battle.Step == BattleStep.Moving);
        await mouse.Back();

        // Dragging the map does not choose anybody.
        await mouse.Point(Sigurd);
        var place = ScreenPosition(Sigurd);
        await Press(MouseButton.Left, place, true);
        await MoveMouse(place + new Vector2(-40, 0), new Vector2(-40, 0));
        await MoveMouse(place, new Vector2(40, 0));
        await Press(MouseButton.Left, place, false);
        Check(_map.Battle.Step == BattleStep.Free);
    }

    /// <summary>The second move cannot be left undone.</summary>
    private async Task CheckCanto()
    {
        await OpenGame();
        var keyboard = new Keyboard(this);
        await keyboard.Choose(Sigurd);
        await keyboard.Choose(Barbarian);
        // To the other weapon and back.
        await Tap(PhysicalKey(Key.Right));
        Check(ForecastText.Contains("Iron lance"));
        await Tap(PhysicalKey(Key.Left));
        Check(ForecastText.Contains("Steel sword"));
        await keyboard.Accept();
        await UntilReady();
        await keyboard.Back();
        Check(MenuText == "Wait|Equip");
        await keyboard.Back();
        Check(_map.Battle.Step == BattleStep.Moving);
        await keyboard.Choose(new Vector2I(50, 13));
        await UntilReady();
        await keyboard.Back();
        Check(_map.Units.Of(0).Tile == new Vector2I(51, 13) && _map.Battle.Step == BattleStep.Moving);
        await keyboard.Choose(new Vector2I(51, 13));
        await UntilReady();
        await keyboard.ChooseOption("Wait");
        await UntilReady();
        Check(_map.Battle.State.Unit(0) is { Position: { X: 51, Y: 13 }, HasActed: true });
    }

    /// <summary>Goes through the units that can still act without the arrows, and does nothing when none is left.</summary>
    private async Task CheckJumps()
    {
        await OpenGame();
        var (keyboard, mouse) = (new Keyboard(this), new Mouse(this));
        var start = _map.Battle.State;
        var (sigurd, noish, alec, arden) = (new Vector2I(60, 13), new Vector2I(59, 12), new Vector2I(61, 12), Post);
        InputEvent tab = PhysicalKey(Key.Tab);
        var shiftTab = new InputEventKey { PhysicalKeycode = Key.Tab, ShiftPressed = true };
        var (left, right) = (JoyButton.LeftShoulder, JoyButton.RightShoulder);
        foreach (var (next, previous) in new (InputEvent, InputEvent)[]
            {
                (tab, shiftTab),
                (PhysicalKey(Key.E), PhysicalKey(Key.Q)),
                (new InputEventJoypadButton { ButtonIndex = right }, new InputEventJoypadButton { ButtonIndex = left }),
            })
        {
            // The mouse is far from them, and must not take the cursor back.
            Restart(start);
            await mouse.Point(new Vector2I(5, 13));
            foreach (var tile in new[] { sigurd, noish, alec, arden, sigurd })
            {
                await Tap(next);
                Check(_map.Cursor.Tile == tile && _map.Battle.Step == BattleStep.Free);
                Check(GetViewport().GetVisibleRect().Encloses(_map.PlaceOf(tile)));
            }

            foreach (var tile in new[] { arden, alec, noish })
            {
                await Tap(previous);
                Check(_map.Cursor.Tile == tile);
            }
        }

        // From the unit under the cursor, and otherwise from the last one, which chooses it too.
        Restart(start);
        await mouse.Point(alec);
        await Tap(tab);
        Check(_map.Cursor.Tile == arden);
        await keyboard.Choose(noish);
        await Tap(tab);
        Check(_map.Cursor.Tile == noish && _map.Battle.Step == BattleStep.Moving);
        await keyboard.Back();
        await keyboard.Point(new Vector2I(57, 14));
        await Tap(tab);
        Check(_map.Cursor.Tile == alec);

        // Neither who has acted nor who is inside, but the castle if someone there can act. Accept opens it.
        Restart(start.With(start.Unit(0) with { HasActed = true }).With(Home(start.Unit(1))).With(Home(start.Unit(2))));
        foreach (var tile in new[] { arden, HomeGate, arden, HomeGate })
        {
            await Tap(tab);
            Check(_map.Cursor.Tile == tile);
        }

        await keyboard.Accept();
        Check(_map.Battle.Step == BattleStep.Castle);
        await Tap(tab);
        Check(_map.Battle.Step == BattleStep.Castle && Castle.Seat == 5);
        await keyboard.Back();

        // Back from the castle, also after moving the cursor away.
        await keyboard.Point(new Vector2I(57, 14));
        await Tap(shiftTab);
        Check(_map.Cursor.Tile == arden);

        // Who goes into the castle leaves the cursor at the gate, and the next one is the one after them.
        Restart(start);
        await keyboard.Choose(noish);
        await keyboard.Choose(HomeGate);
        await UntilReady();
        await keyboard.ChooseOption("Enter");
        await UntilReady();
        Check(_map.Battle.State.Unit(1).InsideCastle == 0 && _map.Cursor.Tile == HomeGate);
        await Tap(tab);
        Check(_map.Cursor.Tile == alec);

        // The same goes for who guards from inside.
        var away = start.Unit(ArdenId) with { Position = new Tile(57, 14) };
        Restart(start.With(away).With(Home(start.Unit(1))));
        await keyboard.Choose(HomeGate);
        await keyboard.ChooseSeat(5);
        await keyboard.ChooseCommand("Guard");
        await keyboard.ChooseOption("Wait");
        await UntilReady();
        Check(_map.Battle.State.Unit(1) is { InsideCastle: null, HasActed: true });
        await Tap(tab);
        Check(_map.Cursor.Tile == alec);

        // Without the arrows, everybody waits. Then there is nowhere to go, and the next turn starts from the first one.
        Restart(start.With(start.Unit(ArdenId) with { HasActed = true }));
        foreach (var id in new[] { 0, 1, 2 })
        {
            await Tap(tab);
            Check(_map.Cursor.Tile == VectorOf(_map.Battle.State.Unit(id).Position));
            await keyboard.Accept();
            await keyboard.Accept();
            await UntilReady();
            await keyboard.ChooseOption("Wait");
            await UntilReady();
            Check(_map.Battle.State.Unit(id).HasActed);
        }

        await keyboard.Point(new Vector2I(57, 14));
        foreach (var key in new[] { tab, shiftTab, PhysicalKey(Key.E), PhysicalKey(Key.Q) })
        {
            await Tap(key);
            Check(_map.Cursor.Tile == new Vector2I(57, 14) && _map.Battle.Step == BattleStep.Free);
        }

        await Tap(new InputEventJoypadButton { ButtonIndex = JoyButton.Start });
        Check(MenuText == $"{MapMenu}| ");
        await keyboard.Back();
        await Tap(PhysicalKey(Key.M));
        Check(MenuText == $"{MapMenu}| ");
        await Tap(tab);
        Check(MenuText == $"{MapMenu}| ");
        await keyboard.ChooseOption("End turn");
        await UntilReady();
        await keyboard.Point(new Vector2I(57, 14));
        await Tap(tab);
        Check(_map.Battle.State.Turn == 2 && _map.Cursor.Tile == sigurd);
    }

    private async Task CheckOptions()
    {
        await OpenGame();
        var keyboard = new Keyboard(this);
        await Tap(PhysicalKey(Key.M));
        await keyboard.ChooseOption("Options");
        Check(MenuText == OptionsText());
        await keyboard.ChooseOption("Forecast");
        await keyboard.ChooseOption("Damage and HP left");
        await keyboard.ChooseOption("Castle");
        await keyboard.ChooseOption("Text speed");
        Check(MenuText == OptionsText("At the bottom", "On", "Over the map", "Fast"));
        await keyboard.Back();
        Check(MenuText == MapMenu);

        // They are still there the next time.
        await OpenGame();
        await keyboard.Choose(Sigurd);
        await keyboard.Choose(Barbarian);
        Check(ForecastText.StartsWith("HP|Might|Defense|Hit|Damage|"));
        Check(ForecastText.Contains("Steel sword|›|35 → 25|24|9|100|19 ×2|"));
        Check(ForecastText.Contains("Verdane|Iron axe|36 → 0|19|5|25|10|"));
        await keyboard.Back();
        await keyboard.Back();
        await keyboard.Choose(CastleWall);
        Check(MenuText == "Nobody is inside");
        DeleteSettings();
    }

    private async Task CheckLooking()
    {
        await OpenGame();
        var mouse = new Mouse(this);
        await mouse.Choose(Barbarian);
        Check(_map.Battle.Step == BattleStep.Looking && _map.Range.HasRange);
        await mouse.Back();
        Check(_map.Battle.Step == BattleStep.Free && !_map.Range.HasRange);

        // Arden is inside the castle, with nowhere to go, so what he can do is asked right away.
        await mouse.Choose(Post);
        Check(_map.Battle.Step == BattleStep.Menu && MenuText == "Sortie|Wait|Enter");
        await mouse.Back();
        Check(_map.Battle.Step == BattleStep.Free);
        await mouse.Choose(Post);
        await mouse.ChooseOption("Wait");
        await UntilReady();
        await mouse.Choose(new Vector2I(60, 10));
        Check(_map.Battle.Step == BattleStep.Free);
    }

    /// <summary>In full screen, the farthest zoom leaves a bar above the map and another below. Nothing can be chosen there.</summary>
    private async Task CheckBars()
    {
        GetWindow().Size = new Vector2I(1920, 1020);
        await OpenGame();
        var mouse = new Mouse(this);
        var minus = new InputEventKey { Keycode = Key.Minus };
        while (Frame.Zoom > Frame.MinZoom)
        {
            await Tap(minus);
        }

        Check(Frame.Zoom == 2 && Frame.Top >= 0);
        GetWindow().Size = new Vector2I(1920, 1080);
        await Frames(2);
        Check(Frame.Zoom == 2 && Frame.Top == -14);
        await Tap(minus);
        Check(Frame.Zoom == 2);

        // Someone in the first row, right below the bar.
        var top = new Vector2I(30, 0);
        var state = _map.Battle.State;
        Restart(state.With(state.Unit(0) with { Position = new Tile(top.X, top.Y) }));
        await mouse.Point(top);
        var scale = GetViewport().GetFinalTransform().Scale;
        var place = _map.PlaceOf(top);
        Check(Math.Abs(place.Position.Y * scale.Y - 28) < 0.01 && Math.Abs(place.Size.Y * scale.Y - 32) < 0.01);
        var bar = new Vector2(place.GetCenter().X, place.Position.Y / 2);
        await ClickAt(bar, MouseButton.Left);
        // The cursor goes to the nearest tile, but the click does not choose who is there.
        Check(_map.Cursor.Tile == top && _map.Battle.Step == BattleStep.Free);
        await ClickAt(bar, MouseButton.Right);
        Check(_map.Battle.Step == BattleStep.Free);

        await mouse.Choose(top);
        Check(_map.Battle.Step == BattleStep.Moving);
        await ClickAt(bar, MouseButton.Left);
        Check(_map.Battle.Step == BattleStep.Moving);
        await mouse.Back();

        // A click away from a menu closes it, and so does one while looking at someone.
        await mouse.OpenMapMenu();
        Check(_map.Battle.Step == BattleStep.Menu);
        await ClickAt(bar, MouseButton.Left);
        Check(_map.Battle.Step == BattleStep.Free);
        await mouse.Choose(Barbarian);
        Check(_map.Battle.Step == BattleStep.Looking);
        await ClickAt(bar, MouseButton.Left);
        Check(_map.Battle.Step == BattleStep.Free && !_map.Range.HasRange);

        // The keys reach both ends of the map.
        await Hold(PhysicalKey(Key.Up), 4);
        await Hold(PhysicalKey(Key.Left), 6);
        Check(_map.Cursor.Tile == Vector2I.Zero && Frame.Left == 0 && Frame.Top == -14);
        await Hold(PhysicalKey(Key.Down), 4);
        await Hold(PhysicalKey(Key.Right), 6);
        Check(_map.Cursor.Tile == new Vector2I(63, 31) && Frame.Left == 64 && Frame.Top == -14);
        GetWindow().Size = new Vector2I(1280, 720);

        async Task ClickAt(Vector2 point, MouseButton button)
        {
            await MoveMouse(point, Vector2.One);
            await Press(button, point, true);
            await Press(button, point, false);
        }
    }

    /// <summary>Visits a village and takes a castle. The way there is long, so whoever goes starts next to them.</summary>
    private async Task CheckPlaces(Device device)
    {
        await OpenGame();
        var state = _map.Battle.State;
        var village = state.Locations.First(place => place.Kind == LocationKind.Village);
        var door = BattleState.EntranceOf(village);
        var evans = state.Locations.Last(place => place.Kind == LocationKind.Castle);
        // Chalphy is the player's; Yngvi, an ally's, and Evans, an enemy's.
        var banners = state.Locations.Where(place => place.Kind == LocationKind.Castle).Select(castle => castle.Banner!).ToArray();
        Check(banners.Select(BannerTile).SequenceEqual([banners[0].Own, banners[1].Allied, banners[2].Enemy]));
        var gate = BattleState.EntranceOf(evans);
        // Nobody else is near, not even the guard of the castle. One of its army is far, to see it leave.
        var foe = state.Units.Where(unit => unit.Army == state.CastleOwners[evans.Id])
            .MaxBy(unit => Math.Min(unit.Position.DistanceTo(gate), unit.Position.DistanceTo(door)))!;
        var units = state.Units.Where(unit => unit.Army == ChapterData.PlayerArmy || unit == foe).Select(unit => unit.Id switch
        {
            0 => unit with { Position = gate with { Y = gate.Y + 1 } },
            1 => unit with { Position = door with { Y = door.Y + 1 } },
            _ => unit,
        });
        Restart(state.WithUnits(units));

        var noish = _map.Battle.State.Unit(1);
        await device.Choose(VectorOf(noish.Position));
        await device.Choose(VectorOf(door));
        await UntilReady();
        Check(MenuText == "Visit|Wait");
        await device.ChooseOption("Visit");
        await UntilReady();
        Check(_map.Battle.State.Unit(1) is { HasActed: true } visitor && visitor.Gold == noish.Gold + 5000);
        Check(!_map.Battle.State.IsOpenVillage(village) && _map.Units.Of(1).Tile == VectorOf(door));

        await device.Choose(VectorOf(gate) + Vector2I.Down);
        await device.Choose(VectorOf(gate));
        await UntilReady();
        Check(MenuText == "Seize|Wait|Equip");
        await device.ChooseOption("Seize");
        HashSet<int> before = [];
        for (var i = 0; _map.Units.Has(foe.Id) && i < 1000; i++)
        {
            before.Add(BannerTile(banners[2]));
            await Frames(1);
        }

        Check(before.SetEquals([banners[2].Enemy]) && !_map.Units.Has(foe.Id) && BannerTile(banners[2]) == banners[2].Own);
        await UntilReady();
        Check(_map.Battle.State.CastleOwners[evans.Id] == ChapterData.PlayerArmy);
        Check(banners.Select(BannerTile).SequenceEqual([banners[0].Own, banners[1].Allied, banners[2].Own]));
        Check(_map.Battle.State.Outcome == BattleOutcome.Won && TextOf<MessageWindow>() == "Chapter complete");
    }

    /// <summary>Returns the number of the tile that is drawn where a castle has its banner. None of them moves.</summary>
    private int BannerTile(CastleBanner banner)
    {
        var place = _map.View.GetCellAtlasCoords(new Vector2I(banner.X, banner.Y));
        return place.Y * 32 + place.X;
    }

    /// <summary>Goes in and out of the home castle, and guards it, with one device from beginning to end.</summary>
    private async Task CheckCastle(Device device)
    {
        await OpenGame();
        // Whoever guards can also go out.
        await device.Choose(Post);
        await device.ChooseOption("Sortie");
        Check(_map.Battle.Step == BattleStep.Moving && _map.Units.Of(ArdenId).Tile == HomeGate);
        await device.Back();
        Check(MenuText == "Sortie|Wait|Enter" && _map.Units.Of(ArdenId).Tile == Post);
        await device.ChooseOption("Sortie");
        await device.Choose(new Vector2I(60, 14));
        await UntilReady();
        await device.ChooseOption("Wait");
        await UntilReady();
        Check(_map.Battle.State.Unit(ArdenId) is { HasActed: true, Position: { X: 60, Y: 14 } });
        CheckThatTheMapIsRight();

        // His place is free. If Alec does not take it after all, he is where he was.
        await device.Choose(new Vector2I(61, 12));
        await device.Choose(HomeGate);
        await UntilReady();
        await device.ChooseOption("Guard");
        Check(MenuText == "Wait" && _map.Units.Of(2).Tile == Post);
        await device.Back();
        Check(_map.Battle.Step == BattleStep.Free && _map.Units.Of(2).Tile == new Vector2I(61, 12));

        // If he does, he does not walk again.
        await device.Choose(new Vector2I(61, 12));
        await device.Choose(HomeGate);
        await UntilReady();
        await device.ChooseOption("Guard");
        var walks = 0;
        void CountWalks() => walks += _map.Units.Of(2).IsWalking ? 1 : 0;
        GetTree().ProcessFrame += CountWalks;
        await device.ChooseOption("Wait");
        await UntilReady();
        GetTree().ProcessFrame -= CountWalks;
        Check(walks == 0 && _map.Units.Of(2).Tile == Post);
        Check(_map.Battle.State.Unit(2) is { HasActed: true, Position: { X: 60, Y: 10 } });

        await OpenGame();
        await EnterAll(device);

        // Those who have acted say so, and can only be looked at.
        await device.Choose(CastleWall);
        Check(_map.Battle.Step == BattleStep.Castle && Castle.Seat == 1);
        await device.ChooseSeat(5);
        Check(Castle is { Seat: 5, SelectedCommand: "Status", Message: "Noish has already acted this turn" });
        Check(TextOf<CastleScreen>().EndsWith("|HP 32/32|Status"));
        Check(TextOf<CastleScreen>().StartsWith("Home castle|Noish has already acted this turn|Back|Sigurd|HP 35/35|Arden|HP 36/36|Noish|"));
        await device.LeaveCastle();
        Check(_map.Battle.Step == BattleStep.Free);
        await EndTurn(device);

        // Noish goes out, and back in by canceling.
        await device.Choose(HomeGate);
        await device.ChooseSeat(5);
        Check(Castle.IsChoosingCommand && TextOf<CastleScreen>().EndsWith("|Town|Sortie|Guard|Staff|Give|Status"));
        await device.ChooseCommand("Sortie");
        Check(_map.Battle.Step == BattleStep.Moving && _map.Units.Of(1).Tile == HomeGate);
        await device.Choose(HomeGate);
        await UntilReady();
        await device.ChooseOption("Guard");
        await device.Back();
        Check(_map.Battle.Step == BattleStep.Moving && _map.Units.Of(1).Tile == HomeGate);
        await device.Choose(new Vector2I(57, 13));
        await UntilReady();
        await device.Back();
        Check(_map.Battle.Step == BattleStep.Moving && _map.Units.Of(1).Tile == HomeGate);
        await device.Back();
        Check(_map.Battle.Step == BattleStep.Castle && Castle.Seat == 5 && !_map.Units.Has(1));

        // Arden guards from inside. After that, nobody else can.
        await device.ChooseSeat(4);
        await device.ChooseCommand("Guard");
        Check(MenuText == "Wait" && _map.Units.Of(ArdenId).Tile == Post);
        await device.Back();
        Check(_map.Battle.Step == BattleStep.Castle && Castle.Seat == 4 && !_map.Units.Has(ArdenId));
        await device.ChooseSeat(4);
        await device.ChooseCommand("Guard");
        await device.ChooseOption("Wait");
        await UntilReady();
        Check(_map.Battle.State.Unit(ArdenId) is { InsideCastle: null, HasActed: true, Position: { X: 60, Y: 10 } });
        Check(_map.Units.Of(ArdenId).Tile == Post);
        await device.Choose(HomeGate);
        await device.ChooseSeat(5);
        await device.ChooseCommand("Guard");
        Check(_map.Battle.Step == BattleStep.Castle && Castle.Message == "Arden already guards the castle");
        await device.ChooseCommand("Sortie");
        await device.Choose(new Vector2I(57, 13));
        await UntilReady();
        await device.ChooseOption("Wait");
        await UntilReady();
        Check(_map.Battle.State.Unit(1) is { InsideCastle: null, HasActed: true, Position: { X: 57, Y: 13 } });
        Check(_map.Units.Of(1) is { IsGray: true, Tile: { X: 57, Y: 13 } });
        CheckThatTheMapIsRight();
    }

    /// <summary>The same castle, in the window over the map.</summary>
    private async Task CheckCastleWindow(Device device)
    {
        await OpenGame();
        await device.OpenMapMenu();
        await device.ChooseOption("Options");
        await device.ChooseOption("Castle");
        await device.Back();
        await device.Back();
        await EnterAll(device);
        await device.Choose(HomeGate);
        Check(MenuText.StartsWith("Sigurd|HP 35/35|Arden|HP 36/36|Noish|HP 33/33|Alec|HP 32/32|Sigurd has already acted this turn"));
        await device.ChooseOption("Noish");
        Check(MenuText.EndsWith("|Noish has already acted this turn|Status"));
        await device.Back();
        await device.Back();
        Check(_map.Battle.Step == BattleStep.Free);
        await EndTurn(device);

        await device.Choose(HomeGate);
        await device.ChooseOption("Noish");
        Check(MenuText.EndsWith("|Town|Sortie|Guard|Staff|Give|Status| "));
        await device.Back();
        Check(MenuText == "Sigurd|HP 35/35|Arden|HP 36/36|Noish|HP 33/33|Alec|HP 32/32");
        // The same buttons as in the other view.
        foreach (var (previous, next) in new InputEvent[][]
            {
                [PhysicalKey(Key.Q), PhysicalKey(Key.E)],
                [new InputEventJoypadButton { ButtonIndex = JoyButton.LeftShoulder }, new InputEventJoypadButton { ButtonIndex = JoyButton.RightShoulder }],
            }.Select(pair => (pair[0], pair[1])))
        {
            Check(OpenedMenu.SelectedText == "Noish");
            await Tap(next);
            Check(OpenedMenu.SelectedText == "Alec");
            await Tap(previous);
        }

        await device.ChooseOption("Arden");
        await device.ChooseOption("Guard");
        await device.ChooseOption("Wait");
        await UntilReady();
        Check(_map.Battle.State.Unit(ArdenId) is { InsideCastle: null, HasActed: true, Position: { X: 60, Y: 10 } });
        await device.Choose(HomeGate);
        await device.ChooseOption("Noish");
        await device.ChooseOption("Guard");
        Check(_map.Battle.Step == BattleStep.Menu && MenuText.EndsWith("|Arden already guards the castle"));
        await device.ChooseOption("Sortie");
        await device.Back();
        Check(MenuText == "Sigurd|HP 35/35|Noish|HP 33/33|Alec|HP 32/32" && !_map.Units.Has(1));
        Check(!_map.Range.HasRange && _map.Range.Route.Count == 0);
        DeleteSettings();
    }

    /// <summary>The seats one by one, and what only a mouse or only buttons can do.</summary>
    private async Task CheckCastleKeys()
    {
        await OpenGame();
        var (keyboard, mouse) = (new Keyboard(this), new Mouse(this));
        await EnterAll(keyboard);
        await EndTurn(keyboard);
        await keyboard.Choose(HomeGate);
        Check(Castle.Seat == 1);
        // It stops at the edges, and goes through the empty ones.
        await Tap(PhysicalKey(Key.Up));
        Check(Castle.Seat == 1);
        await Tap(PhysicalKey(Key.Right));
        await Tap(PhysicalKey(Key.Down));
        await Tap(PhysicalKey(Key.Down));
        Check(Castle.Seat == 10);
        await keyboard.Accept();
        Check(!Castle.IsChoosingCommand);
        // The nearest one with someone, and around.
        foreach (var (next, seat) in new InputEvent[]
            {
                PhysicalKey(Key.Q), PhysicalKey(Key.Q), PhysicalKey(Key.E), PhysicalKey(Key.E),
                new InputEventJoypadButton { ButtonIndex = JoyButton.RightShoulder },
                new InputEventJoypadButton { ButtonIndex = JoyButton.LeftShoulder },
            }.Zip([6, 5, 6, 1, 4, 1]))
        {
            await Tap(next);
            Check(Castle.Seat == seat);
        }

        // The menu of the map opens here too, and goes back to the same seat.
        await Tap(PhysicalKey(Key.Right));
        await Tap(PhysicalKey(Key.M));
        Check(MenuText == MapMenu);
        await keyboard.ChooseOption("Options");
        await keyboard.Back();
        await keyboard.Back();
        Check(_map.Battle.Step == BattleStep.Castle && Castle.Seat == 2);
        await Tap(PhysicalKey(Key.Left));

        // From the commands, back goes to the seats.
        await keyboard.Accept();
        Check(Castle.IsChoosingCommand);
        await Tap(PhysicalKey(Key.M));
        Check(_map.Battle.Step == BattleStep.Castle && Castle.IsChoosingCommand);
        await keyboard.Back();
        Check(_map.Battle.Step == BattleStep.Castle && !Castle.IsChoosingCommand);
        await keyboard.Back();
        Check(_map.Battle.Step == BattleStep.Free);

        // The mouse has a button to leave, and a click on it does not reach the map.
        await mouse.Choose(HomeGate);
        await mouse.LeaveCastle();
        Check(_map.Battle.Step == BattleStep.Free && !_map.Interface.GetChildren().OfType<CastleScreen>().Any());

        // It fits in wide screens, and in those of phones.
        foreach (var size in new Vector2I[] { new(1680, 720), new(2400, 1080), new(1280, 800), new(1280, 720) })
        {
            GetWindow().Size = size;
            await Frames(3);
            await keyboard.Choose(HomeGate);
            var screen = GetViewport().GetVisibleRect();
            Check(Castle.GetGlobalRect() == screen);
            Check(LabelsIn(Castle).All(label => screen.Encloses(label.GetGlobalRect())));
            await keyboard.Back();
        }
    }

    /// <summary>Everything that a town does, for Noish and Alec, who are inside.</summary>
    private async Task CheckTown(Device device)
    {
        await OpenGame();
        var state = _map.Battle.State;
        var items = GameData.Load(DataFolder).Items;
        // It costs 1000, and has 50 uses.
        var sword = new InventoryItem(items.Single(item => item.Id == 0), 33, Kills: 60, Number: 1);
        var holy = sword with { Item = sword.Item with { Rank = WeaponRank.Holy }, Number = 2 };
        var ring = items.First(item => item.EquipmentType == EquipmentType.Ring);
        Restart(state
            .With(Home(state.Unit(1)) with { Inventory = [sword, holy, new InventoryItem(ring, null, Number: 3)], EquippedSlot = 0, Gold = 107 })
            .With(Home(state.Unit(2)) with { Gold = 200, Inventory = [], EquippedSlot = null }));
        var name = Names.Of(sword.Item);
        await device.Choose(HomeGate);
        await device.ChooseSeat(5);
        await device.ChooseCommand("Town");
        Check(_map.Battle.Step == BattleStep.Town && Town is { Tab: TownTab.Repair, Selected: 0, IsAsking: false });
        // He can only pay for 5 of the 17 uses, at 20 gold each.
        Check(Town.Message == "The gold is only enough for 5 uses");
        Check(TownText.Contains($"|E|{name}|33/50|100|") && TownText.Contains("|Uses|33 → 38|") && TownText.Contains("|Gold|107 → 7|"));
        await device.ChooseItem(0);
        Check(Town is { IsAsking: true, IsYes: true } && TownText.Contains("|Repair for 100 gold?|Yes|No|"));
        await device.Answer(false);
        Check(Town is { IsAsking: false } && Noish.Gold == 107);
        await device.ChooseItem(0);
        await device.Back();
        Check(Town is { IsAsking: false } && Noish.Gold == 107);
        await device.ChooseItem(0);
        await device.Answer(true);
        Check(Noish is { Gold: 7 } && Noish.Inventory[0].UsesLeft == 38 && !Town.IsAsking);
        // It stays in the same place, and says what it did.
        Check(Town.Done == $"{name} got 5 uses back for 100 gold");
        // With what is left he cannot go on, and it says that too.
        Check(Town.Message == "Noish does not have enough gold");
        await device.ChooseItem(2);
        Check(Town is { IsAsking: false, Selected: 2, Message: "It never wears out" });
        await device.ChooseItem(0);
        Check(Town is { IsAsking: false, Message: "Noish does not have enough gold" });

        // There is nothing to buy until someone sells.
        await device.ChooseTab(TownTab.Buy);
        Check(Town.Message == "There is nothing for sale");
        await device.ChooseTab(TownTab.Sell);
        await device.ChooseItem(1);
        Check(Town is { IsAsking: false, Message: "Holy weapons cannot be sold" });
        await device.ChooseItem(0);
        Check(TownText.Contains("|Gold|7 → 387|") && TownText.Contains("|Sell for 380 gold?|"));
        await device.Answer(true);
        Check(Noish is { Gold: 387, Inventory.Length: 2 } && Town.Done == $"Sold {name} for 380 gold");
        await device.ChooseTab(TownTab.Buy);
        await device.ChooseItem(0);
        Check(Town is { IsAsking: false, Message: "Noish does not have enough gold" });

        // The depot does not ask.
        await device.ChooseTab(TownTab.TakeOut);
        Check(Town.Message == "Noish has nothing in the depot");
        await device.ChooseTab(TownTab.Store);
        await device.ChooseItem(1);
        Check(Noish is { Inventory.Length: 1, StoredItems.Length: 1 } && Town.Done == $"Stored {Names.Of(ring)}");
        await device.ChooseTab(TownTab.TakeOut);
        await device.ChooseItem(0);
        Check(Noish is { Inventory.Length: 2, StoredItems.Length: 0, HasActed: false });
        await device.LeaveTown();
        Check(_map.Battle.Step == BattleStep.Castle && Castle.Seat == 5);

        // Alec buys what Noish sold.
        _map.Battle.Restart(_map.Battle.State.With(_map.Battle.State.Unit(2) with { Gold = 1000 }));
        await device.Choose(HomeGate);
        await device.ChooseSeat(6);
        await device.ChooseCommand("Town");
        Check(Town.Message == "Alec carries nothing");
        await device.ChooseTab(TownTab.Buy);
        await device.ChooseItem(0);
        await device.Answer(true);
        Check(_map.Battle.State.Unit(2) is { Gold: 240, EquippedSlot: 0, Inventory: [{ UsesLeft: 38, Kills: 60 }] });
        Check(Town.Done == $"Bought {name} for 760 gold" && _map.Battle.State.SecondhandStock.IsEmpty);
    }

    /// <summary>Noish visits Yngvi, which is of the player, and then goes on.</summary>
    private async Task CheckVisit(Device device)
    {
        await OpenGame();
        var state = _map.Battle.State;
        var gate = new Vector2I(33, 25);
        Restart(state.WithCastleOwner(1, 0).WithUnits(
            state.Units.Where(unit => unit.Army == 0).Select(unit => unit.Id == 1 ? unit with { Position = new Tile(33, 27) } : unit)));
        await device.Choose(new Vector2I(33, 27));
        await device.Choose(gate);
        await UntilReady();
        Check(MenuText == "Enter|Guard|Wait");
        await device.ChooseOption("Enter");
        await UntilReady();
        Check(_map.Battle.Step == BattleStep.Town && Town.Tab == TownTab.Repair && Noish.VisitedCastle == 1);
        await device.LeaveTown();
        Check(_map.Battle.Step == BattleStep.Moving && _map.Units.Of(1).Tile == gate);
        // He can go in again.
        await device.Choose(gate);
        await UntilReady();
        await device.ChooseOption("Enter");
        await UntilReady();
        Check(_map.Battle.Step == BattleStep.Town);
        await device.LeaveTown();
        await device.Choose(new Vector2I(33, 26));
        await UntilReady();
        await device.ChooseOption("Wait");
        await UntilReady();
        Check(_map.Battle.Step == BattleStep.Free && Noish is { HasActed: true, VisitedCastle: null, Position: { X: 33, Y: 26 } });
        CheckThatTheMapIsRight();
    }

    /// <summary>Noish loves Alec here, and gives him his gold on the map and inside the castle.</summary>
    private async Task CheckGifts(Device device)
    {
        await OpenGame();
        var state = _map.Battle.State;
        var (noish, alec) = (state.Unit(1) with { LoverId = state.Unit(2).Character.Id, Gold = 3000 }, state.Unit(2) with { Gold = 48000 });
        Restart(state.With(noish).With(alec));
        await device.Choose(new Vector2I(59, 12));
        await device.Choose(new Vector2I(61, 13));
        await UntilReady();
        Check(MenuText == "Wait|Give");
        await device.ChooseOption("Give");
        Check(MenuText == "Alec|2000 gold" && _map.Cursor.Tile == new Vector2I(61, 12));
        await device.Back();
        Check(MenuText == "Wait|Give" && _map.Cursor.Tile == new Vector2I(61, 13));
        await device.ChooseOption("Give");
        await device.ChooseOption("Alec");
        await UntilReady();
        Check(Noish is { Gold: 1000, HasActed: true, Position: { X: 61, Y: 13 } });
        Check(_map.Battle.State.Unit(2) is { Gold: 50000, HasActed: false } && _map.Battle.Step == BattleStep.Free);

        foreach (var view in new[] { CastleView.Full, CastleView.Window })
        {
            await OpenGame();
            if (view == CastleView.Window)
            {
                await device.OpenMapMenu();
                await device.ChooseOption("Options");
                await device.ChooseOption("Castle");
                await device.Back();
                await device.Back();
            }

            Restart(_map.Battle.State.With(Home(noish)).With(Home(alec)));
            await ChooseInside("Alec", 6, "Give");
            Check((view == CastleView.Full ? Castle.Message : MenuText).EndsWith("Alec has nobody inside to give gold to"));
            await device.Back();
            await device.Back();
            await ChooseInside("Noish", 5, "Give");
            Check(_map.Battle.Step == BattleStep.Menu && MenuText == "Alec|2000 gold");
            await device.Back();
            Check(_map.Battle.Step == (view == CastleView.Full ? BattleStep.Castle : BattleStep.Menu));
            await device.Back();
            await ChooseInside("Noish", 5, "Give");
            await device.ChooseOption("Alec");
            await UntilReady();
            Check(Noish is { Gold: 1000, HasActed: true, InsideCastle: 0 } && _map.Battle.State.Unit(2).Gold == 50000);
            // It goes back to the castle.
            Check(_map.Battle.Step == (view == CastleView.Full ? BattleStep.Castle : BattleStep.Menu));

            async Task ChooseInside(string name, int seat, string command)
            {
                if (_map.Battle.Step == BattleStep.Free)
                {
                    await device.Choose(HomeGate);
                }

                if (view == CastleView.Full)
                {
                    await device.ChooseSeat(seat);
                    await device.ChooseCommand(command);
                }
                else
                {
                    await device.ChooseOption(name);
                    await device.ChooseOption(command);
                }
            }
        }

        DeleteSettings();
    }

    /// <summary>With a list of units open, or a heal to confirm, a click on the map marks a unit, and a second one chooses it.</summary>
    private async Task CheckClicksOnTargets()
    {
        var mouse = new Mouse(this);
        var (healer, stop, right) = (new Vector2I(61, 12), new Vector2I(61, 13), new Vector2I(62, 13));
        await OpenGame();
        var state = WithEthlyn(_map.Battle.State);
        state = state.With(state.Unit(1) with { Position = new Tile(right.X, right.Y) });
        Restart(state);
        await mouse.Choose(healer);
        await mouse.Choose(stop);
        await UntilReady();
        await mouse.ChooseOption("Staff");
        await mouse.ChooseOption("Heal");
        Check(MenuText == "Noish|HP 5 → 23|Sigurd|HP 33 → 35" && _map.Cursor.Tile == right);
        await mouse.Confirm(Sigurd);
        Check(_map.Battle.Step == BattleStep.Menu && _map.Cursor.Tile == Sigurd);
        // Outside of the list, it goes back.
        await mouse.Confirm(new Vector2I(46, 15));
        Check(MenuText == "Heal|50" && _map.Cursor.Tile == stop);
        await mouse.ChooseOption("Heal");
        await mouse.Confirm(Sigurd);
        await mouse.Confirm(Sigurd);
        await UntilReady();
        Check(_map.Battle.State.Unit(0).Hp == 35 && Noish.Hp == 5);

        Restart(state);
        await mouse.Choose(healer);
        await mouse.Choose(right);
        Check(MenuText == "Heal|HP 5 → 23" && _map.Cursor.Tile == right);
        await mouse.Confirm(Sigurd);
        Check(MenuText == "Heal|HP 33 → 35" && _map.Cursor.Tile == Sigurd);
        await mouse.Confirm(new Vector2I(56, 15));
        Check(_map.Battle.Step == BattleStep.Moving);

        // The same with gold.
        await OpenGame();
        state = _map.Battle.State;
        var noish = state.Unit(1);
        Restart(state.With(noish with { Gold = 700, Class = noish.Class with { Skills = [.. noish.Class.Skills, Skill.Steal] } })
            .With(state.Unit(2) with { Position = new Tile(right.X, right.Y) }));
        await mouse.Choose(new Vector2I(59, 12));
        await mouse.Choose(stop);
        await UntilReady();
        await mouse.ChooseOption("Give");
        Check(MenuText == "Alec|700 gold|Sigurd|700 gold" && _map.Cursor.Tile == right);
        await mouse.Confirm(Sigurd);
        Check(_map.Battle.Step == BattleStep.Menu && _map.Cursor.Tile == Sigurd);
        var gold = _map.Battle.State.Unit(0).Gold;
        await mouse.Confirm(Sigurd);
        await UntilReady();
        Check(_map.Battle.State.Unit(0).Gold == gold + 700 && Noish.Gold == 0);
    }

    /// <summary>Puts Ethlyn in Alec's place, with a staff, and makes Sigurd and Noish hurt.</summary>
    private static BattleState WithEthlyn(BattleState state)
    {
        var data = GameData.Load(DataFolder);
        var character = data.Characters.First(other => other.EnglishName == "Ethlyn");
        var ethlyn = state.Unit(2) with
        {
            Character = character,
            Class = data.Classes[character.ClassId],
            PersonalStats = character.PersonalStats,
            Hp = 28,
            Level = 1,
            Inventory = [new InventoryItem(data.Items.First(item => item.EnglishName == "Heal"), 50)],
            EquippedSlot = null,
        };
        return state.With(ethlyn).With(state.Unit(0) with { Hp = 33 }).With(state.Unit(1) with { Hp = 5 });
    }

    /// <summary>
    /// Ethlyn comes in the third turn, so she takes Alec's place. She heals in the two ways that the map has, and inside the castle.
    /// </summary>
    private async Task CheckHealing(Device device)
    {
        await OpenGame();
        var state = WithEthlyn(_map.Battle.State);
        var (sigurd, noish, ethlyn) = (state.Unit(0), state.Unit(1), state.Unit(2));
        Restart(state);

        // The original's way.
        var below = new Vector2I(61, 13);
        await device.Choose(new Vector2I(61, 12));
        await device.Choose(below);
        await UntilReady();
        Check(MenuText == "Staff|Wait");
        await device.ChooseOption("Staff");
        Check(MenuText == "Heal|50");
        await device.ChooseOption("Heal");
        Check(MenuText == "Sigurd|HP 33 → 35" && _map.Cursor.Tile == Sigurd);
        await device.Back();
        Check(MenuText == "Heal|50" && _map.Cursor.Tile == below);
        await device.Back();
        Check(MenuText == "Staff|Wait");
        await device.ChooseOption("Staff");
        await device.ChooseOption("Heal");
        await device.Confirm(Sigurd);
        await UntilReady();
        Check(_map.Battle.State.Unit(0).Hp == 35 && !_map.Battle.State.Unit(0).HasActed);
        Check(_map.Battle.State.Unit(2) is { Experience: 15, Inventory: [{ UsesLeft: 49 }] });
        // She has Canto, which is only to move.
        Check(_map.Battle.Step == BattleStep.Moving);
        await device.Choose(new Vector2I(60, 14));
        await UntilReady();
        Check(MenuText == "Wait");
        await device.ChooseOption("Wait");
        await UntilReady();
        CheckThatTheMapIsRight();

        // The modern one, from the nearest tile.
        Restart(state);
        await device.Choose(new Vector2I(61, 12));
        await device.Choose(new Vector2I(59, 12));
        Check(_map.Battle.Step == BattleStep.Menu && MenuText == "Heal|HP 5 → 23" && _map.Units.GhostTile is not null);
        var destination = _map.Units.GhostTile!.Value;
        await device.Back();
        Check(_map.Battle.Step == BattleStep.Moving && _map.Units.GhostTile is null);
        await device.Choose(new Vector2I(59, 12));
        var seen = new HashSet<string>();
        var glowed = false;
        GetTree().ProcessFrame += Watch;
        await device.Confirm(new Vector2I(59, 12));
        await UntilReady();
        GetTree().ProcessFrame -= Watch;
        // The bar fills little by little, and nothing is left over.
        Check(glowed && seen.Count > 5 && seen.Contains("5/33") && seen.Contains("23/33"));
        Check(!_map.Units.Of(1).GetChildren().OfType<HealGlow>().Any() && TextOf<HpWindow>() == "");
        Check(Noish.Hp == 23 && VectorOf(_map.Battle.State.Unit(2).Position) == destination && Distance(destination, new(59, 12)) == 1);
        await device.Back();
        await UntilReady();
        await device.ChooseOption("Wait");
        await UntilReady();
        CheckThatTheMapIsRight();

        // Who is silenced, or has nobody to heal, does not have it.
        foreach (var other in new[]
            {
                state.With(ethlyn with { Status = UnitStatus.Silence }), state.With(sigurd with { Hp = 35 }),
            })
        {
            Restart(other);
            await device.Choose(new Vector2I(61, 12));
            await device.Choose(below);
            await UntilReady();
            Check(MenuText == "Wait");
        }

        var seats = CastleSeatData.Load(Path.Combine(DataFolder, "castle-seats.json")).FirstGeneration;
        foreach (var view in new[] { CastleView.Full, CastleView.Window })
        {
            await OpenGame();
            if (view == CastleView.Window)
            {
                await device.OpenMapMenu();
                await device.ChooseOption("Options");
                await device.ChooseOption("Castle");
                await device.Back();
                await device.Back();
            }

            Restart(state.With(Home(noish)).With(Home(ethlyn)));
            var inside = view == CastleView.Full ? BattleStep.Castle : BattleStep.Menu;
            await ChooseInside(noish, "Staff");
            Check((view == CastleView.Full ? Castle.Message : MenuText).EndsWith("Noish has no staff to heal with"));
            await device.Back();
            await device.Back();
            await ChooseInside(ethlyn, "Staff");
            Check(_map.Battle.Step == BattleStep.Menu && MenuText == "Heal|50");
            await device.ChooseOption("Heal");
            Check(MenuText == "Noish|HP 5 → 23");
            await device.Back();
            Check(MenuText == "Heal|50");
            await device.Back();
            Check(_map.Battle.Step == inside);
            await device.Back();
            await ChooseInside(ethlyn, "Staff");
            await device.ChooseOption("Heal");
            await Seconds(0.6);
            Check(IsVolume(0.2));
            var music = await ListenToMusic(async () =>
            {
                await device.ChooseOption("Noish");
                await UntilReady();
            });
            Check(music.All(heard => heard is { Song: "prologue", Level: < 0.21f }), "The music is not low while someone heals inside");
            Check(Noish is { Hp: 23, HasActed: false, InsideCastle: 0 } && _map.Battle.Step == inside);
            Check(_map.Battle.State.Unit(2) is { Experience: 15, HasActed: true, InsideCastle: 0, Inventory: [{ UsesLeft: 49 }] });

            async Task ChooseInside(BattleUnit unit, string command)
            {
                if (_map.Battle.Step == BattleStep.Free)
                {
                    await device.Choose(HomeGate);
                }

                if (view == CastleView.Full)
                {
                    await device.ChooseSeat(CastleSeatData.SeatOf(seats, unit.Character.GenerationId!.Value));
                    await device.ChooseCommand(command);
                }
                else
                {
                    await device.ChooseOption(unit.Character.EnglishName!);
                    await device.ChooseOption(command);
                }
            }
        }

        DeleteSettings();

        void Watch()
        {
            glowed |= _map.Units.Of(1).GetChildren().OfType<HealGlow>().Any();
            seen.UnionWith(_map.Interface.GetChildren().OfType<HpWindow>().SelectMany(LabelsIn).Select(label => label.Text));
        }

        static int Distance(Vector2I one, Vector2I other) => Math.Abs(one.X - other.X) + Math.Abs(one.Y - other.Y);
    }

    /// <summary>The sheet of a unit, from the map and from both views of the castle.</summary>
    private async Task CheckSheet(Device device)
    {
        await OpenGame();
        var state = _map.Battle.State;
        await device.OpenSheet(new Vector2I(60, 13));
        Check(_map.Battle.Step == BattleStep.Sheet && Sheet is { UnitId: 0, Selected: 0 });
        Check(SheetText.StartsWith("Sigurd|Knight Lord|Level|5|Experience|0|HP|35/35|Status|Healthy|Might|24|Hit|102|Range|1|Avoid|25|<|>|Back|Gold|5000|Leadership|Lover|None|Can talk to|None|Strength|14|Magic|0|Skill|11|"));
        Check(SheetText.Contains("|E|Steel sword|50/50|Iron lance|50/50|Skills|Pursuit|Weapons|Sword|Lance|B|Holy blood|Baldr, major|"));
        Check(Sheet.FindChildren("*", "", true, false).OfType<StarRow>().Select(stars => stars.Count).SequenceEqual([2, 1]));
        Check(Sheet.Details == "Steel sword|Sword|B|Might|10|Hit|80|Range|1|Weight|3|Uses|50/50|Kills|0");
        await device.Mark(1);
        Check(Sheet.Details.StartsWith("Iron lance|Lance|"));
        await device.Mark(2);
        Check(Sheet.Details == $"Pursuit|{EnglishOf(Skill.Pursuit)}|Personal skill");

        // The next one, in the original's order. It goes back to where the first one was opened.
        await device.NextUnit();
        Check(Sheet.UnitId == 1 && SheetText.StartsWith("Noish|") && SheetText.Contains("|Leader|Sigurd|"));
        await device.CloseSheet();
        Check(_map.Battle.Step == BattleStep.Free && _map.Cursor.Tile == new Vector2I(60, 13));

        // There is less of the enemies, and no way to go to another one.
        await device.OpenSheet(new Vector2I(33, 25));
        Check(Sheet.UnitId == 27 && SheetText.Contains("|Experience|—|") && SheetText.EndsWith("|Range|1–2|Weight|20"));
        Check(SheetText.Contains("|E|Hand axe|Skill ring|Drops it|") && SheetText.Contains("|Skill|11|+5|"));
        Check(SheetText.Contains("|Army|Evans, enemy|") && !SheetText.Contains("Lover") && !SheetText.Contains('>'));
        await device.CloseSheet();
        Check(_map.Battle.Step == BattleStep.Free);

        // From the castle, also of whoever has already acted.
        foreach (var view in new[] { CastleView.Full, CastleView.Window })
        {
            await OpenGame();
            if (view == CastleView.Window)
            {
                await device.OpenMapMenu();
                await device.ChooseOption("Options");
                await device.ChooseOption("Castle");
                await device.Back();
                await device.Back();
            }

            Restart(state.With(Home(state.Unit(1))).With(Home(state.Unit(2)) with { HasActed = true }));
            await device.Choose(HomeGate);
            foreach (var (name, seat) in new[] { ("Alec", 6), ("Noish", 5) })
            {
                if (view == CastleView.Full)
                {
                    await device.ChooseSeat(seat);
                    await device.ChooseCommand("Status");
                }
                else
                {
                    await device.ChooseOption(name);
                    await device.ChooseOption("Status");
                }

                Check(_map.Battle.Step == BattleStep.Sheet && SheetText.StartsWith($"{name}|"));
                await device.CloseSheet();
                Check(view == CastleView.Full
                    ? _map.Battle.Step == BattleStep.Castle && Castle.Seat == seat
                    : _map.Battle.Step == BattleStep.Menu && MenuText.StartsWith("Noish|HP 33/33|Alec|HP 32/32"));
            }
        }

        DeleteSettings();
    }

    /// <summary>How the buttons move in the sheet, when it opens, and the fullest one in the screens where it has to fit.</summary>
    private async Task CheckSheetKeys()
    {
        await OpenGame();
        var (keyboard, mouse) = (new Keyboard(this), new Mouse(this));
        var state = _map.Battle.State;
        var sheet = PhysicalKey(Key.R);
        // Noish has one item, and two skills after it.
        await keyboard.OpenSheet(new Vector2I(59, 12));
        foreach (var (key, selected) in new[]
            {
                (Key.Left, 0), (Key.Right, 1), (Key.Right, 2), (Key.Right, 2), (Key.Left, 1), (Key.Left, 0), (Key.Up, 2), (Key.Down, 0),
            })
        {
            await Tap(PhysicalKey(key));
            Check(Sheet.Selected == selected);
        }

        // Around, through those of the player: Sigurd, Noish, Alec and Arden.
        await Tap(PhysicalKey(Key.Q));
        await Tap(PhysicalKey(Key.Q));
        Check(Sheet.UnitId == ArdenId);
        await Tap(PhysicalKey(Key.E));
        Check(Sheet.UnitId == 0);
        await keyboard.Accept();
        Check(_map.Battle.Step == BattleStep.Sheet);
        await Tap(sheet);
        Check(_map.Battle.Step == BattleStep.Free);

        // Nothing opens without a unit, or while moving one. After looking at a range, it is still there.
        await keyboard.Point(new Vector2I(56, 15));
        await Tap(sheet);
        Check(_map.Battle.Step == BattleStep.Free);
        await mouse.OpenSheet(new Vector2I(56, 15));
        Check(_map.Battle.Step == BattleStep.Free);
        await keyboard.Choose(new Vector2I(59, 12));
        await Tap(sheet);
        Check(_map.Battle.Step == BattleStep.Moving);
        await keyboard.Back();
        await keyboard.Choose(new Vector2I(51, 14));
        await Tap(sheet);
        Check(_map.Battle.Step == BattleStep.Sheet && Sheet.UnitId == 4 && !_map.Range.HasRange);
        await Tap(sheet);
        Check(_map.Battle.Step == BattleStep.Looking && _map.Range.HasRange && !HasSheet());
        // It is the same range after the sheet of someone else.
        var range = RangeShown();
        Check(range.Length > 0);
        await keyboard.Point(new Vector2I(59, 12));
        await Tap(sheet);
        Check(_map.Battle.Step == BattleStep.Sheet && Sheet.UnitId == 1);
        await Tap(sheet);
        Check(_map.Battle.Step == BattleStep.Looking && !HasSheet() && RangeShown().SequenceEqual(range));
        await keyboard.Back();
        Check(_map.Battle.Step == BattleStep.Free);

        // The right button is for who is under the mouse, even if the keys took the cursor somewhere else.
        await mouse.Point(new Vector2I(59, 12));
        await keyboard.Point(new Vector2I(60, 13));
        await mouse.Click(ScreenPosition(new Vector2I(59, 12)), MouseButton.Right);
        Check(_map.Battle.Step == BattleStep.Sheet && Sheet.UnitId == 1 && _map.Cursor.Tile == new Vector2I(59, 12));
        await Tap(sheet);

        // The key also works in the castle, on the seat or the name marked, and does nothing on an empty seat.
        Restart(state.With(Home(state.Unit(1))));
        await keyboard.Choose(HomeGate);
        await Tap(sheet);
        Check(_map.Battle.Step == BattleStep.Sheet && Sheet.UnitId == 1);
        await Tap(sheet);
        await Tap(PhysicalKey(Key.Left));
        await Tap(sheet);
        Check(_map.Battle.Step == BattleStep.Castle && Castle.Seat == 4);
        await keyboard.Back();

        // It takes the whole screen, so a click never falls outside. The right button closes it.
        await mouse.OpenSheet(new Vector2I(60, 13));
        await mouse.Click(Sheet.GetGlobalRect().Position + new Vector2(6, 6), MouseButton.Left);
        Check(_map.Battle.Step == BattleStep.Sheet && Sheet.GetGlobalRect() == GetViewport().GetVisibleRect());
        await mouse.Click(Sheet.GetGlobalRect().Position + new Vector2(6, 6), MouseButton.Right);
        Check(_map.Battle.Step == BattleStep.Free);

        // As the original shows these three, except for what is written in another way.
        Restart(state);
        await keyboard.OpenSheet(new Vector2I(59, 12));
        Check(SheetText.StartsWith("Noish|Cavalier|Level|3|Experience|0|HP|33/33|Status|Healthy|Might|21|Hit|94|Range|1|Avoid|14|<|>|Back|"
            + "Gold|2000|Leader|Sigurd|Lover|None|Can talk to|None|"
            + "Strength|11|Magic|0|Skill|7|Speed|8|Luck|4|Defense|8|Resistance|0|Movement|8|E|Steel sword|50/50|"
            + "Skills|Critical|Accost|Weapons|Sword|B|Lance|C|Holy blood|None|"));
        await keyboard.CloseSheet();
        await keyboard.OpenSheet(new Vector2I(33, 25));
        Check(SheetText.StartsWith("Gandolf|Warrior|Level|20|Experience|—|HP|60/60|Status|Healthy|Might|27|Hit|82|Range|1–2|Avoid|-4|Back|Gold|3000|Leadership|Army|Evans, enemy|"
            + "Strength|17|Magic|0|Skill|11|+5|Speed|18|Luck|0|Defense|16|Resistance|5|Movement|6|E|Hand axe|Skill ring|Drops it|"
            + "Skills|None|Weapons|Axe|A|Bow|B|Holy blood|None|"));
        await keyboard.CloseSheet();
        await keyboard.OpenSheet(new Vector2I(33, 23));
        Check(SheetText.StartsWith("Midir|Bow Knight|Level|2|Experience|—|HP|32/32|Status|Healthy|Might|19|Hit|84|Range|2|Avoid|5|Back|Gold|2000|Leadership|None|Army|Jungby, allied|"
            + "Strength|9|Magic|0|Skill|7|Speed|9|Luck|3|Defense|7|Resistance|0|Movement|8|E|Iron bow|"
            + "Skills|Pursuit|Accost|Weapons|Bow|B|Holy blood|None|"));
        await keyboard.CloseSheet();

        // Someone without a weapon, and someone with everything.
        var sigurd = state.Unit(0);
        Restart(state.With(state.Unit(1) with { Inventory = [], EquippedSlot = null }).With(sigurd with
        {
            Inventory = [.. Enumerable.Repeat(sigurd.Inventory[0], 8)],
            Gold = 50000,
            Status = UnitStatus.Freelancer,
            StatusTurnsLeft = 10,
            LoverId = state.Unit(2).Character.Id,
            Class = sigurd.Class with { WeaponRanks = Enum.GetValues<WeaponType>().ToDictionary(type => type, _ => WeaponRank.B) },
            Character = sigurd.Character with
            {
                Skills = [Skill.Pursuit, Skill.Charm, Skill.Critical, Skill.Miracle, Skill.Renewal, Skill.Paragon, Skill.Bargain],
                HolyBlood = [new HolyBlood(HolyBloodline.Baldr, true), new HolyBlood(HolyBloodline.Njorun, false)],
            },
        }));
        await keyboard.OpenSheet(new Vector2I(59, 12));
        Check(SheetText.Contains("|Might|—|Hit|—|Range|—|Avoid|") && SheetText.Contains("|Carries nothing|Skills|") && Sheet.Details == $"Critical|{EnglishOf(Skill.Critical)}|Personal skill");
        await keyboard.CloseSheet();
        foreach (var size in new Vector2I[] { new(1680, 720), new(2400, 1080), new(1280, 800), new(1280, 720) })
        {
            GetWindow().Size = size;
            await Frames(3);
            await keyboard.OpenSheet(new Vector2I(60, 13));
            var window = Sheet.GetGlobalRect();
            Check(SheetText.Contains("|Status|Freelancer, 10 turns|") && SheetText.Contains("|Lover|Alec|"));
            Check(GetViewport().GetVisibleRect().Encloses(window));
            Check(LabelsIn(Sheet).All(label => window.Encloses(label.GetGlobalRect())));
            await keyboard.CloseSheet();
        }

        await CheckDescriptions();

        Tile[] RangeShown() =>
        [
            .. Enumerable.Range(0, state.Map.Width * state.Map.Height)
                .Select(i => new Tile(i % state.Map.Width, i / state.Map.Width)).Where(_map.Range.IsMarkedToMove),
        ];

        bool HasSheet() => _map.Interface.GetChildren().OfType<UnitSheetScreen>().Any(screen => screen.Visible);
    }

    /// <summary>The descriptions of everything that has one, in the narrowest screen, and an army without a name.</summary>
    private async Task CheckDescriptions()
    {
        await OpenGame();
        var keyboard = new Keyboard(this);
        var state = _map.Battle.State;
        var sigurd = state.Unit(0);
        var items = GameData.Load(DataFolder).Items.Where(item => item.EnglishDescription is not null).ToArray();
        Check(items.Length > 0 && SkillTexts.Skills.All(text => text.English is not null));
        foreach (var isJapanese in new[] { false, true })
        {
            foreach (var group in items.Select(item => isJapanese ? item with { EnglishDescription = null } : item).Chunk(8))
            {
                Restart(state.With(sigurd with { Inventory = [.. group.Select(item => new InventoryItem(item, item.Durability))] }));
                await keyboard.OpenSheet(new Vector2I(60, 13));
                var size = Sheet.Size;
                foreach (var item in group)
                {
                    var description = isJapanese ? item.JapaneseDescription : item.EnglishDescription;
                    Check(Sheet.Details.Split('|')[1] == description);
                    await CheckDetailsFit(size);
                    Sheet.Move(0, 1);
                }

                await keyboard.CloseSheet();
            }
        }

        foreach (var group in SkillTexts.Skills.Chunk(6))
        {
            Restart(state.With(sigurd with
            {
                Inventory = [],
                EquippedSlot = null,
                Character = sigurd.Character with { Skills = [.. group.Select(text => text.Skill)] },
            }));
            await keyboard.OpenSheet(new Vector2I(60, 13));
            var size = Sheet.Size;
            foreach (var text in group)
            {
                Check(Sheet.Details == $"{text.Skill}|{text.English}|Personal skill");
                await CheckDetailsFit(size);
                Sheet.Move(0, 1);
            }

            await keyboard.CloseSheet();
        }

        var nameless = state.Armies.ToList().FindIndex(army => army.JapaneseName is null);
        Restart(state.With(state.Unit(27) with { Army = nameless }));
        await keyboard.OpenSheet(new Vector2I(33, 25));
        Check(SheetText.Contains("|Army|Allied|"));
        await keyboard.CloseSheet();

        async Task CheckDetailsFit(Vector2 size)
        {
            await Frames(1);
            var window = Sheet.GetGlobalRect();
            Check(window.Size == size && GetViewport().GetVisibleRect().Encloses(window), $"The sheet takes {window} with \"{Sheet.Details}\"");
            Check(LabelsIn(Sheet).All(label => window.Encloses(label.GetGlobalRect())));
        }
    }

    private SkillDescriptions SkillTexts => SkillDescriptions.Load(Path.Combine(DataFolder, "skills.json"));

    private string? EnglishOf(Skill skill) => SkillTexts.Of(skill)?.English;

    /// <summary>A thief gives to anyone, so it may have to choose among everybody.</summary>
    private async Task CheckManyGifts()
    {
        await OpenGame();
        var state = _map.Battle.State;
        var (noish, mouse) = (state.Unit(1), new Mouse(this));
        var others = Enumerable.Range(0, 23).Select(i => Home(state.Unit(2)) with
        {
            Id = 1000 + i,
            Character = noish.Character with { Id = 1000 + i, GenerationId = i < 1 ? 1 : i + 2, EnglishName = $"Guest {i}" },
        });
        var thief = Home(noish) with { Gold = 3000, Class = noish.Class with { Skills = [Skill.Steal] } };
        Restart(state.WithUnits([.. others, thief, .. state.Units.Where(unit => unit.Army != 0)]));
        await mouse.Choose(HomeGate);
        await mouse.ChooseSeat(5);
        await mouse.ChooseCommand("Give");
        var menu = _map.Interface.GetChildren().OfType<ChoiceMenu>().Single(menu => menu.Visible);
        Check(LabelsIn(menu).Count(label => label.Text.StartsWith("Guest")) == 23);
        Check(GetViewport().GetVisibleRect().Encloses(menu.GetGlobalRect()));
        // The wheel goes to the end, and then the mouse reaches the last one.
        var label = LabelsIn(menu).Last(label => label.Text.StartsWith("Guest"));
        var last = label.Text;
        Check(!menu.GetGlobalRect().Encloses(label.GetGlobalRect()));
        for (var i = 0; i < 40; i++)
        {
            await Press(MouseButton.WheelDown, menu.GetGlobalRect().GetCenter(), true);
            await Press(MouseButton.WheelDown, menu.GetGlobalRect().GetCenter(), false);
        }

        await Frames(3);
        Check(menu.GetGlobalRect().Encloses(label.GetGlobalRect()) && menu.SelectedText != last);
        // The buttons go around, to the first and back to the last.
        await Tap(PhysicalKey(Key.Down));
        while (menu.Selected != 0)
        {
            await Tap(PhysicalKey(Key.Down));
        }

        await Tap(PhysicalKey(Key.Up));
        await Frames(3);
        Check(menu.SelectedText == last && menu.GetGlobalRect().Encloses(label.GetGlobalRect()));
        await mouse.ChooseOption(last);
        await UntilReady();
        Check(_map.Battle.State.AllUnits.Single(unit => unit.Character.EnglishName == last).Gold == state.Unit(2).Gold + 3000);
    }

    /// <summary>A town without services, one with a lot for sale, and the screens where it has to fit.</summary>
    private async Task CheckTownKeys()
    {
        await OpenGame();
        var (keyboard, mouse) = (new Keyboard(this), new Mouse(this));
        var state = _map.Battle.State;
        var sword = state.Unit(1).Inventory[0];
        var stock = Enumerable.Range(1, 20).Select(number => sword with { Number = number, UsesLeft = number });
        // Evans has no services.
        var gate = VectorOf(BattleState.EntranceOf(state.Locations.Single(place => place.Id == 2)));
        Restart(state.WithCastleOwner(2, 0).With(state.Unit(1) with { Position = new Tile(gate.X, gate.Y + 1) }));
        await keyboard.Choose(gate + Vector2I.Down);
        await keyboard.Choose(gate);
        await UntilReady();
        await keyboard.ChooseOption("Enter");
        await UntilReady();
        Check(Town.Message == "This town has no repair shop");
        await Tap(PhysicalKey(Key.E));
        Check(Town is { Tab: TownTab.Buy, Message: "This town has no secondhand shop" });
        await Tap(PhysicalKey(Key.Q));
        await Tap(PhysicalKey(Key.Q));
        Check(Town is { Tab: TownTab.TakeOut, Message: "This town has no depot" });
        await keyboard.Accept();
        await Tap(PhysicalKey(Key.Down));
        Check(_map.Battle.Step == BattleStep.Town);
        await keyboard.Back();

        await OpenGame();
        Restart(_map.Battle.State.WithSecondhandStock([.. stock]).With(Home(_map.Battle.State.Unit(1)) with { Gold = 5000 }));
        foreach (var size in new Vector2I[] { new(1680, 720), new(2400, 1080), new(1280, 800), new(1280, 720) })
        {
            GetWindow().Size = size;
            await Frames(3);
            await keyboard.Choose(HomeGate);
            await keyboard.ChooseSeat(5);
            await keyboard.ChooseCommand("Town");
            await keyboard.ChooseTab(TownTab.Buy);
            var window = Town.GetGlobalRect();
            await Tap(PhysicalKey(Key.Up));
            await keyboard.Accept();
            await Frames(3);
            // Up from the first goes to the last, which has to be seen.
            Check(Town is { Selected: 19, IsAsking: true });
            var list = Town.FindChildren("*", "ScrollContainer", true, false).Cast<ScrollContainer>().Single();
            Check(list.GetGlobalRect().Encloses(list.GetChild(0).GetChild<Control>(19).GetGlobalRect()));
            Check(Town.GetGlobalRect() == window && GetViewport().GetVisibleRect().Encloses(window));
            Check(LabelsIn(Town).Where(label => !list.IsAncestorOf(label)).All(label => window.Encloses(label.GetGlobalRect())));
            await keyboard.Back();
            await keyboard.Back();
            await keyboard.Back();
        }

        // It takes the whole screen, so a click where there is nothing does not leave.
        await mouse.Choose(HomeGate);
        await mouse.ChooseSeat(5);
        await mouse.ChooseCommand("Town");
        await Click(Town.GetGlobalRect().Position + new Vector2(6, 6));
        Check(_map.Battle.Step == BattleStep.Town);
        Check(Town.GetGlobalRect() == GetViewport().GetVisibleRect());
        await mouse.LeaveTown();
        Check(_map.Battle.Step == BattleStep.Castle);
        // The right button leaves from anywhere.
        await mouse.ChooseSeat(5);
        await mouse.ChooseCommand("Town");
        Check(_map.Battle.Step == BattleStep.Town);
        await mouse.Click(Town.GetGlobalRect().Position + new Vector2(6, 6), MouseButton.Right);
        Check(_map.Battle.Step == BattleStep.Castle);

        // A warning can include the Japanese name even when the rest of the sentence is in English.
        await OpenGame();
        var buyer = Home(_map.Battle.State.Unit(1));
        buyer = buyer with { Character = buyer.Character with { EnglishName = null }, Gold = Prices.ToBuy(buyer, stock.First()) };
        Restart(_map.Battle.State.WithSecondhandStock([.. stock]).With(buyer));
        await keyboard.Choose(HomeGate);
        await keyboard.ChooseSeat(5);
        await keyboard.ChooseCommand("Town");
        await keyboard.ChooseTab(TownTab.Buy);
        await Frames(3);
        var before = Town.GetGlobalRect();
        Check(Town.Message == " ");
        await Tap(PhysicalKey(Key.Down));
        Check(Town.Message == $"{buyer.Character.JapaneseName} does not have enough gold");
        Check(Town.GetGlobalRect() == before);
        await Tap(PhysicalKey(Key.Up));
        Check(Town.GetGlobalRect() == before);

        async Task Click(Vector2 place)
        {
            await Press(MouseButton.Left, place, true);
            await Press(MouseButton.Left, place, false);
        }
    }

    /// <summary>Whoever attacks from the home gate cannot stay there, so the menu does not close.</summary>
    private async Task CheckHomeGate()
    {
        await OpenGame();
        var state = _map.Battle.State;
        // Arden is on foot. A rider would move again.
        var units = state.Units.Select(unit =>
            unit.Position == new Tile(Barbarian.X, Barbarian.Y) ? unit with { Position = new Tile(60, 13) }
            : unit.Id == 0 ? unit with { Position = new Tile(58, 13) }
            : unit.Id == 2 ? unit with { Position = new Tile(62, 14) }
            : unit.Id == ArdenId ? unit with { Position = new Tile(61, 12) }
            : unit);
        Restart(state.WithUnits(units));
        var keyboard = new Keyboard(this);
        await keyboard.Choose(new Vector2I(61, 12));
        await keyboard.Choose(HomeGate);
        await UntilReady();
        Check(MenuText == "Attack|Enter|Guard");
        await keyboard.ChooseOption("Attack");
        await keyboard.Accept();
        await keyboard.Accept();
        await UntilReady();
        Check(_map.Battle.State.Unit(ArdenId) is { MustLeaveGate: true });
        Check(MenuText == "Enter|Guard");
        await keyboard.Back();
        Check(MenuText == "Enter|Guard");
        await keyboard.ChooseOption("Guard");
        Check(MenuText == "Wait" && _map.Units.Of(ArdenId).Tile == Post);
        await keyboard.Back();
        Check(MenuText == "Enter|Guard" && _map.Units.Of(ArdenId).Tile == HomeGate);
        await keyboard.ChooseOption("Guard");
        await keyboard.ChooseOption("Wait");
        await UntilReady();
        Check(_map.Battle.State.Unit(ArdenId) is { MustLeaveGate: false, HasActed: true, Position: { X: 60, Y: 10 } });
        Check(_map.Units.Of(ArdenId).Tile == Post && _map.Battle.Step == BattleStep.Free);
    }

    /// <summary>Everybody goes into the home castle.</summary>
    private async Task EnterAll(Device device)
    {
        await device.Choose(Post);
        Check(MenuText == "Sortie|Wait|Enter");
        await device.ChooseOption("Enter");
        await UntilReady();
        foreach (var tile in new[] { new Vector2I(59, 12), new Vector2I(61, 12), Sigurd })
        {
            await device.Choose(tile);
            await device.Choose(HomeGate);
            await UntilReady();
            Check(MenuText == (tile == Sigurd ? "Enter|Guard|Equip" : "Enter|Guard"));
            await device.ChooseOption("Enter");
            await UntilReady();
        }

        Check(_map.Battle.State.UnitsInside.Length == 4 && !_map.Units.Has(0) && _map.Units.At(HomeGate) is null);
    }

    private async Task EndTurn(Device device)
    {
        var turn = _map.Battle.State.Turn;
        await device.OpenMapMenu();
        await device.ChooseOption("End turn");
        await UntilReady();
        Check(_map.Battle.State.Turn == turn + 1);
    }

    private void CheckThatTheMapIsRight()
    {
        Check(_map.Battle.State.Units.All(unit => _map.Units.Of(unit.Id).Tile == VectorOf(unit.Position)));
        Check(_map.Units.GetChildCount() == _map.Battle.State.Units.Length);
    }

    /// <summary>Goes on from another battle.</summary>
    private void Restart(BattleState state)
    {
        _map.Battle.Restart(state);
        _map.Units.Update(state);
    }

    /// <summary>The few that a turn of the prologue does not have, too.</summary>
    private async Task CheckEveryEvent()
    {
        await OpenGame();
        var state = _map.Battle.State;
        var (sigurd, barbarian) = (state.Unit(0), state.UnitAt(new Tile(51, 14))!);
        var village = state.Locations.First(place => place.Kind == LocationKind.Village);
        var fighter = new FighterForecast(0, 0, null, 0, 0, 0, 0, 0, 0, 0, 0, 0, false);
        var guest = state.Unit(2) with { Id = state.NextUnitId, Position = new Tile(57, 14) };
        BattleEvent[] events =
        [
            new UnitMoved(0, [new(59, 13), new(59, 14)]),
            new FightStarted(new BattleForecast(1, fighter, fighter with { UnitId = barbarian.Id })),
            new SkillActivated(0, Skill.Astra),
            new Struck(0, barbarian.Id, StrikeResult.Critical, 20),
            new Struck(barbarian.Id, 0, StrikeResult.Missed, 0),
            new GoldStolen(0, barbarian.Id, 100),
            new WeaponBroke(0, 0),
            new StatusInflicted(barbarian.Id, UnitStatus.Silence, 3),
            new UnitDefeated(barbarian.Id, 0, Defeat.Captured),
            new ExperienceGained(0, 50),
            new LevelGained(0, 6, new Stats(1, 0, 0, 2, 0, 0, 0, 0)),
            new ItemObtained(0, sigurd.Inventory[0].Item),
            new CantoStarted(0),
            new ActionEnded(0),
            new VillageRaided(0, village.Id, 500, 0),
            new MapChanged(village.Damage![^1]),
            new LocationDestroyed(village.Id),
            new CastleTaken(0, 1, 0),
            new TurnStarted(2),
            new PhaseStarted(1, IsAnnounced: true),
            new StatusEnded(0, UnitStatus.Sleep, 0),
            new UnitHealed(0, 30, 35, HealingSource.Church, 0),
            new CastleTaken(null, 1, 1),
            new VillageClosed(0, village.Id, 5000),
            new CastleVisited(0, 1),
            new ItemBought(0, sigurd.Inventory[0], 1000),
            new ItemSold(0, sigurd.Inventory[0], 500),
            new ItemRepaired(0, 0, 10, 200),
            new ItemStored(0, sigurd.Inventory[0]),
            new StoredItemTaken(0, sigurd.Inventory[0]),
            new GoldGiven(0, 2, 1000),
            new StaffUsed(2, 0, 0),
            new UnitHealed(0, 30, 35, HealingSource.Staff, 0),
            new StoppedAtHomeGate(2),
            new WentIntoCastle(2, 0),
            new CaptiveFreed(2),
            new UnitHealed(2, 30, 35, HealingSource.InsideCastle, 0),
            new WentOutOfCastle(2, state.Unit(2).Position),
            new ChapterEventStarted(),
            new SceneShown(new Pause(20)),
            new UnitArrived(guest, new ArrivalWalk(63, 13, 4, 2)),
            new ChapterEventEnded(),
            new UnitPlaced(guest.Id, new Tile(56, 14)),
            new UnitLeft(1),
            new BattleEnded(BattleOutcome.Won),
        ];
        var known = typeof(BattleEvent).Assembly.GetTypes().Where(type => type.IsSubclassOf(typeof(BattleEvent)));
        Check(known.ToHashSet().SetEquals(events.Select(happened => happened.GetType())));

        var after = state.WithUnits(state.Units.Where(unit => unit.Id != barbarian.Id && unit.Id != 1))
            .WithArrival(guest with { Position = new Tile(56, 14) });
        var sounds = Listen();
        var show = _map.Battle.Playback.Show(events, state, after);
        for (var i = 0; !show.IsCompleted && !_map.Battle.Playback.IsWaitingForPlayer && i < 400; i++)
        {
            await Seconds(0.1);
        }

        // The new level stays until the player has read it.
        await Seconds(5);
        Check(_map.Battle.Playback.IsWaitingForPlayer);
        Check(TextOf<LevelWindow>().StartsWith("Sigurd  Lv 6|HP|35|+1|Strength|14|Magic|0|Skill|11|+2|"));
        _map.Battle.Playback.Hurry();
        await show;
        await Frames(2);
        Check(_map.Units.At(Barbarian) is null && _map.Units.Of(0).Tile == Sigurd);
        Check(_map.Units.At(new Vector2I(56, 14))?.Unit.Id == guest.Id && _map.Units.At(new Vector2I(59, 12)) is null);
        CheckSounds(
            sounds,
            "skill critical hit cry-1 exp-start level-up stat-gain stat-gain obtained obtained loss destroyed recover exp-tick exp-tick"
            + " village-gold heal exp-tick cry-1");
        // Nothing is left on the screen but the last message.
        Check(TextOf<MessageWindow>() == "Chapter complete");
        Check(_map.Interface.GetChildren().All(child => child == _map.Panel || child == _map.Terrain || child is MessageWindow));
    }

    /// <summary>The experience and the stats go up with their sounds, and hurrying them shows how they end.</summary>
    private async Task CheckExperience()
    {
        await OpenGame();
        // A point goes up in each frame.
        var scale = Engine.TimeScale;
        Engine.TimeScale = 1;
        var state = _map.Battle.State;
        var playback = _map.Battle.Playback;
        var sigurd = state.Unit(0);
        var own = sigurd.PersonalStats!;
        var gains = new Stats(1, 0, 0, 2, 0, 0, 0, 1);
        var better = sigurd with
        {
            Level = 6,
            Experience = 20,
            PersonalStats = own with { Hp = own.Hp + 1, Skill = own.Skill + 2, Luck = own.Luck + 1 },
        };
        const string Before = "Sigurd  Lv 6|HP|35|Strength|14|Magic|0|Skill|11|Speed|12|Luck|7|Defense|9|Resistance|3";
        const string First = "Sigurd  Lv 6|HP|36|+1|Strength|14|Magic|0|Skill|11|Speed|12|Luck|7|Defense|9|Resistance|3";
        const string Second = "Sigurd  Lv 6|HP|36|+1|Strength|14|Magic|0|Skill|13|+2|Speed|12|Luck|7|Defense|9|Resistance|3";
        const string All = "Sigurd  Lv 6|HP|36|+1|Strength|14|Magic|0|Skill|13|+2|Speed|12|Luck|8|+1|Defense|9|Resistance|3";
        var bars = new List<int>();
        var levels = new List<string>();
        var heard = new List<string>();
        // Where the value of each stat ends.
        var edges = new HashSet<float>();
        // In which frame each of them came, and the counter stopped.
        var barFrames = new List<int>();
        var soundFrames = new List<int>();
        var silence = 0;
        Screens.Sound.Began += Hear;

        // 70 + 50: up to 99, and again from 0.
        var show = Show(state.With(better), new ExperienceGained(0, 50), new LevelGained(0, 6, gains));
        await Until(() => playback.IsWaitingForPlayer);
        await Frames(1);
        Check(bars.SequenceEqual([.. Enumerable.Range(70, 30), .. Enumerable.Range(0, 21)]));
        Check(levels.SequenceEqual([Before, First, Second, All]));
        Check(heard.SequenceEqual(["exp-start 70 ", $"level-up  {Before}", $"stat-gain  {Before}", $"stat-gain  {First}", $"stat-gain  {Second}"]));
        Check(edges.Count == 1);
        // As measured in the original. What comes in a frame may be seen in the next one.
        CheckFrames(barFrames[0], soundFrames[0], 32);
        CheckFrames(soundFrames[0], barFrames[^1], 50);
        CheckFrames(barFrames[^1], silence, 0);
        // The music goes down for 16 frames, with the window already open.
        CheckFrames(barFrames[^1], soundFrames[1], 66);
        CheckFrames(soundFrames[1], soundFrames[2], 107);
        CheckFrames(soundFrames[2], soundFrames[3], 40);
        CheckFrames(soundFrames[3], soundFrames[4], 40);
        playback.Hurry();
        await show;

        // Without a new level, and exactly up to one, which leaves nothing.
        await Show(state.With(sigurd with { Experience = 42 }), new ExperienceGained(0, 12));
        Check(bars.SequenceEqual(Enumerable.Range(30, 13)));
        await Show(state.With(sigurd), new ExperienceGained(0, 100));
        Check(bars.SequenceEqual([.. Enumerable.Range(0, 100), 0]));

        // Hurried before it begins, and halfway. The first time it shows the end, and the second one closes it.
        // The new level is hurried while the music goes down, with its sound, and with its first stat.
        foreach (var (from, sounds) in new[] { (70, 0), (85, 1), (10, 2) })
        {
            show = Show(state.With(better), new ExperienceGained(0, 50), new LevelGained(0, 6, gains));
            await Until(() => bars.LastOrDefault(-1) == from);
            playback.Hurry();
            await Frames(3);
            Check(bars[^1] == 20 && !Screens.Sound.IsBusy && levels.Count == 0);
            Check(heard.Count == (from == 70 ? 0 : 1));
            playback.Hurry();
            await Until(() => levels.Count > 0);
            Check(levels.SequenceEqual([Before]));
            // What came before the new level is the sound of the experience, if there was time for it.
            var before = from == 70 ? 0 : 1;
            // A stat is seen right after it is heard.
            await Until(() => heard.Count == before + sounds && levels.Count == Math.Max(sounds, 1));
            Check(Screens.Sound.IsQuiet);
            var gained = heard.Count(sound => sound.StartsWith("stat-gain"));
            playback.Hurry();
            await Frames(3);
            Check(levels[^1] == All && playback.IsWaitingForPlayer && !show.IsCompleted);
            Check(heard.Count(sound => sound.StartsWith("stat-gain")) == gained && !Screens.Sound.IsBusy);
            // Nothing is left over: neither a sound that comes late nor the music low.
            await Frames(40);
            Check(heard.Count == before + sounds && !Screens.Sound.IsBusy && !Screens.Sound.IsQuiet && IsVolume(1));
            playback.Hurry();
            await show;
            await Frames(2);
            Check(TextOf<LevelWindow>() == "" && TextOf<ExperienceWindow>() == "");
        }

        // With a staff or a strike: a point of HP in each frame, and a tick in one of seven.
        var hp = new List<string>();
        var hurt = state.With(state.Unit(1) with { Hp = 5 });
        var foe = state.UnitAt(new Tile(51, 14))!.Id;
        var fighter = new FighterForecast(foe, 0, null, 0, 0, 0, 0, 0, 0, 0, 0, 0, false);
        foreach (var (source, begun) in new (HealingSource, BattleEvent)[]
            {
                (HealingSource.Staff, new StaffUsed(0, 0, 1)),
                (HealingSource.Strike, new FightStarted(new BattleForecast(1, fighter, fighter with { UnitId = 1 }))),
            })
        {
            hp.Clear();
            Screens.Sound.Began += HearHp;
            GetTree().ProcessFrame += WatchHp;
            await playback.Show([begun, new UnitHealed(1, 5, 23, source, 0)], hurt, hurt.With(hurt.Unit(1) with { Hp = 23 }));
            GetTree().ProcessFrame -= WatchHp;
            Screens.Sound.Began -= HearHp;
            Check(hp.Where(text => !text.StartsWith("exp-tick")).SequenceEqual(Enumerable.Range(5, 19).Select(value => $"{value}/33")));
            Check(hp.Where(text => text.StartsWith("exp-tick")).SequenceEqual(["exp-tick 6/33", "exp-tick 13/33", "exp-tick 20/33"]));
        }

        Screens.Sound.Began -= Hear;
        Engine.TimeScale = scale;

        string? HpShown() => _map.Interface.GetChildren().OfType<HpWindow>().SelectMany(LabelsIn).LastOrDefault()?.Text;

        void WatchHp()
        {
            if (HpShown() is { } text && !hp.Contains(text))
            {
                hp.Add(text);
            }
        }

        void HearHp(string name)
        {
            if (name == "exp-tick")
            {
                hp.Add($"{name} {HpShown()}");
            }
        }

        async Task Show(BattleState after, params BattleEvent[] events)
        {
            bars.Clear();
            levels.Clear();
            heard.Clear();
            barFrames.Clear();
            soundFrames.Clear();
            silence = 0;
            GetTree().ProcessFrame += Watch;
            await playback.Show(events, state, after);
            GetTree().ProcessFrame -= Watch;
        }

        void Watch()
        {
            if (_map.Interface.GetChildren().OfType<ExperienceWindow>().SingleOrDefault() is { } window && bars.LastOrDefault(-1) != window.Total)
            {
                bars.Add(window.Total);
                barFrames.Add(Now());
            }

            // Nothing else sounds before the new level.
            if (heard.Count == 1 && silence == 0 && !Screens.Sound.IsBusy)
            {
                silence = Now();
            }

            if (TextOf<LevelWindow>() is { Length: > 0 } text && levels.LastOrDefault() != text)
            {
                levels.Add(text);
            }

            // The first label is the title.
            edges.UnionWith(_map.Interface.GetChildren().OfType<LevelWindow>().SelectMany(LabelsIn).Skip(1)
                .Where(label => char.IsAsciiDigit(label.Text.FirstOrDefault())).Select(label => label.GetGlobalRect().End.X));
        }

        void Hear(string name)
        {
            heard.Add($"{name} {_map.Interface.GetChildren().OfType<ExperienceWindow>().SingleOrDefault()?.Total} {TextOf<LevelWindow>()}");
            soundFrames.Add(Now());
        }

        static int Now() => (int)Engine.GetProcessFrames();

        void CheckFrames(int from, int to, int expected, [CallerLineNumber] int line = 0) =>
            Check(Math.Abs(to - from - expected) <= 1, $"{to - from} frames, not {expected}", line);

        async Task Until(Func<bool> isSo)
        {
            for (var i = 0; !isSo() && i < 1000; i++)
            {
                await Frames(1);
            }

            Check(isSo());
        }
    }

    /// <summary>Lets the enemies win.</summary>
    private async Task CheckDefeat()
    {
        await OpenGame();
        var keyboard = new Keyboard(this);
        while (_map.Battle.Step != BattleStep.Over && _map.Battle.State.Turn < 40)
        {
            if (_map.Battle.Step == BattleStep.Busy)
            {
                _map.Battle.Playback.Hurry();
                await Frames(1);
                continue;
            }

            await Tap(PhysicalKey(Key.M));
            await keyboard.ChooseOption("End turn");
        }

        Check(_map.Battle.State.Units.All(unit => unit.Character.Id != 1));
        var end = _map.Interface.GetChildren().OfType<GameOverScreen>().Single();
        Check(_map.Battle.Step == BattleStep.Over && end.GetGlobalRect() == GetViewport().GetVisibleRect());
        // Whoever was hurrying the last phase still sees it. The map is behind, and nothing moves it.
        var (tile, place, left) = (_map.Cursor.Tile, _map.Cursor.Position, Frame.Left);
        var mouse = new Mouse(this);
        Check(!end.IsSeen);
        await mouse.Click(new Vector2(1200, 360), MouseButton.Left);
        await mouse.Click(new Vector2(80, 360), MouseButton.Left);
        await keyboard.Accept();
        await Tap(PhysicalKey(Key.M));
        Check(!end.IsSeen && _map.Battle.Step == BattleStep.Over && MenuText == "");
        while (!end.IsSeen)
        {
            await Frames(1);
        }

        await Tap(PhysicalKey(Key.Left));
        await Hold(PhysicalKey(Key.A), 0.5);
        await mouse.Click(new Vector2(1200, 360), MouseButton.Left);
        Check(MenuText == "Return to title");
        await keyboard.Back();
        Check(_map.Cursor.Tile == tile && _map.Cursor.Position == place && Frame.Left == left);
        await Seconds(1);
        Check(Screens.Sound.Song == "game-over" && !Screens.Sound.IsWalking && !Screens.Sound.IsQuiet);
        await CheckEndMenu(keyboard);
    }

    /// <summary>What comes after winning, with each device.</summary>
    private async Task CheckEnding()
    {
        var won = _map.Battle.State;
        List<string> opened = [];
        var result = Error.Ok;
        var open = About.OpenPage;
        About.OpenPage = page =>
        {
            opened.Add(page);
            return result;
        };
        try
        {
            foreach (var device in new Device[] { new Keyboard(this), new Mouse(this), new Gamepad(this) })
            {
                // Whoever was hurrying the last event has not closed it.
                Check(_map.Battle.Step == BattleStep.Menu && OpenedMenu.SelectedText == "Return to title");
                Check(MenuText.Contains("The prologue is as far as this version goes")
                    && MenuText.Contains("|github.com/dvillas28/fe4-rebirth/issues|")
                    && MenuText.Contains($"|FE4 Rebirth v{ProjectSettings.GetSetting("application/config/version")}|"));
                Check(GetViewport().GetVisibleRect().Encloses(OpenedMenu.GetGlobalRect()));
                var place = OpenedMenu.GetGlobalRect();
                (result, _) = (Error.Ok, opened.RemoveAll(_ => true));
                await device.ChooseOption("Send feedback");
                Check(opened.SequenceEqual(["https://github.com/dvillas28/fe4-rebirth/issues"]) && MenuText.Contains("|The page opens in your browser.|"));
                result = Error.Failed;
                await device.ChooseOption("Send feedback");
                Check(MenuText.Contains("|The browser could not be opened.") && OpenedMenu.GetGlobalRect() == place);

                // The map can be looked at, and then the menu is there again.
                await device.Back();
                Check(_map.Battle.Step == BattleStep.Over && MenuText == "");
                await device.OpenMapMenu();
                await device.ChooseOption("Return to title");
                await Frames(2);
                Check(Screens is { Map: null, Title: not null });
                Check(LabelsIn(Screens.Title!).Any(label => label.Text == About.Version));

                await device.ChooseInTitle("New game");
                await GoToBattle();
                Check(_map.Battle.State is { Turn: 1, Outcome: BattleOutcome.Undecided } && _map.Battle.Step == BattleStep.Free);
                if (device is not Gamepad)
                {
                    _map.Battle.Restart(won);
                    for (var i = 0; _map.Battle.Step == BattleStep.Busy && i < 100; i++)
                    {
                        await device.Hurry();
                    }
                }
            }
        }
        finally
        {
            About.OpenPage = open;
        }
    }

    private ChoiceMenu OpenedMenu => _map.Interface.GetChildren().OfType<ChoiceMenu>().Single(menu => menu.Visible);

    /// <summary>
    /// Wins the prologue only with the keyboard. Everybody but Arden visits the villages in reach, attacks whom they hurt the
    /// most, or goes towards a castle of the enemy, as far as the rest let them. Whoever is badly hurt goes home to heal.
    /// </summary>
    private async Task CheckVictory()
    {
        await OpenGame();
        var keyboard = new Keyboard(this);
        var holyBlood = HolyBloodData.Load(Path.Combine(DataFolder, "holy-blood.json"));
        var terrain = TerrainData.Load(Path.Combine(DataFolder, "terrain.json"));
        var combat = CombatData.Load(Path.Combine(DataFolder, "combat.json"));
        var forecaster = new BattleForecaster(combat, terrain, holyBlood, GameData.Load(DataFolder).Items);
        var seats = CastleSeatData.Load(Path.Combine(DataFolder, "castle-seats.json")).FirstGeneration;
        var (visited, healed) = (0, 0);
        while (_map.Battle.State.Outcome == BattleOutcome.Undecided && _map.Battle.State.Turn < 100)
        {
            foreach (var id in _map.Battle.State.AllUnits.Where(unit => unit.Army == 0 && unit.Id != ArdenId).Select(unit => unit.Id).ToArray())
            {
                var state = _map.Battle.State;
                if (_map.Battle.Step == BattleStep.Free
                    && state.AllUnits.FirstOrDefault(unit => unit.Id == id) is { } unit
                    && UnitChoices.CanAct(state, unit)
                    && (unit.InsideCastle is null || unit.Hp == UnitStats.MaxHp(unit)))
                {
                    await Play(unit, new UnitChoices(state, id, terrain, holyBlood, forecaster));
                }
            }

            if (_map.Battle.Step != BattleStep.Free && _map.Battle.State.Outcome == BattleOutcome.Undecided)
            {
                throw new InvalidOperationException($"The game still waits for something: {_map.Battle.Step}, {MenuText}.");
            }

            if (_map.Battle.Step == BattleStep.Free)
            {
                await Tap(PhysicalKey(Key.M));
                await keyboard.ChooseOption("End turn");
                await UntilOver();
            }
        }

        GD.Print($"The prologue ended in turn {_map.Battle.State.Turn}: {_map.Battle.State.Outcome}, {visited} villages visited, {healed} went home to heal.");
        Check(_map.Battle.State.Outcome == BattleOutcome.Won && visited > 0);
        Check(TextOf<MessageWindow>() == "Chapter complete");
        Check(Screens.Sound.Song == "ending" && !Screens.Sound.IsWalking && !Screens.Sound.IsQuiet);
        await CheckEnding();

        async Task Play(BattleUnit unit, UnitChoices choices)
        {
            var state = _map.Battle.State;
            var stops = (from y in Enumerable.Range(0, state.Map.Height)
                         from x in Enumerable.Range(0, state.Map.Width)
                         where choices.CanEndAt(new Tile(x, y))
                         select new Tile(x, y)).ToArray();
            foreach (var (action, text) in new[] { (PlaceAction.Seize, "Seize"), (PlaceAction.Visit, "Visit") })
            {
                if (stops.FirstOrDefault(stop => choices.PlaceActionsAt(stop).Contains(action)) is { } place && place != default)
                {
                    visited += action == PlaceAction.Visit ? 1 : 0;
                    await GoAnd(unit, place, text);
                    return;
                }
            }

            var foes = state.Units.Where(foe => state.RelationBetween(unit, foe) == Allegiance.Enemy && foe.EquippedSlot is not null)
                .Select(foe => (Range: MovementRange.Of(state, foe.Id, terrain, holyBlood), Harm: HarmOf(state, foe, unit)))
                .ToArray();
            // They wait for most of the enemies near home, and then go out for the rest.
            var isWaiting = foes.Length > 14;
            var limit = isWaiting ? unit.Hp / 2.5 : unit.Hp / 1.3;
            var isHurt = unit.Hp * 5 < UnitStats.MaxHp(unit) * 3;
            var best = (isHurt ? [] : state.Units.SelectMany(foe => foe.Army == 0 ? [] : choices.AttacksOn(foe.Id)))
                .Where(attack => DangerAt(attack.Destination) < limit)
                .Select(attack => (Attack: attack, Value: ValueOf(state, unit, attack)))
                .OrderByDescending(option => option.Value).FirstOrDefault();
            if (best.Attack is { } chosen && best.Value > 0)
            {
                await Start(unit);
                await keyboard.Choose(VectorOf(state.Unit(chosen.TargetId).Position));
                var others = choices.AttacksOn(chosen.TargetId).ToList();
                for (var i = others.FindIndex(attack => attack == chosen); i > 0; i--)
                {
                    await Tap(PhysicalKey(Key.Right));
                }

                await keyboard.Accept();
                await UntilOver();
                // In their second move, the riders stay. If they cannot move, they are asked right away.
                if (_map.Battle.Step == BattleStep.Moving)
                {
                    await keyboard.Back();
                    await UntilOver();
                }

                if (_map.Battle.Step == BattleStep.Menu)
                {
                    await keyboard.ChooseOption("Wait");
                    await UntilOver();
                }

                return;
            }

            if (isHurt && stops.Contains(new Tile(HomeGate.X, HomeGate.Y)))
            {
                healed++;
                await GoAnd(unit, new Tile(HomeGate.X, HomeGate.Y), "Enter");
                return;
            }

            // The bridge to the last castle only comes down after the other one falls.
            var gates = state.Locations
                .Where(place => !state.DestroyedLocations.Contains(place.Id)
                    && state.CastleOwners.TryGetValue(place.Id, out var owner)
                    && state.Armies[ChapterData.PlayerArmy].Relations[owner] == Allegiance.Enemy)
                .Select(BattleState.EntranceOf)
                .Prepend(new Tile(HomeGate.X, HomeGate.Y))
                .ToArray();
            var way = gates.Skip(isHurt || isWaiting ? 0 : 1).Select(end => WayTo(state, end, unit))
                .FirstOrDefault(way => way.ContainsKey(choices.Start)) ?? new() { [choices.Start] = 0 };
            // Only Sigurd takes castles, so the rest leave him the gates.
            var nearest = stops.Where(stop => choices.CanWaitAt(stop) && !gates.Contains(stop))
                .OrderBy(stop => Math.Max(0, DangerAt(stop) - limit))
                .ThenBy(stop => way.GetValueOrDefault(stop, int.MaxValue))
                .First();
            await GoAnd(unit, nearest, "Wait");

            double DangerAt(Tile tile) => foes.Where(foe => foe.Range.CanAttack(tile) || foe.Range.CanStopAt(tile)).Sum(foe => foe.Harm);
        }

        // What a unit is expected to take from another, if it reaches it.
        double HarmOf(BattleState state, BattleUnit foe, BattleUnit unit)
        {
            var fighter = forecaster.Of(state, foe.Id, foe.EquippedSlot!.Value, unit.Id, false).Attacker;
            return fighter.Damage * fighter.HitChance / 100.0 * (fighter.FollowsUp ? 2 : 1);
        }

        async Task Start(BattleUnit unit)
        {
            await keyboard.Choose(VectorOf(unit.Position));
            if (unit.InsideCastle is not null)
            {
                await keyboard.ChooseSeat(CastleSeatData.SeatOf(seats, unit.Character.GenerationId!.Value));
                await keyboard.ChooseCommand("Sortie");
            }
        }

        async Task GoAnd(BattleUnit unit, Tile place, string option)
        {
            await Start(unit);
            await keyboard.Choose(VectorOf(place));
            await UntilOver();
            await keyboard.ChooseOption(option);
            await UntilOver();
        }

        // What it is expected to take from the enemy, less some of what it is expected to lose. Never at the risk of falling.
        double ValueOf(BattleState state, BattleUnit unit, AttackChoice attack)
        {
            var there = state.With(unit with { Position = attack.Destination });
            var forecast = forecaster.Of(there, unit.Id, attack.Slot, attack.TargetId, attack.IsAssault);
            var (own, other) = (forecast.Attacker, forecast.Defender);
            var taken = Math.Min(state.Unit(attack.TargetId).Hp, own.Attacks * own.Damage * own.HitChance / 100.0);
            return other.HitChance > 0 && other.Attacks * other.Damage >= unit.Hp
                ? 0
                : taken - other.Attacks * other.Damage * other.HitChance / 300.0;
        }

        async Task UntilOver()
        {
            while (_map.Battle.Step == BattleStep.Busy)
            {
                _map.Battle.Playback.Hurry();
                await Frames(1);
            }

            await Frames(2);
        }

        // How much movement there is from each tile to the castle, whoever is on the way. Nobody goes
        // on the edge of the map.
        Dictionary<Tile, int> WayTo(BattleState state, Tile end, BattleUnit unit)
        {
            var movement = UnitStats.Movement(unit).Total * 10;
            var way = new Dictionary<Tile, int> { [end] = 0 };
            var pending = new PriorityQueue<Tile, int>();
            pending.Enqueue(end, 0);
            while (pending.TryDequeue(out var tile, out _))
            {
                var cost = terrain.MoveCostOf(state.Map.TerrainAt(tile), unit.Class.MovementType);
                Tile[] around = [tile with { X = tile.X - 1 }, tile with { X = tile.X + 1 }, tile with { Y = tile.Y - 1 }, tile with { Y = tile.Y + 1 }];
                foreach (var next in around)
                {
                    if (cost is { } step
                        && next.X > 0 && next.Y > 0 && next.X < state.Map.Width - 1 && next.Y < state.Map.Height - 1
                        && terrain.MoveCostOf(state.Map.TerrainAt(next), unit.Class.MovementType) <= movement
                        && way[tile] + step < way.GetValueOrDefault(next, int.MaxValue))
                    {
                        way[next] = way[tile] + step;
                        pending.Enqueue(next, way[next]);
                    }
                }
            }

            return way;
        }
    }

    private const string SettingsFile = "user://input-check.cfg";
    private const string SavesFolder = "user://input-check-saves";
    private const string MapMenu = "Options|Controls|Save|End turn|Return to title";

    private static readonly Vector2I Sigurd = new(60, 13);
    private static readonly Vector2I Barbarian = new(51, 14);
    private static readonly Vector2I HomeGate = new(60, 12);

    // Where Arden guards.
    private static readonly Vector2I Post = new(60, 10);
    private static readonly Vector2I CastleWall = new(59, 9);
    private const int ArdenId = 28;

    private CastleScreen Castle => _map.Interface.GetChildren().OfType<CastleScreen>().Single(screen => screen.Visible);

    private TownScreen Town => _map.Interface.GetChildren().OfType<TownScreen>().Single(screen => screen.Visible);

    private string TownText => TextOf<TownScreen>();

    private UnitSheetScreen Sheet => _map.Interface.GetChildren().OfType<UnitSheetScreen>().Single(screen => screen.Visible);

    private string SheetText => TextOf<UnitSheetScreen>();

    private BattleUnit Noish => _map.Battle.State.Unit(1);

    private static BattleUnit Home(BattleUnit unit) => unit with { InsideCastle = 0, Position = new Tile(HomeGate.X, HomeGate.Y) };

    private static Vector2I VectorOf(Tile tile) => new(tile.X, tile.Y);

    private static Tile TileOf(Vector2I tile) => new(tile.X, tile.Y);

    private string MenuText => TextOf<ChoiceMenu>();

    private string ForecastText => TextOf<ForecastWindow>();

    private void DeleteSettings()
    {
        File.Delete(ProjectSettings.GlobalizePath(SettingsFile));
        // See WithOriginalLetters.
        if (_font != TextFont.Modern)
        {
            var settings = GameSettings.Load();
            settings.Font = _font;
            settings.Save();
        }
    }

    /// <summary>Opens the whole game again, because what surrounds the map could keep the input from it.</summary>
    private async Task OpenGame()
    {
        await OpenGameToWatch();
        await UntilReady();
    }

    /// <summary>The same, but the events of the beginning go on.</summary>
    private async Task OpenGameToWatch()
    {
        await OpenTitle();
        await new Keyboard(this).ChooseInTitle("New game");
        Check(Screens.Title is null);
        // The checks of the opening watch it. For the rest it would only take time.
        Screens.Opening!.End();
        _openings++;
        _map = Screens.Map!;
        await Frames(2);
    }

    private async Task OpenTitle()
    {
        await OpenTitleToWatch();
        Screens.Title!.ShowMenu();
        await Frames(2);
    }

    /// <summary>The same, but it is still being put together and has no menu.</summary>
    private async Task OpenTitleToWatch()
    {
        foreach (var old in GetChildren())
        {
            old.Free();
        }

        AddChild(GD.Load<PackedScene>("res://Main.tscn").Instantiate());
        await Frames(2);
    }

    /// <summary>Waits until the game expects something from the player. It skips the events.</summary>
    private async Task UntilReady()
    {
        for (var i = 0; _map.Battle.Step == BattleStep.Busy; i++)
        {
            if (i == 400)
            {
                throw new InvalidOperationException("The game has been busy for too long.");
            }

            Scene.SkipEvent();
            await Seconds(0.1);
        }

        await Frames(2);
    }

    private string TextOf<T>()
        where T : Control => string.Join(
            "|",
            _map.Interface.GetChildren().OfType<T>().Where(window => window.Visible).SelectMany(LabelsIn)
                .Select(label => label.Text).Where(text => text.Length > 0));

    private static IEnumerable<Label> LabelsIn(Node node) => node.FindChildren("*", "Label", true, false).Cast<Label>();

    /// <summary>One way to play. None of them may use anything of the others.</summary>
    private abstract class Device(InputCheck check)
    {
        protected InputCheck Game => check;

        protected MapScreen Map => check._map;

        public abstract Task Choose(Vector2I tile);

        public abstract Task ChooseOption(string text);

        /// <summary>Accepts the attack on a target.</summary>
        public abstract Task Confirm(Vector2I target);

        public abstract Task Back();

        /// <summary>In the forecast, goes to the next weapon or to the one before.</summary>
        public abstract Task ChangeWeapon(bool isNext);

        /// <summary>In the forecast of the classic way, goes to the next enemy or to the one before.</summary>
        /// <param name="tile">Where that enemy is, for the mouse.</param>
        public abstract Task ChangeTarget(bool isNext, Vector2I tile);

        /// <summary>Chooses who sits there, inside the castle.</summary>
        public abstract Task ChooseSeat(int seat);

        /// <summary>Of whoever is marked inside the castle.</summary>
        public abstract Task ChooseCommand(string text);

        public abstract Task LeaveCastle();

        public abstract Task ChooseTab(TownTab tab);

        /// <summary>Of the town, by its place in the list.</summary>
        public abstract Task ChooseItem(int index);

        /// <summary>Whether the player is sure of what the town asks.</summary>
        public abstract Task Answer(bool isYes);

        public abstract Task LeaveTown();

        /// <summary>Of who is on a tile.</summary>
        public abstract Task OpenSheet(Vector2I tile);

        /// <summary>In the sheet: an item, or a skill, which are counted after the items.</summary>
        public abstract Task Mark(int index);

        /// <summary>Goes to the sheet of the next unit.</summary>
        public abstract Task NextUnit();

        public abstract Task CloseSheet();

        /// <summary>From the menu of the title.</summary>
        public abstract Task ChooseInTitle(string text);

        /// <summary>To save, to load or to delete, by its number.</summary>
        public abstract Task ChooseSlot(int number);

        /// <summary>Whether the game that was in the slot can go.</summary>
        public abstract Task AnswerInSaves(bool isYes);

        public abstract Task LeaveSaves();

        /// <summary>In the controls: another page, by its place.</summary>
        public abstract Task ChoosePage(ControlsScreen screen, int page);

        /// <summary>In a menu, changes the option marked to the value before, or to the one after.</summary>
        /// <param name="menu">Where it is, for the mouse.</param>
        public abstract Task Change(ChoiceMenu menu, bool isNext);

        /// <summary>What the player does to make what is shown go faster.</summary>
        public abstract Task Hurry();

        /// <summary>On an empty tile.</summary>
        public Task OpenMapMenu() => Choose(new Vector2I(56, 15));
    }

    private sealed class Mouse(InputCheck check) : Device(check)
    {
        public async Task Point(Vector2I tile)
        {
            Map.Camera.Follow(tile.X * MapFrame.TileSize, tile.Y * MapFrame.TileSize);
            await Game.MoveMouse(Game.ScreenPosition(tile), Vector2.One);
        }

        public override async Task Choose(Vector2I tile)
        {
            await Point(tile);
            await Click(Game.ScreenPosition(tile), MouseButton.Left);
        }

        public override async Task ChooseOption(string text)
        {
            var label = Map.Interface.GetChildren().OfType<ChoiceMenu>().Where(menu => menu.Visible)
                .SelectMany(LabelsIn).Single(label => label.Text == text);
            var place = label.GetGlobalRect().GetCenter();
            await Game.MoveMouse(place, Vector2.One);
            await Click(place, MouseButton.Left);
        }

        public override Task Confirm(Vector2I target) => Click(Game.ScreenPosition(target), MouseButton.Left);

        public override Task Back() => Click(Game.ScreenPosition(new Vector2I(56, 15)), MouseButton.Right);

        public override Task ChangeWeapon(bool isNext) =>
            ClickText(isNext ? "›" : "‹", Map.Interface.GetChildren().OfType<ForecastWindow>().Single(window => window.Visible));

        public override Task ChangeTarget(bool isNext, Vector2I tile) => Click(Game.ScreenPosition(tile), MouseButton.Left);

        public override Task ChooseSeat(int seat)
        {
            return Click(Game.Castle.SeatPlaces[seat].GetCenter(), MouseButton.Left);
        }

        public override Task ChooseCommand(string text) => ClickText(text);

        public override Task LeaveCastle() => ClickText("Back");

        public override Task ChooseTab(TownTab tab) => ClickText(tab == TownTab.TakeOut ? "Take out" : tab.ToString(), Game.Town);

        public override Task ChooseItem(int index)
        {
            var list = Game.Town.FindChildren("*", "ScrollContainer", true, false).Single().GetChild(0);
            return Click(list.GetChild<Control>(index).GetGlobalRect().GetCenter(), MouseButton.Left);
        }

        public override Task Answer(bool isYes) => ClickText(isYes ? "Yes" : "No", Game.Town);

        public override Task LeaveTown() => ClickText("Leave", Game.Town);

        public override async Task OpenSheet(Vector2I tile)
        {
            await Point(tile);
            await Click(Game.ScreenPosition(tile), MouseButton.Right);
        }

        public override Task Mark(int index)
        {
            var name = index < 2 ? new[] { "Steel sword", "Iron lance" }[index] : "Pursuit";
            return Game.MoveMouse(LabelsIn(Game.Sheet).First(label => label.Text == name).GetGlobalRect().GetCenter(), Vector2.One);
        }

        public override Task NextUnit() => ClickText(">", Game.Sheet);

        public override Task CloseSheet() => ClickText("Back", Game.Sheet);

        public override async Task ChooseInTitle(string text)
        {
            await Game.WheelTo(text);
            var place = LabelsIn(Game.Screens.Title!.Menu).Single(label => label.Text == text).GetGlobalRect().GetCenter();
            await Game.MoveMouse(place, Vector2.One);
            await Click(place, MouseButton.Left);
        }

        public override Task ChooseSlot(int number) => ClickText($"Slot {number}", Game.Saves);

        public override Task AnswerInSaves(bool isYes) => ClickText(!isYes ? "Cancel" : Game.Screens.Title is null ? "Replace" : "Delete", Game.Saves);

        public override Task LeaveSaves() => ClickText("Back", Game.Saves);

        public override Task ChoosePage(ControlsScreen screen, int page) => ClickText(ControlsScreen.Pages[page].Name, screen);

        public override Task Change(ChoiceMenu menu, bool isNext) => Click(
            LabelsIn(menu).Where(label => label.Text == (isNext ? "›" : "‹")).ElementAt(menu.Selected).GetGlobalRect().GetCenter(),
            MouseButton.Left);

        public override Task Hurry() => Click(new Vector2(640, 400), MouseButton.Left);

        private Task ClickText(string text) => ClickText(text, Game.Castle);

        private Task ClickText(string text, Control window) =>
            Click(LabelsIn(window).Single(label => label.Text == text).GetGlobalRect().GetCenter(), MouseButton.Left);

        public async Task Click(Vector2 place, MouseButton button)
        {
            await Game.Press(button, place, true);
            await Game.Press(button, place, false);
        }
    }

    private abstract class Buttons(
        InputCheck check,
        InputEvent accept,
        InputEvent back,
        InputEvent left,
        InputEvent right,
        InputEvent up,
        InputEvent down,
        InputEvent next,
        InputEvent sheet)
        : Device(check)
    {
        public override async Task Choose(Vector2I tile)
        {
            await Point(tile);
            await Accept();
        }

        public async Task Point(Vector2I tile)
        {
            for (var i = 0; Map.Cursor.Tile != tile; i++)
            {
                if (i == 100)
                {
                    throw new InvalidOperationException($"The cursor does not reach {tile}. It is at {Map.Cursor.Tile}.");
                }

                var way = tile - Map.Cursor.Tile;
                await Game.Tap(way.X < 0 ? left : way.X > 0 ? right : way.Y < 0 ? up : down);
            }
        }

        public override async Task ChooseOption(string text)
        {
            var menu = Map.Interface.GetChildren().OfType<ChoiceMenu>().Last(menu => menu.Visible);
            for (var i = 0; menu.SelectedText != text; i++)
            {
                if (i == 20)
                {
                    throw new InvalidOperationException($"The menu has no {text}: {Game.MenuText}.");
                }

                await Game.Tap(down);
            }

            await Accept();
        }

        public override async Task ChooseSeat(int seat)
        {
            if (Game.Castle.IsChoosingCommand)
            {
                await Back();
            }

            while (Game.Castle.Seat != seat)
            {
                var (across, along) = (seat % 4 - Game.Castle.Seat % 4, seat / 4 - Game.Castle.Seat / 4);
                await Game.Tap(across < 0 ? left : across > 0 ? right : along < 0 ? up : down);
            }

            await Accept();
        }

        public override async Task ChooseCommand(string text)
        {
            for (var i = 0; Game.Castle.SelectedCommand != text; i++)
            {
                if (i == 10)
                {
                    throw new InvalidOperationException($"The castle has no {text}.");
                }

                await Game.Tap(right);
            }

            await Accept();
        }

        public override async Task LeaveCastle()
        {
            if (Game.Castle.IsChoosingCommand)
            {
                await Back();
            }

            await Back();
        }

        public override async Task ChooseTab(TownTab tab)
        {
            while (Game.Town.Tab != tab)
            {
                await Game.Tap(Game.Town.Tab < tab ? right : left);
            }
        }

        public override async Task ChooseItem(int index)
        {
            for (var i = 0; Game.Town.Selected != index; i++)
            {
                if (i == 10)
                {
                    throw new InvalidOperationException($"The town has no item {index}.");
                }

                await Game.Tap(Game.Town.Selected < index ? down : up);
            }

            await Accept();
        }

        public override async Task Answer(bool isYes)
        {
            if (Game.Town.IsYes != isYes)
            {
                await Game.Tap(right);
            }

            await Accept();
        }

        public override Task LeaveTown() => Back();

        public override async Task OpenSheet(Vector2I tile)
        {
            await Point(tile);
            await Game.Tap(sheet);
        }

        public override async Task Mark(int index)
        {
            while (Game.Sheet.Selected != index)
            {
                await Game.Tap(Game.Sheet.Selected < index ? down : up);
            }
        }

        public override Task NextUnit() => Game.Tap(next);

        public override Task CloseSheet() => Back();

        public override async Task ChooseInTitle(string text)
        {
            for (var i = 0; Game.Screens.Title!.Menu.SelectedText != text; i++)
            {
                if (i == 20)
                {
                    throw new InvalidOperationException($"The title has no {text}.");
                }

                await Game.Tap(down);
            }

            await Accept();
        }

        public override async Task ChooseSlot(int number)
        {
            for (var i = 0; Game.Saves.Selected != number - 1; i++)
            {
                if (i == 10)
                {
                    throw new InvalidOperationException($"There is no slot {number}.");
                }

                await Game.Tap(down);
            }

            await Accept();
        }

        public override async Task AnswerInSaves(bool isYes)
        {
            if (Game.Saves.IsYes != isYes)
            {
                await Game.Tap(right);
            }

            await Accept();
        }

        public override Task LeaveSaves() => Back();

        public override async Task ChoosePage(ControlsScreen screen, int page)
        {
            // The two ways to change it.
            await Game.Tap(right);
            await Game.Tap(right);
            await Game.Tap(left);
            while (screen.Page != page)
            {
                await Game.Tap(next);
            }
        }

        public override Task Change(ChoiceMenu menu, bool isNext) => Game.Tap(isNext ? right : left);

        public override Task Hurry() => Accept();

        public override Task Confirm(Vector2I target) => Accept();

        public override Task Back() => Game.Tap(back);

        public override Task ChangeWeapon(bool isNext) => Game.Tap(isNext ? right : left);

        public override Task ChangeTarget(bool isNext, Vector2I tile) => Game.Tap(isNext ? down : up);

        public Task Accept() => Game.Tap(accept);
    }

    private sealed class Keyboard(InputCheck check) : Buttons(
        check,
        PhysicalKey(Key.Enter),
        PhysicalKey(Key.Escape),
        PhysicalKey(Key.Left),
        PhysicalKey(Key.Right),
        PhysicalKey(Key.Up),
        PhysicalKey(Key.Down),
        PhysicalKey(Key.E),
        PhysicalKey(Key.R));

    private sealed class Gamepad(InputCheck check) : Buttons(
        check,
        new InputEventJoypadButton { ButtonIndex = JoyButton.A },
        new InputEventJoypadButton { ButtonIndex = JoyButton.B },
        new InputEventJoypadButton { ButtonIndex = JoyButton.DpadLeft },
        new InputEventJoypadButton { ButtonIndex = JoyButton.DpadRight },
        new InputEventJoypadButton { ButtonIndex = JoyButton.DpadUp },
        new InputEventJoypadButton { ButtonIndex = JoyButton.DpadDown },
        new InputEventJoypadButton { ButtonIndex = JoyButton.RightShoulder },
        new InputEventJoypadButton { ButtonIndex = JoyButton.Y });

    private static string DataFolder => ProjectSettings.GlobalizePath("res://../extracted");

    private string PanelText => string.Join("|", _map.Panel.FindChildren("*", "Label", true, false).OfType<Label>().Where(label => label.Visible).Select(label => label.Text));

    private Vector2 ScreenPosition(Vector2I tile) =>
        (_map.Units.GetGlobalTransformWithCanvas() * ((tile + new Vector2(0.5f, 0.5f)) * MapFrame.TileSize));

    private static InputEventKey PhysicalKey(Key key) => new() { PhysicalKeycode = key };

    private async Task Tap(InputEvent press)
    {
        await Send(press, true);
        await Send(press, false);
        await Seconds(0.2);
    }

    /// <summary>Presses several in the same frame.</summary>
    private async Task Together(params InputEvent[] presses)
    {
        await Task.WhenAll(presses.Select(press => Send(press, true)));
        await Task.WhenAll(presses.Select(press => Send(press, false)));
        await Seconds(0.2);
    }

    private async Task Hold(InputEvent press, double seconds)
    {
        await Send(press, true);
        await Seconds(seconds);
        await Send(press, false);
        await Seconds(0.2);
    }

    private async Task Send(InputEvent press, bool isPressed)
    {
        var copy = (InputEvent)press.Duplicate();
        copy.Set("pressed", isPressed);
        Input.ParseInputEvent(copy);
        await Frames(2);
    }

    private async Task Tilt(JoyAxis axis, float value)
    {
        Input.ParseInputEvent(new InputEventJoypadMotion { Axis = axis, AxisValue = value });
        await Frames(2);
    }

    // The mouse's events are in screen pixels, which Godot turns into units of the window.
    private async Task MoveMouse(Vector2 position, Vector2 relative)
    {
        var toScreen = GetViewport().GetFinalTransform();
        Input.ParseInputEvent(new InputEventMouseMotion
        {
            Position = toScreen * position,
            Relative = toScreen.BasisXform(relative),
        });
        await Frames(2);
    }

    private async Task Press(MouseButton button, Vector2 position, bool isPressed)
    {
        Input.ParseInputEvent(new InputEventMouseButton
        {
            ButtonIndex = button,
            Position = GetViewport().GetFinalTransform() * position,
            Pressed = isPressed,
        });
        await Frames(2);
    }

    private async Task Frames(int count)
    {
        for (var i = 0; i < count; i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private async Task Seconds(double seconds) =>
        await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);

    private void Check(
        bool condition,
        [CallerArgumentExpression(nameof(condition))] string text = "",
        [CallerLineNumber] int line = 0,
        // Not the file, whose path would end up in the packages.
        [CallerMemberName] string member = "")
    {
        _checks++;
        if (!condition)
        {
            var place = $"{member}, line {line}";
            _failures.Add(!IsInstanceValid(_map) ? $"{place}: {text}. In the title." : $"{place}: {text}. Cursor {_map.Cursor.Tile}, left {Frame.Left}, top {Frame.Top}, zoom {Frame.Zoom}.");
        }
    }
}
