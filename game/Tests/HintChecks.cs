using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Game.Map;
using Fe4.Game.Menus;
using Fe4.Game.Play;
using Godot;

namespace Fe4.Game.Tests;

/// <summary>What the game says that each button does.</summary>
public partial class InputCheck
{
    // Whether the checks run with the controls on the screen.
    private bool _hasControls;
    private bool _hasSeenStrip;

    /// <summary>What there is of the screen for the windows, as they should know it.</summary>
    private Rect2 ScreenNow
    {
        get
        {
            var screen = GetViewport().GetVisibleRect();
            if (!IsInstanceValid(_map) || !_map.IsInsideTree() || !_map.Strip.Visible)
            {
                return screen;
            }

            CheckStripFits();
            return screen.GrowSide(Side.Bottom, -_map.Strip.Height);
        }
    }

    /// <summary>All that it says is seen whole, from side to side.</summary>
    private void CheckStripFits()
    {
        var place = _map.Strip.GetGlobalRect();
        var content = _map.Strip.Content;
        var where = $"{string.Join("|", _map.Strip.Texts)} in {GetWindow().Size}";
        Check(!content.HasArea() || place.Grow(0.5f).Encloses(content.Grow(-0.01f)), $"The controls take {content} of {place} with {where}");
        Check(Math.Abs(place.End.Y - GetViewport().GetVisibleRect().End.Y) < 0.01, $"The controls end at {place.End.Y} with {where}");
        foreach (var label in LabelsIn(_map.Strip))
        {
            var pixel = GetViewport().GetFinalTransform() * label.GlobalPosition;
            Check(pixel.DistanceTo(pixel.Round()) < 0.02f, $"\"{label.Text}\" of the controls starts at the pixel {pixel} with {where}");
            Check(label.Size.X >= label.GetMinimumSize().X && place.Grow(0.5f).Encloses(label.GetGlobalRect()), $"\"{label.Text}\" of the controls takes {label.GetGlobalRect()} of {place} with {where}");
        }
    }

    /// <summary>The window of the controls also fits above the strip.</summary>
    private async Task CheckControlsOverMap()
    {
        await OpenGame();
        var keyboard = new Keyboard(this);
        await keyboard.OpenMapMenu();
        await keyboard.ChooseOption("Controls");
        foreach (var size in StyleSizes)
        {
            GetWindow().Size = size;
            await Frames(3);
            for (var page = 0; page < ControlsScreen.Pages.Length; page++)
            {
                Controls.Jump(1);
                await Frames(3);
                CheckStyled(Controls, $"page {page} of the controls over the map, {size}");
            }
        }
    }

    /// <summary>Runs the checks of other parts with the controls on the screen, which leaves less for all the rest.</summary>
    private async Task WithControls(params Func<Task>[] checks)
    {
        _hasControls = true;
        DeleteSettings();
        try
        {
            foreach (var check in checks)
            {
                _hasSeenStrip = false;
                await Run(check, check.Method.Name);
                Check(_hasSeenStrip, $"{check.Method.Name} did not have the controls on the screen");
            }
        }
        finally
        {
            _hasControls = false;
            DeleteSettings();
        }
    }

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
        new("only one left to act", async keys =>
        {
            Restart(_map.Battle.State.WithUnits(_map.Battle.State.Units.Select(unit => unit with { HasActed = unit.Id != 0 && unit.Army == 0 })));
            await keys.Point(Sigurd);
        }, "Enter Choose|M Menu|F Danger zone|R See unit"),
        new("the last one left at the gate, for who is inside", async keys =>
        {
            var state = _map.Battle.State;
            Restart(state.WithUnits(state.AllUnits.Select(unit => unit.Id == 1 ? Home(unit) : unit with { HasActed = unit.Id != 0 && unit.Army == 0 })));
            await keys.Choose(Sigurd);
            await keys.Back();
            await keys.Point(HomeGate);
        }, "Enter Castle|M Menu|F Danger zone"),
        new("the gate after the last of two units, with someone inside", async keys =>
        {
            var state = _map.Battle.State;
            Restart(state.WithUnits(state.AllUnits.Select(unit => unit.Id == 1 ? Home(unit) : unit with { HasActed = unit.Id is not (0 or 2) && unit.Army == 0 })));
            await keys.Choose(VectorOf(state.Unit(2).Position));
            await keys.Back();
            await keys.Point(HomeGate);
        }, "Enter Castle|M Menu|Q Previous unit|F Danger zone"),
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
            await Tap(PhysicalKey(Key.Down));
        }, "Esc Back|F Danger zone"),
        new("the options", async keys =>
        {
            await keys.OpenMapMenu();
            await keys.ChooseOption("Options");
        }, "Enter Next value|Esc Back|Left, right Change value|F Danger zone"),
        new("a volume in the middle", keys => OpenVolume(keys, 50), "Enter Next value|Esc Back|Left, right Change value|F Danger zone"),
        new("a volume at its lowest", keys => OpenVolume(keys, 0), "Enter Next value|Esc Back|Right Change value|F Danger zone"),
        new("a volume at its highest", keys => OpenVolume(keys, 100), "Enter Next value|Esc Back|Left Change value|F Danger zone"),
        new("the castle over the map", async keys =>
        {
            _map.Battle.Settings.CastleView = CastleView.Window;
            await OpenCastleWithTwo(keys);
            _map.Battle.Settings.CastleView = CastleView.Full;
        }, "Enter Choose|Esc Back|Q, E Other unit|R See unit"),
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

    private async Task OpenVolume(Keyboard keys, int volume)
    {
        _map.Battle.Settings.MusicVolume = volume;
        await keys.OpenMapMenu();
        await keys.ChooseOption("Options");
        while (OpenedMenu.SelectedText != "Music")
        {
            await Tap(PhysicalKey(Key.Up));
        }
    }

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
        UseControls(true);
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

            await CheckSilentButtons(moment.Name, device, Again);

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
                await Frames(2);
                if (device == InputDevice.Mouse && _map.Battle.Step is BattleStep.Free or BattleStep.Moving or BattleStep.Looking)
                {
                    var place = ScreenPosition(_map.Cursor.Tile);
                    // From far enough to be a mouse that the player moves.
                    await MoveMouse(place + new Vector2(0, 40), Vector2.One);
                    await MoveMouse(place, Vector2.One);
                }

                // Something that does nothing, to tell the game with what the player is now.
                if (device == InputDevice.Gamepad)
                {
                    await Send(new InputEventJoypadButton { ButtonIndex = JoyButton.Guide }, true);
                    await Send(new InputEventJoypadButton { ButtonIndex = JoyButton.Guide }, false);
                }

                if (Screens.Device.Current == device)
                {
                    Check(StripText == TextOf(_map.Battle.HintsFor(device), device), $"With {moment.Name}, the screen says {StripText}");
                    CheckStripFits();
                }
                else
                {
                    Check(device == InputDevice.Mouse && _map.Battle.Step is not (BattleStep.Free or BattleStep.Moving or BattleStep.Looking));
                }

                return _map.Battle.HintsFor(device).Count;
            }
        }
    }

    /// <summary>A button that is not named does nothing, unless another that is named does the same.</summary>
    private async Task CheckSilentButtons(string moment, InputDevice device, Func<Task> again)
    {
        if (device == InputDevice.Mouse)
        {
            // It can click on many things, which are in sight.
            return;
        }

        var named = _map.Battle.HintsFor(device).Where(hint => hint.IsAvailable && hint.ButtonOf(device) is not null)
            .SelectMany(hint => ActionsOf(hint, device)).Select(ButtonOf).ToHashSet();
        foreach (var action in (string[])["accept", "cancel", "open_menu", "unit_sheet", "conversation_log", "danger_zone", "skip_event", "next_unit", "previous_unit", "cursor_fast", .. DirectionsIn(_map.Battle.Step)])
        {
            // The first two go back, which is named. The gamepad has the same button for the sheet and the log. The last one goes to the
            // unit before, where the next one is named.
            var isTheSame = (_map.Battle.Step, action) is (BattleStep.Looking, "accept") or (BattleStep.Sheet, "unit_sheet")
                || (_map.Battle.Step == BattleStep.Sheet && ButtonOf(action) == ButtonOf("unit_sheet"))
                || (action == "previous_unit" && named.Contains(ButtonOf("next_unit")));
            if (named.Contains(ButtonOf(action)) || isTheSame)
            {
                continue;
            }

            var before = (Seen, StripText);
            var others = WithoutJump(StripText);
            await Tap(InputMap.ActionGetEvents(action).First(IsOfDevice));
            // Known exception, DAN-204: at the gate, this jump may stay there, and it counts only for the next one.
            if (action is "next_unit" or "previous_unit" && _map.Battle.Step == BattleStep.Free && _map.Cursor.Tile == HomeGate)
            {
                Check(WithoutJump(StripText) == others, $"With {moment}, the button of {action} changes the strip from {before.StripText} to {StripText}");
                before.StripText = StripText;
            }

            Check((Seen, StripText) == before, $"With {moment}, the button of {action} does something, and it is not named");
            await again();
        }

        static string WithoutJump(string text) =>
            string.Join("|", text.Split('|').Where(hint => !hint.EndsWith(" Next unit") && !hint.EndsWith(" Previous unit")));

        string ButtonOf(string action) => InputMap.ActionGetEvents(action).First(IsOfDevice) switch
        {
            InputEventKey key => $"{key.PhysicalKeycode}",
            InputEventJoypadButton button => $"{button.ButtonIndex}",
            var other => $"{other}",
        };

        bool IsOfDevice(InputEvent input) => device == InputDevice.Keyboard ? input is InputEventKey : input is InputEventJoypadButton;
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
            _map.Interface.GetChildren().OfType<Control>().Where(window => window.Visible && window is not ControlStrip)
                .SelectMany(window => LabelsIn(window).Select(label => $"{label.Text}{label.GetGlobalRect().Position}{label.ThemeTypeVariation}").Append(window switch
                {
                    ChoiceMenu menu => $"{menu.Selected}",
                    CastleScreen castle => $"{castle.Seat}{castle.SelectedCommand}",
                    SaveScreen saves => $"{saves.IsAsking}{saves.Selected}",
                    _ => "",
                }))));

    /// <summary>What the named buttons of a hint do. At the end of an option, only one of its two is named.</summary>
    private static string[] ActionsOf(ControlHint hint, InputDevice device) => hint.ButtonOf(device) switch
    {
        "Left" => ["cursor_left"],
        "Right" => ["cursor_right"],
        _ => [.. hint.Row.Actions.Where(action => action != "cycle_units")],
    };

    /// <summary>The directions that do something else than marking the next one, where they do.</summary>
    private static string[] DirectionsIn(BattleStep step) => step switch
    {
        BattleStep.Menu => ["cursor_left", "cursor_right"],
        BattleStep.Forecast => ["cursor_left", "cursor_right", "cursor_up", "cursor_down"],
        _ => [],
    };

    /// <summary>The ways to press what a hint names.</summary>
    private IEnumerable<Func<Task>> PressesOf(ControlHint hint, InputDevice device)
    {
        if (device != InputDevice.Mouse)
        {
            foreach (var action in ActionsOf(hint, device))
            {
                yield return () => Tap(InputMap.ActionGetEvents(action).First(input => device == InputDevice.Keyboard
                    ? input is InputEventKey
                    : input is InputEventJoypadButton));
            }

            yield break;
        }

        var mouse = new Mouse(this);
        var pointed = ScreenPosition(_map.Cursor.Tile);
        if (hint is { IsAvailable: true } && hint.ButtonOf(device) == "Click ‹ or ›")
        {
            // Both of them.
            foreach (var isNext in new[] { true, false })
            {
                yield return () => _map.Battle.Step == BattleStep.Menu ? mouse.Change(OpenedMenu, isNext) : mouse.ChangeWeapon(isNext);
            }

            yield break;
        }

        yield return () => hint.ButtonOf(device) switch
        {
            "Click it" when _map.Battle.Step == BattleStep.Menu => mouse.Click(
                LabelsIn(OpenedMenu).First(label => label.Text == OpenedMenu.SelectedText).GetGlobalRect().GetCenter(), MouseButton.Left),
            "Click it" when _map.Battle.Step == BattleStep.Castle => mouse.Click(
                Castle.IsChoosingCommand ? Castle.CommandArea.GetCenter() : Castle.SeatPlaces[Castle.Seat].GetCenter(), MouseButton.Left),
            "Click it" when _map.Battle.Step == BattleStep.Saves => mouse.ChooseSlot(Saves.Selected + 1),
            // There is nothing to buy or to repair.
            "Click it" when !hint.IsAvailable => Frames(1),
            "Left click" => mouse.Click(pointed, MouseButton.Left),
            "Right click" => mouse.Click(pointed, MouseButton.Right),
            "Wheel click" => mouse.Click(_map.Battle.Step == BattleStep.Menu ? new Vector2(4, 4) : pointed, MouseButton.Middle),
            "Click the enemy" => mouse.Click(pointed, MouseButton.Left),
            "Click ›" => mouse.Change(OpenedMenu, isNext: true),
            "Click ‹" => mouse.Change(OpenedMenu, isNext: false),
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
        await Tap(PhysicalKey(Key.Shift));
        Check(last.Current == InputDevice.Keyboard);
        await MoveMouse(new Vector2(730, 300), new Vector2(100, 0));
        Check(last.Current == InputDevice.Mouse, "One long movement is enough");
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
