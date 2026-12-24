using System.Text.Json;
using Fe4.Game.Map;
using Godot;

namespace Fe4.Game.Tests;

/// <summary>Saves pictures of the map as the game draws it. <c>tools/check_map_view.py</c> runs it and compares them.</summary>
public partial class CaptureMap : Node
{
    // 16:9 and 21:9, with sizes that Godot must scale by a fraction and some with odd sides.
    private static readonly Vector2I[] Windows = [new(1280, 720), new(1600, 900), new(1366, 768), new(1680, 720), new(1511, 647)];

    private readonly List<object> _pictures = [];
    private string _folder = "";
    private MapScreen _map = null!;

    public override async void _Ready()
    {
        try
        {
            _folder = OS.GetCmdlineUserArgs().Single();
            _map = GD.Load<PackedScene>("res://Map/Map.tscn").Instantiate<MapScreen>();
            AddChild(_map);
            _map.Open(ProjectSettings.GlobalizePath("res://../extracted"), "prologue");

            // Some pictures have only the map. The player's mouse must not move it.
            _map.Cursor.Hide();
            _map.Camera.SetProcessUnhandledInput(false);
            foreach (var window in Windows)
            {
                await CaptureWindow(window);
            }

            await File.WriteAllTextAsync(Path.Combine(_folder, "pictures.json"), JsonSerializer.Serialize(_pictures));
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
    }

    private async Task CaptureWindow(Vector2I size)
    {
        GetWindow().Size = size;
        await ToSignal(GetTree().CreateTimer(0.5), SceneTreeTimer.SignalName.Timeout);
        var frame = _map.Camera.Frame;
        for (var zoom = frame.MinZoom; zoom <= frame.MaxZoom; zoom++)
        {
            frame.ZoomBy(zoom - frame.Zoom, 0, 0);
            foreach (var corner in new Vector2[] { new(-1, -1), new(1, -1), new(1, 1), new(-1, 1) })
            {
                _map.Camera.Pan(corner * 10_000);
                await Capture();
            }

            // From the corner to somewhere in the middle, off the grid.
            _map.Camera.Pan(new Vector2(203.4f, -77.7f));
            await Capture();
            await CaptureCursor();
        }
    }

    private async Task CaptureCursor()
    {
        var cursor = _map.Cursor;
        cursor.Show();
        _map.Camera.Follow(cursor.Tile.X * MapFrame.TileSize, cursor.Tile.Y * MapFrame.TileSize);
        foreach (var isOpen in new[] { true, false })
        {
            while (cursor.IsOpen != isOpen)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            await Capture();
        }

        cursor.Hide();
    }

    private async Task Capture()
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var frame = _map.Camera.Frame;
        var file = $"{_pictures.Count:D3}.png";
        GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_folder, file));
        _pictures.Add(new
        {
            file,
            width = GetWindow().Size.X,
            height = GetWindow().Size.Y,
            zoom = frame.Zoom,
            left = (int)Math.Round(frame.Left * frame.Zoom),
            top = (int)Math.Round(frame.Top * frame.Zoom),
            cursor = _map.Cursor.Visible
                ? new { x = _map.Cursor.Tile.X, y = _map.Cursor.Tile.Y, isOpen = _map.Cursor.IsOpen }
                : null,
        });
    }
}
