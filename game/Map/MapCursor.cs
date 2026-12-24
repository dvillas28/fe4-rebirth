using Godot;

namespace Fe4.Game.Map;

/// <summary>Marks the tile the player points at. Its look is a stand-in for the original's.</summary>
public partial class MapCursor : Node2D
{
    private const int Size = MapFrame.TileSize;
    private const int CornerLength = 5;

    private MapCamera _camera = null!;
    private CursorMotion _motion = null!;

    public Vector2I Tile => new(_motion.Tile.X, _motion.Tile.Y);

    public void Start(MapCamera camera, int width, int height)
    {
        _camera = camera;
        _motion = new CursorMotion(width, height);
        _motion.Place(width / 2, height / 2);
        Apply();
    }

    public override void _Process(double delta)
    {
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
    }

    public override void _Draw()
    {
        DrawCorners(new Color(0.08f, 0.08f, 0.2f), thickness: 3, offset: 2);
        DrawCorners(Colors.White, thickness: 1, offset: 1);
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

    private void Apply()
    {
        Position = new Vector2((float)_motion.X, (float)_motion.Y);
        _camera.Focus = Position + new Vector2(Size, Size) / 2;
    }

    private void DrawCorners(Color color, int thickness, int offset)
    {
        // Each corner is two bars that start outside the tile.
        var length = CornerLength + (thickness - 1) / 2;
        foreach (var isRight in new[] { false, true })
        {
            foreach (var isBottom in new[] { false, true })
            {
                var x = isRight ? Size + offset : -offset;
                var y = isBottom ? Size + offset : -offset;
                var toX = isRight ? -1 : 1;
                var toY = isBottom ? -1 : 1;
                DrawRect(new Rect2(x, y, toX * length, toY * thickness).Abs(), color);
                DrawRect(new Rect2(x, y, toX * thickness, toY * length).Abs(), color);
            }
        }
    }
}
