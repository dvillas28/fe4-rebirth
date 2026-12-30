using System.Text.Json;
using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Game.Map;
using Fe4.Game.Play;
using Godot;

namespace Fe4.Game.Tests;

/// <summary>Saves pictures of the map as the game draws it. <c>tools/check_map_view.py</c> runs it and compares them.</summary>
public partial class CaptureMap : Node
{
    // 16:9 and 21:9, with sizes that Godot must scale by a fraction and some with odd sides.
    // The last one leaves bars when the map is as far as it goes.
    private static readonly Vector2I FullScreen = new(1920, 1080);
    private static readonly Vector2I[] Windows = [new(1280, 720), new(1600, 900), new(1366, 768), new(1680, 720), new(1511, 647), FullScreen];

    private const int CrowdPictures = 8;
    private const int CrowdSide = 8;
    private const int CrowdLeft = 20;
    // In the first row, where the heads of the tall ones are past the edge of the map.
    private const int CrowdTop = 0;

    private readonly List<object> _pictures = [];
    private string _folder = "";
    private string _chapter = "";
    private MapScreen _map = null!;

    public override async void _Ready()
    {
        try
        {
            _folder = OS.GetCmdlineUserArgs().Single();
            _map = GD.Load<PackedScene>("res://Map/Map.tscn").Instantiate<MapScreen>();
            AddChild(_map);
            var data = ProjectSettings.GlobalizePath("res://../extracted");
            _map.Open(data, "prologue");
            _chapter = Path.Combine(data, "chapters", "prologue.json");

            while (_map.Battle.Step == BattleStep.Busy)
            {
                _map.Battle.Playback.Scene.SkipEvent();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            // Some pictures have only the map. The player's mouse must not move it.
            _map.Panel.ProcessMode = _map.Terrain.ProcessMode = ProcessModeEnum.Disabled;
            _map.Cursor.Hide();
            _map.Camera.SetProcessUnhandledInput(false);
            foreach (var window in Windows)
            {
                await CaptureWindow(window);
            }

            ShowCrowd(data);
            foreach (var (window, zoom) in new[] { (Windows[0], _map.Camera.Frame.MaxZoom), (FullScreen, 0) })
            {
                Resize(window);
                await ToSignal(GetTree().CreateTimer(0.5), SceneTreeTimer.SignalName.Timeout);
                _map.Camera.Frame.ZoomBy(zoom - _map.Camera.Frame.Zoom, 0, 0);
                for (var i = 0; i < CrowdPictures; i++)
                {
                    await ToSignal(GetTree().CreateTimer(0.27), SceneTreeTimer.SignalName.Timeout);
                    _map.Camera.Follow(CrowdLeft * MapFrame.TileSize, CrowdTop * MapFrame.TileSize);
                    await Capture();
                }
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

    /// <summary>Puts units of every side side by side. In the prologue none overlaps another.</summary>
    private void ShowCrowd(string data)
    {
        var chapter = ChapterData.Load(_chapter);
        // Two tall sprites for each short one.
        var characters = chapter.StartingUnits.Select(unit => unit.CharacterId).Distinct().ToArray();
        int[] tall = [1, 2, 7];
        var units = Enumerable.Range(0, CrowdSide * CrowdSide).Select(i => new UnitPlacement(
            i % 3 == 2 ? characters[i % characters.Length] : tall[i / 3 % tall.Length],
            CrowdLeft + i * 7 % (CrowdSide * CrowdSide) % CrowdSide,
            CrowdTop + i * 7 % (CrowdSide * CrowdSide) / CrowdSide,
            i % 4,
            IsLeader: false,
            Ai: null,
            Formation: null));
        Allegiance[] sides = [Allegiance.Own, Allegiance.Enemy, Allegiance.Allied, Allegiance.Neutral];
        chapter = chapter with
        {
            Armies = [new ArmyData(null, null, sides), .. sides[1..].Select(side => new ArmyData(null, null, [side]))],
            StartingUnits = [.. units],
        };
        _chapter = Path.Combine(_folder, "crowd.json");
        chapter.Save(_chapter);
        var sprites = Path.Combine(data, "map-sprites");
        var setup = new BattleSetup(GameData.Load(data), HolyBloodData.Load(Path.Combine(data, "holy-blood.json")));
        _map.Units.Show(
            setup.Start(chapter, BattleMap.From(MapData.Load(Path.Combine(data, "maps", "prologue")))),
            MapSpriteData.Load(sprites),
            sprites);
    }

    private void Resize(Vector2I size)
    {
        // The system does not let a window take the whole screen, so the largest size needs the real full screen.
        GetWindow().Mode = size == FullScreen ? Window.ModeEnum.Fullscreen : Window.ModeEnum.Windowed;
        if (size != FullScreen)
        {
            GetWindow().Size = size;
        }
    }

    private async Task CaptureWindow(Vector2I size)
    {
        Resize(size);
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
            chapter = _chapter,
            unitFrame = _map.Units.Frame,
            zoom = frame.Zoom,
            left = (int)Math.Round(frame.Left * frame.Zoom),
            top = (int)Math.Round(frame.Top * frame.Zoom),
            cursor = _map.Cursor.Visible
                ? new { x = _map.Cursor.Tile.X, y = _map.Cursor.Tile.Y, isOpen = _map.Cursor.IsOpen }
                : null,
        });
    }
}
