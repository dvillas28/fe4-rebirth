using System.Text.RegularExpressions;
using Fe4.Game.Menus;
using Fe4.Game.Play;
using Godot;

namespace Fe4.Game.Tests;

/// <summary>The screen that says how to play.</summary>
public partial class InputCheck
{
    private ControlsScreen Controls =>
        Screens.Title?.Controls ?? _map.Interface.GetChildren().OfType<ControlsScreen>().Single(screen => screen.Visible);

    /// <summary>
    /// Every button of the project's input map is in the screen, in the row of its action and in the same order, and the row names no
    /// other. What the game looks for by itself, as a click on something, is not in the input map.
    /// </summary>
    private void CheckControlNames()
    {
        var rows = ControlsScreen.Pages.SelectMany(page => page.Rows).ToArray();
        var actions = InputMap.GetActions().Select(action => $"{action}").Where(action => !action.StartsWith("ui_")).ToArray();
        Check(!actions.Except(rows.SelectMany(row => row.Actions)).Any());
        Check(rows.SelectMany(row => row.Actions).All(actions.Contains));
        var events = actions.SelectMany(action => InputMap.ActionGetEvents(action)).ToArray();
        string[] keys = [.. events.OfType<InputEventKey>().Select(NameOf), "Arrows"];
        string[] buttons = [.. events.Where(IsOfGamepad).Select(NameOf)];
        foreach (var row in rows)
        {
            var own = row.Actions.SelectMany(action => InputMap.ActionGetEvents(action)).ToArray();
            var ownKeys = own.OfType<InputEventKey>().Select(NameOf).ToHashSet();
            if (ownKeys.IsSupersetOf(["left", "right", "up", "down"]))
            {
                ownKeys = ["arrows"];
            }

            Compare(row.Name, row.Keyboard, keys, ownKeys);
            Compare(row.Name, row.Gamepad, buttons, own.Where(IsOfGamepad).Select(NameOf).ToHashSet());
            var ownMouse = own.OfType<InputEventMouseButton>().Select(NameOf).ToHashSet();
            if (ownMouse.Count > 0)
            {
                Compare(row.Name, row.Mouse, ["right click", "left click", "middle click", "wheel", "drag"], ownMouse);
            }

            CheckOrder(row, row.Keyboard, input => input is InputEventKey);
            CheckOrder(row, row.Gamepad, IsOfGamepad);
        }

        void Compare(string row, string text, IEnumerable<string> known, HashSet<string> expected)
        {
            // With Tab, it is what tells the direction, and not the button to go faster.
            text = text.Replace("Shift+", "");
            var named = known.Select(name => name.ToLowerInvariant()).Distinct()
                .Where(name => Regex.IsMatch(text.ToLowerInvariant(), $@"(?<![\w-]){Regex.Escape(name)}(?![\w-])"));
            Check(expected.SetEquals(named), $"\"{row}\" says \"{text}\", and the buttons are {string.Join(", ", expected)}");
        }

        static bool IsOfGamepad(InputEvent input) => input is InputEventJoypadButton or InputEventJoypadMotion;

        void CheckOrder(ControlRow row, string text, Func<InputEvent, bool> isOfDevice)
        {
            // The arrows have only one name when they go together.
            var places = row.Actions
                .Select(action => InputMap.ActionGetEvents(action).Where(isOfDevice)
                    .Select(input => text.IndexOf(NameOf(input), StringComparison.OrdinalIgnoreCase)).Where(place => place >= 0).ToArray())
                .Where(found => found.Length > 0).Select(found => found.Min()).ToArray();
            Check(places.SequenceEqual(places.Order()), $"\"{row.Name}\" says \"{text}\" in another order");
        }

        static string NameOf(InputEvent input) => input switch
        {
            InputEventKey key => (key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode) switch
            {
                Key.Enter or Key.KpEnter => "enter",
                Key.Escape => "esc",
                // The same key, without Shift, on many keyboards.
                Key.Plus or Key.Equal or Key.KpAdd => "+",
                Key.Minus or Key.KpSubtract => "-",
                var other => $"{other}".ToLowerInvariant(),
            },
            InputEventJoypadButton button => button.ButtonIndex switch
            {
                JoyButton.LeftShoulder => "lb",
                JoyButton.RightShoulder => "rb",
                JoyButton.DpadLeft or JoyButton.DpadRight or JoyButton.DpadUp or JoyButton.DpadDown => "d-pad",
                var other => $"{other}".ToLowerInvariant(),
            },
            InputEventJoypadMotion motion => motion.Axis switch
            {
                JoyAxis.LeftX or JoyAxis.LeftY => "left stick",
                JoyAxis.RightX or JoyAxis.RightY => "right stick",
                JoyAxis.TriggerLeft => "lt",
                _ => "rt",
            },
            InputEventMouseButton button => button.ButtonIndex switch
            {
                MouseButton.Right => "right click",
                MouseButton.WheelUp or MouseButton.WheelDown => "wheel",
                // The project only has the others to drag.
                _ => "drag",
            },
            _ => throw new NotSupportedException($"{input} has no name here."),
        };
    }

    /// <summary>Opens, reads and closes the controls from the title, the map and the castle.</summary>
    private async Task CheckControls(Device device)
    {
        await OpenTitle();
        await device.ChooseInTitle("Controls");
        await Read();
        await BackInTitle(device);
        Check(Screens.Title is { Controls: null, Menu.SelectedText: "Controls" });
        if (device is Mouse mouse)
        {
            await device.ChooseInTitle("Controls");
            await mouse.Click(ButtonIn(Controls, "Back"), MouseButton.Left);
            Check(Screens.Title is { Controls: null, Menu.SelectedText: "Controls" });
        }

        await OpenGame();
        await device.OpenMapMenu();
        await device.ChooseOption("Controls");
        Check(_map.Battle.Step == BattleStep.Controls);
        var tile = _map.Cursor.Tile;
        await Read();
        Check(_map.Cursor.Tile == tile);
        await device.Back();
        Check(_map.Battle.Step == BattleStep.Menu && MenuText == MapMenu && OpenedMenu.SelectedText == "Controls");
        if (device is Mouse other)
        {
            // Outside the window, and with its button.
            await device.ChooseOption("Controls");
            await other.Click(new Vector2(4, 400), MouseButton.Left);
            Check(_map.Battle.Step == BattleStep.Menu && MenuText == MapMenu);
            await device.ChooseOption("Controls");
            await other.Click(ButtonIn(Controls, "Back"), MouseButton.Left);
            Check(_map.Battle.Step == BattleStep.Menu && MenuText == MapMenu);
        }

        await device.Back();
        Check(_map.Battle.Step == BattleStep.Free);

        // The menu also opens inside the castle, and there it goes back to it.
        await device.Choose(CastleWall);
        await Tap(PhysicalKey(Key.M));
        await device.ChooseOption("Controls");
        await device.Back();
        Check(MenuText == MapMenu);
        await device.Back();
        Check(_map.Battle.Step == BattleStep.Castle);

        async Task Read()
        {
            for (var page = ControlsScreen.Pages.Length - 1; page >= 0; page--)
            {
                await device.ChoosePage(Controls, page);
                Check(Controls.Page == page);
                Check(ControlsScreen.Pages[page].Rows.All(row =>
                    TextIn(Controls).Contains($"|{row.Name}|{row.Mouse}|{row.Keyboard}|{row.Gamepad}")));
            }
        }

        static Vector2 ButtonIn(Control window, string text) =>
            LabelsIn(window).First(label => label.Text == text).GetGlobalRect().GetCenter();
    }

    /// <summary>The whole window is seen in screens of several shapes, and it does not change from one page to another.</summary>
    private async Task CheckControlsFit()
    {
        await OpenTitle();
        await new Keyboard(this).ChooseInTitle("Controls");
        foreach (var size in new Vector2I[] { new(1024, 768), new(1680, 720), new(2400, 1080), new(1280, 720) })
        {
            GetWindow().Size = size;
            await Frames(3);
            var first = Controls.GetGlobalRect();
            foreach (var page in ControlsScreen.Pages)
            {
                Controls.Jump(1);
                await Frames(3);
                Check(Controls.GetGlobalRect() == first, $"{page.Name} changes the window from {first} to {Controls.GetGlobalRect()}");
                Check(
                    LabelsIn(Controls).Where(label => label.AutowrapMode == TextServer.AutowrapMode.Off && label.CustomMinimumSize.X > 0)
                        .All(label => label.GetMinimumSize().X < label.CustomMinimumSize.X - 8),
                    $"A text of {page.Name} does not fit in its column");
                Check(GetViewport().GetVisibleRect().Encloses(first), $"The controls take {first} in {size}");
            }
        }
    }
}
