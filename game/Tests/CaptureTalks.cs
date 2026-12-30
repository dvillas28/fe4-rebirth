using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Game.Map;
using Fe4.Game.Play;
using Godot;

namespace Fe4.Game.Tests;

/// <summary>PROTOTYPE.</summary>
public partial class CaptureTalks : Node
{
    private MapScreen _map = null!;
    private string _folder = "";

    public override async void _Ready()
    {
        try
        {
            _folder = OS.GetCmdlineUserArgs().First();
            var settings = GameSettings.Load();
            settings.ShowsTalks = true;
            settings.ShowsDanger = OS.GetCmdlineUserArgs().Length > 1;
            settings.Save();
            var main = GD.Load<PackedScene>("res://Main.tscn").Instantiate();
            AddChild(main);
            await ToSignal(GetTree().CreateTimer(0.3), SceneTreeTimer.SignalName.Timeout);
            var screens = main.GetChildren().OfType<Fe4.Game.Menus.GameScreens>().Single();
            screens.Title!.ShowMenu();
            while (screens.Title.Menu.SelectedText != "New game")
            {
                await Tap("cursor_down");
            }

            await Tap("accept");
            screens.Opening!.End();
            _map = screens.Map!;
            await UntilReady();
            for (var i = 0; i < 9 && _map.Battle.State.Turn < 3; i++)
            {
                _map.Cursor.PlaceAt(new Vector2I(50, 15));
                await Tap("open_menu");
                while (_map.Interface.GetChildren().OfType<ChoiceMenu>().Last(menu => menu.Visible).SelectedText != "End turn")
                {
                    await Tap("cursor_down");
                }

                await Tap("accept");
                await UntilReady();
            }

            var state = _map.Battle.State;
            GD.Print($"turn {state.Turn}");
            var folder = _folder;
            foreach (var look in new[] { "A", "B", "C" })
            {
            TalkMarks.Style = look;
            _folder = Path.Combine(folder, look);
            await Take("169-lejos", new(1280, 720), -9, new(58, 13), new(57, 17));
            await Take("169-normal", new(1280, 720), 3, new(58, 13), new(57, 17));
            var quan = state.Units.Single(unit => unit.Character.Id == 6);
            await Take("169-quan", new(1280, 720), 3, new(58, 13), Of(quan));
            await Take("219-lejos", new(1680, 720), -9, new(50, 10), Of(quan));
            await Take("chica", new(640, 360), -9, new(56, 13), Of(quan));
            await Take("chica-normal", new(640, 360), 2, new(56, 13), Of(quan));
            await Take("sigurd", new(1280, 720), 3, new(58, 13), new(60, 13));
            await Take("azel-lejos-de-sigurd", new(1280, 720), 4, new(44, 4), new(44, 3));
            _map.Cursor.PlaceAt(new(44, 3));
            await Tap("accept");
            await Take("azel-elegido", new(1280, 720), 2, new(50, 8), new(46, 5));
            await Tap("cancel");
            }

            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
    }

    private static Vector2I Of(BattleUnit unit) => new(unit.Position.X, unit.Position.Y);

    private async Task UntilReady()
    {
        do
        {
            _map.Battle.Playback.Scene.SkipEvent();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        while (_map.Battle.Step == BattleStep.Busy);
    }

    private async Task Tap(string action)
    {
        foreach (var isPressed in new[] { true, false })
        {
            Input.ParseInputEvent(new InputEventAction { Action = action, Pressed = isPressed });
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private async Task Take(string name, Vector2I size, int zoom, Vector2I center, Vector2I cursor)
    {
        GetWindow().Size = size;
        await ToSignal(GetTree().CreateTimer(0.4), SceneTreeTimer.SignalName.Timeout);
        _map.Camera.ReleaseMouse();
        _map.Camera.Frame.ZoomBy(zoom - _map.Camera.Frame.Zoom, 0, 0);
        _map.Camera.CenterOn(center.X * 16, center.Y * 16);
        _map.Cursor.PlaceAt(cursor);
        await ToSignal(GetTree().CreateTimer(0.1), SceneTreeTimer.SignalName.Timeout);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_folder, $"{name}.png"));
    }
}
