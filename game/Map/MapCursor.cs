using Fe4.Core.Data;
using Godot;

namespace Fe4.Game.Map;

/// <summary>Marks the tile the player points at, with the original's four corners.</summary>
public partial class MapCursor : Node2D
{
    private const int Size = MapFrame.TileSize;
    private const double TicksPerSecond = 60;

    private MapCamera _camera = null!;
    private CursorMotion _motion = null!;
    private MapCursorData _look = null!;
    private Texture2D? _picture;
    private double _ticks;

    /// <summary>While held, only the game moves it.</summary>
    public bool IsHeld { get; set; }

    public Vector2I Tile => new(_motion.Tile.X, _motion.Tile.Y);

    /// <summary>The corners close and open all the time.</summary>
    public bool IsOpen { get; private set; }

    /// <summary>Throws an <see cref="IOException"/> or <see cref="InvalidDataException"/> if the picture is not usable.</summary>
    public void LoadLook(MapCursorData look, string folder)
    {
        _look = look;
        _picture?.Dispose();
        // The lower half is for when a unit is selected.
        _picture = PictureFile.Load(Path.Combine(folder, "cursor.png"), new Vector2I(2, 4) * look.CornerSize);
        QueueRedraw();
    }

    /// <summary>Changes the look, as the original does while a unit is selected.</summary>
    public bool IsSelecting
    {
        get;
        set
        {
            field = value;
            QueueRedraw();
        }
    }

    /// <summary>Goes to a tile at once, and brings the camera if it cannot be seen.</summary>
    public void PlaceAt(Vector2I tile)
    {
        _motion.Place(tile.X, tile.Y);
        _camera.Follow(_motion.X, _motion.Y);
        Apply();
    }

    public void Start(MapCamera camera, int width, int height)
    {
        _camera = camera;
        _camera.CursorReach = Math.Max(_look.Closed.Far, _look.Open.Far) + _look.CornerSize - Size;
        _motion = new CursorMotion(width, height);
        _motion.Place(width / 2, height / 2);
        Apply();
    }

    // The script still has it when the game closes. See Main.
    public override void _ExitTree() => _picture?.Dispose();

    public override void _Process(double delta)
    {
        Animate(delta);
        if (IsHeld)
        {
            return;
        }

        var previous = Tile;
        var x = Direction("cursor_left", "cursor_right");
        var y = Direction("cursor_up", "cursor_down");
        if (x != 0 || y != 0)
        {
            _camera.ReleaseMouse();
        }

        if (_camera.Mouse is { } mouse)
        {
            var tile = _camera.TileAt(mouse);
            _motion.Place(tile.X, tile.Y);
        }
        else
        {
            MoveWithButtons(delta, x, y);
        }

        Apply();
        if (Tile != previous)
        {
            this.Sound("map-cursor");
        }
    }

    public override void _Draw()
    {
        if (_picture is null)
        {
            return;
        }

        var position = IsOpen ? _look.Open : _look.Closed;
        var size = new Vector2(_look.CornerSize, _look.CornerSize);
        foreach (var corner in new Vector2[] { new(0, 0), new(1, 0), new(0, 1), new(1, 1) })
        {
            var place = new Vector2(position.Near, position.Near) + corner * (position.Far - position.Near);
            DrawTextureRectRegion(_picture, new Rect2(place, size), new Rect2((corner + (IsSelecting ? new Vector2(0, 2) : Vector2.Zero)) * size, size));
        }
    }

    private static int Direction(StringName negative, StringName positive) =>
        (IsPressed(positive) ? 1 : 0) - (IsPressed(negative) ? 1 : 0);

    /// <summary>Also true for a press shorter than a frame.</summary>
    private static bool IsPressed(StringName action) =>
        Input.IsActionPressed(action) || Input.IsActionJustPressed(action);

    private void MoveWithButtons(double delta, int x, int y)
    {
        if (!_motion.IsMoving)
        {
            // The camera may have moved away on its own.
            var visible = _camera.Frame.NearestVisible(_motion.Tile.X, _motion.Tile.Y);
            if (visible != _motion.Tile)
            {
                _motion.Place(visible.X, visible.Y);
            }
        }

        _motion.Advance(delta, x, y, Input.IsActionPressed("cursor_fast"));
        if (_motion.IsMoving || x != 0 || y != 0)
        {
            _camera.Follow(_motion.X, _motion.Y);
        }
    }

    private void Animate(double delta)
    {
        _ticks = (_ticks + delta * TicksPerSecond) % (_look.Closed.Ticks + _look.Open.Ticks);
        var isOpen = _ticks >= _look.Closed.Ticks;
        if (isOpen != IsOpen)
        {
            IsOpen = isOpen;
            QueueRedraw();
        }
    }

    private void Apply()
    {
        Position = new Vector2((float)_motion.X, (float)_motion.Y);
        _camera.Focus = Position + new Vector2(Size, Size) / 2;
    }
}
