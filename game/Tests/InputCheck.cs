using System.Runtime.CompilerServices;
using Fe4.Core.Data;
using Fe4.Game.Map;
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
            // The whole game, because what surrounds the map could keep the input from it.
            var main = GD.Load<PackedScene>("res://Main.tscn").Instantiate();
            AddChild(main);
            _map = main.GetChildren().OfType<MapScreen>().Single();
            await Frames(2);
            await CheckCursorLook();
            await CheckCursorKeys();
            await CheckCameraKeys();
            await CheckZoomKeys();
            await CheckMouse();
            await CheckGamepad();
            await CheckUnitPanel();
            await CheckPanelWithoutEnglishNames();
        }
        catch (Exception error)
        {
            _failures.Add(error.ToString());
        }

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
        _map.Units.Show(chapter, data, MapSpriteData.Load(sprites), sprites);
        foreach (var (tile, text) in new[] { (new Vector2I(60, 13), sigurd), (new Vector2I(5, 13), gerrard) })
        {
            _map.Camera.Follow(tile.X * MapFrame.TileSize, tile.Y * MapFrame.TileSize);
            await MoveMouse(ScreenPosition(tile), Vector2.One);
            Check(PanelText == text);
        }
    }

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
