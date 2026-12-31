using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Game.Menus;
using Fe4.Game.Play;
using Godot;

namespace Fe4.Game.Tests;

/// <summary>What the game says that each button does.</summary>
public partial class InputCheck
{
    private static readonly Vector2I EmptyTile = new(56, 15);

    /// <summary>The ways to get to each thing that the game can expect from the player, with what the hints have to say there.</summary>
    /// <param name="Hints">Those of the keyboard, without what is not available.</param>
    private sealed record Moment(string Name, Func<Keyboard, Task> Open, string Hints);

    private Moment[] Moments =>
    [
        new("nobody chosen, on a unit that can act", keys => keys.Point(Sigurd), "Enter Choose|M Menu|E Next unit|F Danger zone|R See unit"),
        new("nobody chosen, on an enemy", keys => keys.Point(Barbarian), "Enter See range|M Menu|E Next unit|F Mark|R See unit"),
        new("nobody chosen, on an empty tile", keys => keys.Point(EmptyTile), "Enter Menu|M Menu|E Next unit|F Danger zone"),
        new("nobody chosen, on the castle", keys => keys.Point(CastleWall), "Enter Castle|M Menu|E Next unit|F Danger zone"),
        new("nobody chosen, on a unit that has acted", async keys =>
        {
            Restart(_map.Battle.State.With(_map.Battle.State.Unit(0) with { HasActed = true }));
            await keys.Point(Sigurd);
        }, "M Menu|E Next unit|F Danger zone|R See unit"),
        new("nobody left to act", async keys =>
        {
            Restart(_map.Battle.State.WithUnits(_map.Battle.State.Units.Select(unit => unit with { HasActed = true })));
            await keys.Point(EmptyTile);
        }, "Enter Menu|M Menu|F Danger zone"),
        new("looking at an enemy", keys => keys.Choose(Barbarian), "Esc Back|F Mark|R See unit"),
        new("moving, where it can go", async keys =>
        {
            await keys.Choose(Sigurd);
            await keys.Point(new Vector2I(58, 14));
        }, "Enter Go here|Esc Back|F Danger zone"),
        new("moving, on an enemy within reach", async keys =>
        {
            await keys.Choose(Sigurd);
            await keys.Point(Barbarian);
        }, "Enter Attack|Esc Back|F Mark"),
        new("moving, where it cannot go", async keys =>
        {
            await keys.Choose(Sigurd);
            await keys.Point(new Vector2I(40, 14));
        }, "Esc Back|F Danger zone"),
        new("the menu of a unit", async keys =>
        {
            await keys.Choose(Sigurd);
            await keys.Choose(new Vector2I(58, 14));
            await UntilReady();
        }, "Enter Choose|Esc Back|F Danger zone"),
        new("the menu of the map", keys => keys.OpenMapMenu(), "Enter Choose|Esc Back|F Danger zone"),
        new("saving when it cannot be done", async keys =>
        {
            Restart(_map.Battle.State.With(_map.Battle.State.Unit(0) with { HasActed = true }));
            await keys.OpenMapMenu();
            await Tap(PhysicalKey(Key.Down));
            await Tap(PhysicalKey(Key.Down));
        }, "Esc Back|F Danger zone"),
        new("the options", async keys =>
        {
            await keys.OpenMapMenu();
            await keys.ChooseOption("Options");
        }, "Enter Change|Esc Back|Left, right Other value|F Danger zone"),
        new("the forecast of the modern way", async keys =>
        {
            await keys.Choose(Sigurd);
            await keys.Choose(Barbarian);
        }, "Enter Attack|Esc Back|Arrows Weapon|F Danger zone"),
        new("the forecast of the classic way", async keys =>
        {
            await keys.Choose(Sigurd);
            await keys.Choose(new Vector2I(52, 14));
            await UntilReady();
            await keys.ChooseOption("Attack");
            await keys.Accept();
        }, "Enter Attack|Esc Back|Left, right Weapon|F Danger zone"),
        new("the sheet of a unit", keys => keys.OpenSheet(Sigurd), "Esc Back|Q, E Other unit"),
        new("the castle, on someone", OpenCastleWithTwo, "Enter Choose|Esc Back|M Menu|Q, E Other unit|R See unit"),
        new("the castle, on an empty seat", async keys =>
        {
            await OpenCastleWithTwo(keys);
            await Tap(PhysicalKey(Key.Down));
        }, "Esc Back|M Menu|Q, E Other unit"),
        new("a command of the castle", async keys =>
        {
            await OpenCastleWithTwo(keys);
            await keys.Accept();
        }, "Enter Choose|Esc Back|Q, E Other unit|R See unit"),
        new("a command of the castle that cannot be given", async keys =>
        {
            await OpenCastleWithTwo(keys);
            await keys.Accept();
            await Tap(PhysicalKey(Key.Left));
            await Tap(PhysicalKey(Key.Left));
        }, "Esc Back|Q, E Other unit|R See unit"),
        new("the town", async keys =>
        {
            await OpenCastleWithTwo(keys);
            await keys.Accept();
            await keys.ChooseCommand("Town");
        }, "Esc Leave|Q, E Other service"),
        new("the saves", async keys =>
        {
            await keys.OpenMapMenu();
            await keys.ChooseOption("Save");
        }, "Enter Choose|Esc Back"),
        new("the controls", async keys =>
        {
            await keys.OpenMapMenu();
            await keys.ChooseOption("Controls");
        }, "Esc Back|Q, E Other page"),
    ];

    private async Task OpenCastleWithTwo(Keyboard keys)
    {
        var state = _map.Battle.State;
        Restart(state.With(Home(state.Unit(1)) with { Gold = 0 }).With(Home(state.Unit(2))));
        await keys.Choose(HomeGate);
    }

    private static string TextOf(IEnumerable<ControlHint> hints, InputDevice device) => string.Join(
        "|", hints.Where(hint => hint.IsAvailable && hint.ButtonOf(device) is not null).Select(hint => $"{hint.ButtonOf(device)} {hint.Text}"));

    /// <summary>Each button that is named does something, and what is not available does nothing.</summary>
    private async Task CheckHints(InputDevice device)
    {
        UseDangerZone(true);
        foreach (var moment in Moments)
        {
            await OpenGame();
            var state = _map.Battle.State;
            var keys = new Keyboard(this);
            var count = await Open();
            Check(
                TextOf(_map.Battle.HintsFor(InputDevice.Keyboard), InputDevice.Keyboard) == moment.Hints,
                $"With {moment.Name}, it says {TextOf(_map.Battle.HintsFor(InputDevice.Keyboard), InputDevice.Keyboard)}");
            for (var i = 0; i < count; i++)
            {
                if (i > 0)
                {
                    await Again();
                }

                var hint = _map.Battle.HintsFor(device)[i];
                if (hint.ButtonOf(device) is not { } button)
                {
                    continue;
                }

                foreach (var press in PressesOf(hint, device))
                {
                    var before = Seen;
                    await press();
                    Check(
                        (Seen != before) == hint.IsAvailable,
                        $"With {moment.Name}, \"{button}\" {(hint.IsAvailable ? "does nothing" : "does something")}, and it is \"{hint.Text}\"");
                    await Again();
                }
            }

            async Task Again()
            {
                _map.Battle.Playback.Scene.SkipEvent();
                await UntilReady();
                Restart(state);
                await Open();
            }

            async Task<int> Open()
            {
                _map.Camera.ReleaseMouse();
                await moment.Open(keys);
                if (device == InputDevice.Mouse && _map.Battle.Step is BattleStep.Free or BattleStep.Moving or BattleStep.Looking)
                {
                    await MoveMouse(ScreenPosition(_map.Cursor.Tile), Vector2.One);
                }

                return _map.Battle.HintsFor(device).Count;
            }
        }
    }

    /// <summary>All that a button can change.</summary>
    private string Seen => string.Join(
        ";",
        _map.Battle.Step,
        _map.Battle.State.GetHashCode(),
        _map.Cursor.Tile,
        _map.Danger.IsShown,
        string.Join(",", _map.Battle.MarkedIds),
        string.Join(
            "|",
            _map.Interface.GetChildren().OfType<Control>().Where(window => window.Visible)
                .SelectMany(window => LabelsIn(window).Select(label => $"{label.Text}{label.GetGlobalRect().Position}{label.ThemeTypeVariation}").Append(window switch
                {
                    ChoiceMenu menu => $"{menu.Selected}",
                    CastleScreen castle => $"{castle.Seat}{castle.SelectedCommand}",
                    SaveScreen saves => $"{saves.IsAsking}{saves.Selected}",
                    _ => "",
                }))));

    /// <summary>The ways to press what a hint names.</summary>
    private IEnumerable<Func<Task>> PressesOf(ControlHint hint, InputDevice device)
    {
        if (device != InputDevice.Mouse)
        {
            foreach (var action in hint.Row.Actions.Where(action => action != "cycle_units"))
            {
                yield return () => Tap(InputMap.ActionGetEvents(action).First(input => device == InputDevice.Keyboard
                    ? input is InputEventKey
                    : input is InputEventJoypadButton));
            }

            yield break;
        }

        var mouse = new Mouse(this);
        var pointed = ScreenPosition(_map.Cursor.Tile);
        yield return () => hint.ButtonOf(device) switch
        {
            "Left click" when _map.Battle.Step == BattleStep.Menu => mouse.Click(
                LabelsIn(OpenedMenu).First(label => label.Text == OpenedMenu.SelectedText).GetGlobalRect().GetCenter(), MouseButton.Left),
            "Left click" when _map.Battle.Step == BattleStep.Castle => mouse.Click(
                Castle.IsChoosingCommand ? Castle.CommandArea.GetCenter() : Castle.SeatPlaces[Castle.Seat].GetCenter(), MouseButton.Left),
            "Left click" when _map.Battle.Step == BattleStep.Saves => mouse.ChooseSlot(Saves.Selected + 1),
            "Left click" => mouse.Click(pointed, MouseButton.Left),
            "Right click" => mouse.Click(pointed, MouseButton.Right),
            "Wheel click" => mouse.Click(_map.Battle.Step == BattleStep.Menu ? new Vector2(4, 4) : pointed, MouseButton.Middle),
            "Click the enemy" => mouse.Click(pointed, MouseButton.Left),
            "Click ‹ or ›" when _map.Battle.Step == BattleStep.Menu => mouse.Change(OpenedMenu, isNext: true),
            "Click ‹ or ›" when hint.IsAvailable => mouse.ChangeWeapon(isNext: true),
            // The arrows are not there, and there is no other enemy.
            "Click ‹ or ›" or "Click another" when !hint.IsAvailable => Frames(1),
            var other => throw new NotSupportedException($"The checks do not know how to do \"{other}\"."),
        };
    }

    /// <summary>The device changes with what the player really uses.</summary>
    private async Task CheckLastDevice()
    {
        await OpenGame();
        var last = Screens.Device;
        Check(last.Current == InputDevice.Keyboard);
        await MoveMouse(new Vector2(600, 300), new Vector2(3, 0));
        for (var i = 0; i < 50; i++)
        {
            await MoveMouse(new Vector2(600 + i % 2 * 5, 300), new Vector2(i % 2 * 10 - 5, 0));
        }

        Check(last.Current == InputDevice.Keyboard, "The mouse has only trembled");
        await MoveMouse(new Vector2(630, 300), new Vector2(25, 0));
        Check(last.Current == InputDevice.Mouse);
        await Tilt(JoyAxis.LeftX, 0.3f);
        Check(last.Current == InputDevice.Mouse, "The stick is only a little out of its place");
        await Tilt(JoyAxis.LeftX, 0.9f);
        Check(last.Current == InputDevice.Gamepad);
        await Tilt(JoyAxis.LeftX, 0);
        await Press(MouseButton.WheelUp, new Vector2(630, 300), true);
        Check(last.Current == InputDevice.Mouse);
        await Send(new InputEventJoypadButton { ButtonIndex = JoyButton.DpadUp }, true);
        await Send(new InputEventJoypadButton { ButtonIndex = JoyButton.DpadUp }, false);
        Check(last.Current == InputDevice.Gamepad);
        await Send(PhysicalKey(Key.Up), true);
        await Send(PhysicalKey(Key.Up), false);
        Check(last.Current == InputDevice.Keyboard);
        Input.ParseInputEvent(new InputEventScreenTouch { Position = new Vector2(600, 300), Pressed = true });
        await Frames(2);
        Check(last.Current == InputDevice.Touch);
    }

    /// <summary>The short names are the first of those of the same row, which <see cref="CheckControlNames"/> compares with the input map.</summary>
    private void CheckShortNames()
    {
        foreach (var row in ControlsScreen.Pages.SelectMany(page => page.Rows))
        {
            Check(IsIn(row.Short.Keyboard, row.Keyboard), $"{row.Name}: {row.Short.Keyboard}");
            Check(IsIn(row.Short.Gamepad?.Replace("Left, right", "D-pad").Replace("Up, down", "D-pad"), row.Gamepad), $"{row.Name}: {row.Short.Gamepad}");
        }

        static bool IsIn(string? name, string whole) =>
            name is null || name.Split(", ").All(part => whole.Contains(part, StringComparison.OrdinalIgnoreCase));
    }
}
