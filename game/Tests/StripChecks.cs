using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Game.Map;
using Fe4.Game.Menus;
using Fe4.Game.Play;
using Godot;

namespace Fe4.Game.Tests;

/// <summary>The controls at the bottom of the screen.</summary>
public partial class InputCheck
{
    private string StripText => string.Join("|", _map.Strip.Texts.Select(hint => $"{hint.Button} {hint.Text}"));

    private static void UseControls(bool isOn)
    {
        var settings = GameSettings.Load();
        settings.ShowsControls = isOn;
        settings.Save();
    }

    /// <summary>What the map shows: where it starts, how much of it, and how close.</summary>
    private (double, double, double, double, int) Shown => (Frame.Left, Frame.Top, Frame.Width, Frame.Height, Frame.Zoom);

    /// <summary>It is off until the player turns it on, and off again it leaves everything as it was.</summary>
    private async Task CheckStripOption(Device device)
    {
        DeleteSettings();
        await OpenGame();
        await PointAt(device, EmptyTile);
        var before = Shown;
        Check(!GameSettings.Load().ShowsControls && !_map.Strip.Visible && _map.Strip.Height == 0);
        await Toggle("On");
        Check(GameSettings.Load().ShowsControls && _map.Strip.Visible);
        // The one below, which could not get there otherwise.
        Check(Math.Abs(Shown.Item2 - before.Item2) < 0.01 && Shown.Item4 < before.Item4, $"The map went from {before} to {Shown}");
        Check(StripText == (device switch
        {
            Mouse => "Left click Menu",
            Keyboard => "Enter Menu|M Menu|E Next unit",
            _ => "A Menu|Start Menu|RB Next unit",
        }), StripText);
        await Toggle("Off");
        Check(!GameSettings.Load().ShowsControls && !_map.Strip.Visible && Shown == before, $"The map went from {before} to {Shown}");

        async Task Toggle(string value)
        {
            await device.OpenMapMenu();
            await device.ChooseOption("Options");
            await device.ChooseOption("On-screen controls");
            Check(MenuText.Contains($"On-screen controls|‹|{value}|›"), MenuText);
            CheckStyled(OpenedMenu, $"options with the controls {value}");
            await device.Back();
            await device.Back();
            await Frames(2);
        }
    }

    /// <summary>The same with the map as close as it gets, which is a little farther with less room.</summary>
    private async Task CheckZoomWithStrip()
    {
        GetWindow().Size = new Vector2I(1920, 1080);
        await OpenGame();
        var keyboard = new Keyboard(this);
        await keyboard.OpenMapMenu();
        await keyboard.ChooseOption("Options");
        await keyboard.ChooseOption("Terrain window");
        await Frames(2);
        Frame.ZoomBy(100, 0, 0);
        _map.Camera.CenterOn(700, 250);
        var before = Shown;
        await keyboard.ChooseOption("On-screen controls");
        await Frames(2);
        Check(_map.Strip.Visible && Frame.Zoom == before.Item5 - 1, $"The zoom is {Frame.Zoom}, and it was {before.Item5}");
        await keyboard.Accept();
        await Frames(2);
        Check(!_map.Strip.Visible && Shown == before, $"The map went from {before} to {Shown}");
        GetWindow().Size = new Vector2I(1280, 720);
    }

    /// <summary>A mouse that stays right above the strip brings the map, until the row under it is seen whole.</summary>
    private async Task CheckMouseAboveStrip()
    {
        UseControls(true);
        await OpenGame();
        foreach (var size in StyleSizes)
        {
            GetWindow().Size = size;
            await Frames(3);
            foreach (var zoom in new[] { Frame.MinZoom, 4, Frame.MaxZoom })
            {
                Frame.ZoomBy(zoom - Frame.Zoom, 0, 0);
                foreach (var distance in new[] { 1, 11, 13, 15, 22, 40, 60 })
                {
                    _map.Camera.CenterOn(500, 0);
                    var place = new Vector2(500, ScreenNow.End.Y - distance);
                    await MoveMouse(new Vector2(500, 300), new Vector2(0, 50));
                    await MoveMouse(place, new Vector2(0, 50));
                    var first = _map.Cursor.Tile;
                    await Seconds(distance <= 12 ? 4 : 1);
                    var tile = _map.Cursor.Tile;
                    Check(
                        ScreenNow.Grow(0.1f).Encloses(_map.PlaceOf(tile)) && _map.PlaceOf(tile).HasPoint(place),
                        $"With the mouse at {place}, the cursor is on {tile}, at {_map.PlaceOf(tile)} of {ScreenNow}");
                    // Only at the edge the map goes on, and up to its end.
                    Check(tile.Y == (distance <= 12 ? 31 : first.Y), $"With the mouse at {place}, the cursor went from {first} to {tile}");
                    var top = Frame.Top;
                    await Seconds(0.3);
                    Check(Frame.Top == top, "The map goes on moving");
                }
            }
        }

        GetWindow().Size = new Vector2I(1280, 720);
    }

    /// <summary>With the mouse on the strip, or a click there, nothing of what is behind is used.</summary>
    private async Task CheckClicksOnStrip()
    {
        UseControls(true);
        await OpenGame();
        var mouse = new Mouse(this);
        await mouse.Point(EmptyTile);
        var place = new Vector2(500, ScreenNow.End.Y + 10);
        await MoveMouse(place, Vector2.One);
        var (_, last) = Frame.TileAt(0, (ScreenNow.End.Y - 1) * GetViewport().GetFinalTransform().Scale.Y);
        Check(_map.Cursor.Tile.Y == last, $"The cursor is at {_map.Cursor.Tile}, and the last row that is seen is {last}");
        Check(StripText == "", $"There is nothing under the mouse, and it says {StripText}");
        foreach (var button in new[] { MouseButton.Left, MouseButton.Right })
        {
            await mouse.Click(place, button);
            Check(_map.Battle.Step == BattleStep.Free, $"A click with {button} on the controls gets to the map");
        }

        // As out of the map, it leaves a menu.
        await mouse.Point(EmptyTile);
        await mouse.OpenMapMenu();
        await mouse.Click(place, MouseButton.Left);
        Check(_map.Battle.Step == BattleStep.Free);
    }

    /// <summary>The last rows of the map can be seen whole above it, and so can the windows of the map.</summary>
    private async Task CheckMapAboveStrip()
    {
        UseControls(true);
        await OpenGame();
        var state = _map.Battle.State;
        Restart(state.With(state.Unit(0) with { Position = new Tile(30, 31) }));
        foreach (var size in StyleSizes)
        {
            GetWindow().Size = size;
            await Frames(3);
            foreach (var zoom in new[] { Frame.MinZoom, 3, Frame.MaxZoom })
            {
                Frame.ZoomBy(zoom - Frame.Zoom, 0, 0);
                foreach (var tile in new Vector2I[] { new(0, 31), new(30, 31), new(63, 31), new(0, 0), new(63, 0) })
                {
                    _map.Cursor.PlaceAt(tile);
                    await Frames(2);
                    var place = _map.PlaceOf(tile);
                    Check(ScreenNow.Grow(0.1f).Encloses(place), $"The tile {tile} is at {place}, out of {ScreenNow}, in {size} at {Frame.Zoom}");
                    Check(
                        !_map.Panel.Visible || (ScreenNow.Encloses(_map.Panel.GetGlobalRect()) && !_map.Panel.GetGlobalRect().Intersects(place)),
                        $"The unit is at {_map.Panel.GetGlobalRect()} in {size}");
                }
            }
        }
    }

    /// <summary>During the turn of the enemies it is always there and hardly changes. It takes almost no time.</summary>
    private async Task CheckStripInEnemyTurn()
    {
        UseControls(true);
        UseDangerZone(true);
        await OpenGame();
        var keyboard = new Keyboard(this);
        await keyboard.OpenMapMenu();
        await keyboard.ChooseOption("End turn");
        var (changes, frames, last) = (0, 0, StripText);
        for (var i = 0; _map.Battle.Step == BattleStep.Busy && i < 20_000; i++)
        {
            if (Scene.IsInEvent)
            {
                Scene.SkipEvent();
                await Frames(2);
                continue;
            }

            frames++;
            Check(_map.Strip.Visible);
            Check(StripText is "" or "Enter Speed up" or "Enter Speed up|F Danger zone" or "F Danger zone", StripText);
            changes += StripText == last ? 0 : 1;
            last = StripText;
            await Frames(1);
        }

        GD.Print($"The controls changed {changes} times in {frames} frames of the turn of the enemies.");
        Check(frames > 100 && changes <= 12, $"It changed {changes} times in {frames} frames");

        await UntilReady();
        await keyboard.Choose(Sigurd);
        await keyboard.Point(Barbarian);
        var start = Time.GetTicksUsec();
        for (var i = 0; i < 500; i++)
        {
            _map.Strip.Refresh();
        }

        var each = (Time.GetTicksUsec() - start) / 500.0;
        GD.Print($"The controls take {each:0} µs in each frame.");
        Check(each < 1000, $"It takes {each} µs in each frame");
    }

    /// <summary>Those who leave with their castle go away one after another, and nothing hurries that.</summary>
    private async Task CheckHurryingWhoLeaves()
    {
        await OpenGame();
        var state = _map.Battle.State;
        var playback = _map.Battle.Playback;
        var leaving = state.Units.Where(unit => unit.Army != 0).Take(4).ToArray();
        Check(playback.CanHurry);
        var shown = playback.Show([.. leaving.Select(unit => new UnitLeft(unit.Id))], state, state.WithUnits(state.Units.Except(leaving)));
        var frames = 0;
        for (; !shown.IsCompleted && frames < 1000; frames++)
        {
            Check(!playback.CanHurry, $"It says that it can be hurried in the frame {frames}");
            playback.Hurry();
            await Frames(1);
        }

        await shown;
        Check(frames > 10 && playback.CanHurry && leaving.All(unit => !_map.Units.Has(unit.Id)), $"It took {frames} frames");
    }

    /// <summary>An event has the whole screen, and so does who plays with a finger.</summary>
    private async Task CheckStripGoesAway()
    {
        UseControls(true);
        await OpenGameToWatch();
        Check(Scene.IsInEvent && !_map.Strip.Visible && ScreenNow == GetViewport().GetVisibleRect());
        await UntilReady();
        Check(_map.Strip.Visible);
        await new Keyboard(this).OpenMapMenu();
        var menu = OpenedMenu.GetGlobalRect();
        var top = Frame.Top;
        await Touch();
        Check(!_map.Strip.Visible && Frame.Top == top && Math.Abs(Frame.Height * Frame.Zoom - GetWindow().Size.Y) < 0.01);
        Check(ScreenNow.Encloses(OpenedMenu.GetGlobalRect()));
        await Tap(PhysicalKey(Key.Down));
        Check(_map.Strip.Visible && OpenedMenu.GetGlobalRect() == menu);
        // Both a menu and a full screen opened without the strip must fit when it comes back.
        await Tap(PhysicalKey(Key.Escape));
        foreach (var option in new[] { "Options", "Units" })
        {
            await new Keyboard(this).OpenMapMenu();
            OpenedMenu.Select(Array.IndexOf(MenuText.Split('|'), option));
            await Touch();
            OpenedMenu.Choose();
            await Frames(3);
            Check(!_map.Strip.Visible);
            if (option == "Options")
            {
                Check(MenuText.StartsWith("Forecast"), MenuText);
                await Tap(PhysicalKey(Key.Down));
                Check(_map.Strip.Visible && ScreenNow.Encloses(OpenedMenu.GetGlobalRect()), $"The options are at {OpenedMenu.GetGlobalRect()} of {ScreenNow}");
                await Tap(PhysicalKey(Key.Escape));
            }
            else
            {
                Check(Roster.GetGlobalRect() == ScreenNow);
                await Tap(PhysicalKey(Key.Down));
                Check(_map.Strip.Visible && Roster.Row == 1 && Roster.GetGlobalRect() == ScreenNow);
            }

            await Tap(PhysicalKey(Key.Escape));
        }

        async Task Touch()
        {
            // Not a tap, which would also be a click.
            Input.ParseInputEvent(new InputEventScreenDrag { Position = new Vector2(600, 300), Relative = Vector2.One });
            await Frames(3);
        }
    }
}
