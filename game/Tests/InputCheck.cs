using System.Runtime.CompilerServices;
using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;
using Fe4.Game.Map;
using Fe4.Game.Play;
using Godot;

namespace Fe4.Game.Tests;

/// <summary>Plays the map with made-up input and checks where the camera and the cursor end up.</summary>
/// <remarks>Runs without a screen: <c>godot --headless --path game res://Tests/InputCheck.tscn</c>.</remarks>
public partial class InputCheck : Node
{
    private readonly List<string> _failures = [];
    private int _checks;
    private MapScreen _map = null!;

    private MapFrame Frame => _map.Camera.Frame;

    public override async void _Ready()
    {
        try
        {
            // Without a screen, the window starts almost without size.
            GetWindow().Size = new Vector2I(1280, 720);
            // The player's own must stay as they are.
            GameSettings.DefaultFile = SettingsFile;
            DeleteSettings();
            await OpenGame();
            await CheckCursorLook();
            await CheckCursorKeys();
            await CheckCameraKeys();
            await CheckZoomKeys();
            await CheckMouse();
            await CheckGamepad();
            await CheckUnitPanel();
            await CheckPanelWithoutEnglishNames();
            // These play a lot, and nothing in them depends on how long it takes.
            Engine.TimeScale = 4;
            foreach (var device in new Device[] { new Mouse(this), new Keyboard(this), new Gamepad(this) })
            {
                await CheckTurn(device);
            }

            await CheckRoute();
            await CheckClassicAttack();
            await CheckCanceling();
            await CheckCanto();
            await CheckOptions();
            await CheckLooking();
            await CheckEveryEvent();
            await CheckDefeat();
        }
        catch (Exception error)
        {
            _failures.Add(error.ToString());
        }

        DeleteSettings();
        foreach (var failure in _failures)
        {
            GD.PrintErr($"FAILED: {failure}");
        }

        GD.Print($"{_checks} input checks, {_failures.Count} failures.");
        GetTree().Quit(_failures.Count == 0 ? 0 : 1);
    }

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
        Check(MenuText == "Wait");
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
        Check(MenuText == "Options|End turn");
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
        // The gate of the home castle, although the unit can go through it.
        Check(!_map.Range.IsMarkedToMove(new Tile(60, 12)) && _map.Range.IsMarkedToMove(new Tile(60, 14)));
        await mouse.Point(new Vector2I(60, 12));
        Check(_map.Range.Route.Count == 0);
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
        Check(MenuText == "Attack|Wait");
        var menu = _map.Interface.GetChildren().OfType<ChoiceMenu>().Single(window => window.Visible);
        Check(!menu.GetGlobalRect().Intersects(_map.PlaceOf(Barbarian)) && !menu.GetGlobalRect().Intersects(_map.PlaceOf(new Vector2I(52, 14))));
        await keyboard.ChooseOption("Attack");
        Check(MenuText == "Steel sword|50|Iron lance|50");
        await Tap(PhysicalKey(Key.Down));
        Check(TextOf<WeaponWindow>() == "Might|26 ▲|Hit|102|Avoid|27 ▼");
        // Back from the list, the unit stays where it went.
        await keyboard.Back();
        Check(MenuText == "Attack|Wait" && _map.Units.Of(0).Tile == new Vector2I(52, 14));
        await keyboard.ChooseOption("Attack");
        await Tap(PhysicalKey(Key.Down));
        await keyboard.Accept();
        Check(_map.Battle.Step == BattleStep.Forecast);
        Check(ForecastText.Contains("Hit|53|") && ForecastText.Contains("Iron lance|HP|35|Might|26|"));
        // One step back is the menu, as in the original.
        await keyboard.Back();
        Check(MenuText == "Attack|Wait");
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
        Check(MenuText == "Wait");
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

    private async Task CheckOptions()
    {
        await OpenGame();
        var keyboard = new Keyboard(this);
        await Tap(PhysicalKey(Key.Tab));
        await keyboard.ChooseOption("Options");
        Check(MenuText == "Forecast|At the side|Damage and HP left|Off");
        await keyboard.ChooseOption("Forecast");
        await keyboard.ChooseOption("Damage and HP left");
        Check(MenuText == "Forecast|At the bottom|Damage and HP left|On");
        await keyboard.Back();
        Check(MenuText == "Options|End turn");

        // They are still there the next time.
        await OpenGame();
        await keyboard.Choose(Sigurd);
        await keyboard.Choose(Barbarian);
        Check(ForecastText.StartsWith("HP|Might|Defense|Hit|Damage|"));
        Check(ForecastText.Contains("Steel sword|›|35 → 25|24|9|100|19 ×2|"));
        Check(ForecastText.Contains("Verdane|Iron axe|36 → 0|19|5|25|10|"));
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
        await mouse.Choose(new Vector2I(60, 10));
        Check(_map.Battle.Step == BattleStep.Menu && MenuText == "Wait");
        await mouse.Back();
        Check(_map.Battle.Step == BattleStep.Free);
        await mouse.Choose(new Vector2I(60, 10));
        await mouse.ChooseOption("Wait");
        await UntilReady();
        await mouse.Choose(new Vector2I(60, 10));
        Check(_map.Battle.Step == BattleStep.Free);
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
            new StoppedAtHomeGate(2),
            new WentIntoCastle(2, 0),
            new CaptiveFreed(2),
            new UnitHealed(2, 30, 35, HealingSource.InsideCastle, 0),
            new WentOutOfCastle(2, state.Unit(2).Position),
            new SceneShown(new Pause(20)),
            new UnitArrived(guest, new Tile(63, 13)),
            new UnitPlaced(guest.Id, new Tile(56, 14)),
            new UnitLeft(1),
            new BattleEnded(BattleOutcome.Won),
        ];
        var known = typeof(BattleEvent).Assembly.GetTypes().Where(type => type.IsSubclassOf(typeof(BattleEvent)));
        Check(known.ToHashSet().SetEquals(events.Select(happened => happened.GetType())));

        var after = state.WithUnits(state.Units.Where(unit => unit.Id != barbarian.Id && unit.Id != 1))
            .WithArrival(guest with { Position = new Tile(56, 14) });
        var show = _map.Battle.Playback.Show(events, state, after);
        for (var i = 0; !show.IsCompleted && !_map.Battle.Playback.IsWaitingForPlayer && i < 400; i++)
        {
            await Seconds(0.1);
        }

        // The new level stays until the player has read it.
        await Seconds(5);
        Check(_map.Battle.Playback.IsWaitingForPlayer);
        Check(TextOf<LevelWindow>().StartsWith("Sigurd  Lv 6|HP|35  +1|Strength|14|Magic|0|Skill|11  +2|"));
        _map.Battle.Playback.Hurry();
        await show;
        await Frames(2);
        Check(_map.Units.At(Barbarian) is null && _map.Units.Of(0).Tile == Sigurd);
        Check(_map.Units.At(new Vector2I(56, 14))?.Unit.Id == guest.Id && _map.Units.At(new Vector2I(59, 12)) is null);
        // Nothing is left on the screen but the last message.
        Check(TextOf<MessageWindow>() == "Chapter complete");
        Check(_map.Interface.GetChildren().All(child => child == _map.Panel || child is MessageWindow));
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

            await Tap(PhysicalKey(Key.Tab));
            await keyboard.ChooseOption("End turn");
        }

        Check(_map.Battle.State.Units.All(unit => unit.Character.Id != 1));
        Check(_map.Battle.Step == BattleStep.Over && TextOf<MessageWindow>() == "Game over");
        await Tap(PhysicalKey(Key.Tab));
        await keyboard.Accept();
        Check(_map.Battle.Step == BattleStep.Over);
    }

    private const string SettingsFile = "user://input-check.cfg";

    private static readonly Vector2I Sigurd = new(60, 13);
    private static readonly Vector2I Barbarian = new(51, 14);

    private string MenuText => TextOf<ChoiceMenu>();

    private string ForecastText => TextOf<ForecastWindow>();

    private static void DeleteSettings() => File.Delete(ProjectSettings.GlobalizePath(SettingsFile));

    /// <summary>Opens the whole game again, because what surrounds the map could keep the input from it.</summary>
    private async Task OpenGame()
    {
        foreach (var old in GetChildren())
        {
            old.Free();
        }

        var main = GD.Load<PackedScene>("res://Main.tscn").Instantiate();
        AddChild(main);
        _map = main.GetChildren().OfType<MapScreen>().Single();
        await Frames(2);
        await UntilReady();
    }

    /// <summary>Waits until the game expects something from the player.</summary>
    private async Task UntilReady()
    {
        for (var i = 0; _map.Battle.Step == BattleStep.Busy; i++)
        {
            if (i == 400)
            {
                throw new InvalidOperationException("The game has been busy for too long.");
            }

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

        private async Task Click(Vector2 place, MouseButton button)
        {
            await Game.Press(button, place, true);
            await Game.Press(button, place, false);
        }
    }

    private abstract class Buttons(
        InputCheck check, InputEvent accept, InputEvent back, InputEvent left, InputEvent right, InputEvent up, InputEvent down)
        : Device(check)
    {
        public override async Task Choose(Vector2I tile)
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

            await Accept();
        }

        public override async Task ChooseOption(string text)
        {
            var menu = Map.Interface.GetChildren().OfType<ChoiceMenu>().Single(menu => menu.Visible);
            for (var i = 0; menu.SelectedText != text; i++)
            {
                if (i == 10)
                {
                    throw new InvalidOperationException($"The menu has no {text}.");
                }

                await Game.Tap(down);
            }

            await Accept();
        }

        public override Task Confirm(Vector2I target) => Accept();

        public override Task Back() => Game.Tap(back);

        public Task Accept() => Game.Tap(accept);
    }

    private sealed class Keyboard(InputCheck check) : Buttons(
        check,
        PhysicalKey(Key.Enter),
        PhysicalKey(Key.Escape),
        PhysicalKey(Key.Left),
        PhysicalKey(Key.Right),
        PhysicalKey(Key.Up),
        PhysicalKey(Key.Down));

    private sealed class Gamepad(InputCheck check) : Buttons(
        check,
        new InputEventJoypadButton { ButtonIndex = JoyButton.A },
        new InputEventJoypadButton { ButtonIndex = JoyButton.B },
        new InputEventJoypadButton { ButtonIndex = JoyButton.DpadLeft },
        new InputEventJoypadButton { ButtonIndex = JoyButton.DpadRight },
        new InputEventJoypadButton { ButtonIndex = JoyButton.DpadUp },
        new InputEventJoypadButton { ButtonIndex = JoyButton.DpadDown });

    private static string DataFolder => ProjectSettings.GlobalizePath("res://../extracted");

    private string PanelText => string.Join("|", _map.Panel.FindChildren("*", "Label", true, false).Select(label => ((Label)label).Text));

    private Vector2 ScreenPosition(Vector2I tile) =>
        (_map.Units.GetGlobalTransformWithCanvas() * ((tile + new Vector2(0.5f, 0.5f)) * MapFrame.TileSize));

    private static InputEventKey PhysicalKey(Key key) => new() { PhysicalKeycode = key };

    private async Task Tap(InputEvent press)
    {
        await Send(press, true);
        await Send(press, false);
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
        [CallerLineNumber] int line = 0)
    {
        _checks++;
        if (!condition)
        {
            _failures.Add($"line {line}: {text}. Cursor {_map.Cursor.Tile}, left {Frame.Left}, top {Frame.Top}, zoom {Frame.Zoom}.");
        }
    }
}
