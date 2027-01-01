using Godot;

namespace Fe4.Game.Map;

/// <summary>Moves and zooms the map with the player's input, by placing the node that holds it.</summary>
public partial class MapCamera : Node
{
    // In pixels of the map per second: as fast as the original's camera with the fast button.
    private const float PanSpeed = 8 * 60;

    // In pixels of the window, before Godot scales it.
    private const float EdgeSize = 12;
    private const float DragStart = 6;

    private readonly HashSet<StringName> _heldZooms = [];
    private Node2D _map = null!;
    private Vector2 _pressPosition;
    private bool _isPressed;

    // Since the press, far enough to drag the map, even if it is held.
    private bool _hasMoved;
    private bool _isMouseInside;

    // The size of the screen when the map was last placed, and what it left of it. See Taken.
    private Vector2I _screen;
    private int _taken;

    /// <summary>A click or a tap that did not drag the map, on this tile, or on none if it was on a bar.</summary>
    public event Action<Vector2I?>? Clicked;

    /// <summary>The same with the wheel, but not if it tried to drag the map while it is held.</summary>
    public event Action<Vector2I?>? WheelClicked;

    /// <summary>While held, the player cannot move or zoom the map. Clicks still count.</summary>
    public bool IsHeld { get; set; }

    /// <summary>Set once the map opens.</summary>
    public MapFrame Frame { get; private set; } = null!;

    /// <summary>Where the mouse points, or null if the player is using something else.</summary>
    public Vector2? Mouse { get; private set; }

    public bool IsDragging { get; private set; }

    /// <summary>Where zooming aims without a mouse, in pixels of the map.</summary>
    public Vector2 Focus { get; set; }

    /// <summary>How much of the bottom of the screen the map leaves to something else, in the screen's pixels.</summary>
    public Func<int> Taken { get; set; } = () => 0;

    /// <summary>How far the corners of the cursor go out of its tile, in pixels of the map.</summary>
    public int CursorReach { get; set; }

    /// <summary>How many screen pixels Godot draws for each unit of the window. The axes may differ slightly.</summary>
    private Vector2 WindowScale => GetViewport().GetFinalTransform().Scale;

    public void Start(Node2D map, int width, int height)
    {
        _map = map;
        var screen = GetWindow().Size;
        (_screen, _taken) = (screen, Taken());
        Frame = new MapFrame(width, height, screen.X, screen.Y - _taken);
        Apply();
    }

    public override void _EnterTree() => GetViewport().SizeChanged += Resize;

    public override void _ExitTree() => GetViewport().SizeChanged -= Resize;

    public override void _Notification(int what)
    {
        if (what == NotificationWMMouseEnter)
        {
            _isMouseInside = true;
        }
        else if (what == NotificationWMMouseExit)
        {
            _isMouseInside = false;
        }
        else if (what == NotificationWMWindowFocusOut || what == NotificationPaused)
        {
            // The button may be released where the game cannot see it.
            _isPressed = false;
            IsDragging = false;
            _heldZooms.Clear();
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventMouseMotion motion)
        {
            MoveMouse(motion);
        }
        else if (@event is InputEventMouseButton button && button.IsAction("camera_drag"))
        {
            var isClick = _isPressed && !button.Pressed && !IsDragging;
            var hasMoved = _hasMoved;
            (_isPressed, _hasMoved) = (button.Pressed, false);
            _pressPosition = button.Position;
            IsDragging = false;
            if (isClick && button.ButtonIndex == MouseButton.Left)
            {
                Clicked?.Invoke(TileUnder(button.Position));
            }
            else if (isClick && !hasMoved)
            {
                WheelClicked?.Invoke(TileUnder(button.Position));
            }
        }
        else if (IsHeld)
        {
            return;
        }
        else if (IsNewPress(@event, "zoom_in"))
        {
            Zoom(1, @event);
        }
        else if (IsNewPress(@event, "zoom_out"))
        {
            Zoom(-1, @event);
        }
    }

    public override void _Process(double delta)
    {
        if (IsHeld)
        {
            return;
        }

        var direction = Input.GetVector("camera_left", "camera_right", "camera_up", "camera_down");
        if (direction == Vector2.Zero)
        {
            direction = EdgeDirection();
        }

        var distance = direction * PanSpeed * (float)delta;
        if (distance.Y == 0)
        {
            distance.Y = Math.Min(BehindTaken(), PanSpeed * (float)delta);
        }

        if (distance != Vector2.Zero)
        {
            Pan(distance);
        }
    }

    /// <summary>
    /// How much of the tile that the mouse points at, with the cursor around it, is behind what is at the bottom of the screen, in
    /// pixels of the map. It is never more than what brings the edge of the tile to the mouse.
    /// </summary>
    private float BehindTaken()
    {
        if (_taken == 0 || !IsMouseFree || TileUnder(Mouse!.Value) is not { } tile)
        {
            return 0;
        }

        return Math.Max(0, (float)((tile.Y + 1) * MapFrame.TileSize + CursorReach - (Frame.Top + Frame.Height)));
    }

    private bool IsMouseFree => Mouse is not null && _isMouseInside && !_isPressed && GetWindow().HasFocus();

    /// <summary>The keyboard or a gamepad takes over until the mouse moves again.</summary>
    public void ReleaseMouse() => Mouse = null;

    /// <summary>Moves by a distance in pixels of the map.</summary>
    public void Pan(Vector2 distance)
    {
        Frame.Pan(distance.X, distance.Y);
        Apply();
    }

    public void Follow(double x, double y)
    {
        Frame.Follow(x, y);
        Apply();
    }

    /// <summary>See <see cref="MapFrame.CenterOn"/>.</summary>
    public void CenterOn(double x, double y)
    {
        Frame.CenterOn(x, y);
        Apply();
    }

    /// <summary>The tile under a point of the window, or null on a bar.</summary>
    public Vector2I? TileUnder(Vector2 position) =>
        !IsOnTaken(position) && Frame.IsOnMap(position.X * WindowScale.X, position.Y * WindowScale.Y) ? TileAt(position) : null;

    /// <summary>The tile under a point of the window, or the nearest one.</summary>
    public Vector2I TileAt(Vector2 position)
    {
        var height = position.Y * WindowScale.Y;
        if (IsOnTaken(position))
        {
            height = GetWindow().Size.Y - _taken - 1;
        }

        var (x, y) = Frame.TileAt(position.X * WindowScale.X, height);
        return new Vector2I(x, y);
    }

    private bool IsOnTaken(Vector2 position) => _taken > 0 && position.Y * WindowScale.Y >= GetWindow().Size.Y - _taken;

    private void MoveMouse(InputEventMouseMotion motion)
    {
        // Some systems report the mouse when the window opens or moves.
        if (motion.Relative == Vector2.Zero)
        {
            return;
        }

        _isMouseInside = true;
        Mouse = motion.Position;
        _hasMoved |= _isPressed && motion.Position.DistanceTo(_pressPosition) >= DragStart;
        if (_isPressed && !IsHeld && !IsDragging && _hasMoved)
        {
            // Catches up with the mouse, so that what was pressed stays under it.
            IsDragging = true;
            Drag(motion.Position - _pressPosition);
        }
        else if (IsDragging)
        {
            Drag(motion.Relative);
        }
    }

    private void Drag(Vector2 distance) => Pan(-distance * WindowScale / Frame.Zoom);

    /// <summary>A trigger sends many events while it is held. Only the first one counts.</summary>
    private bool IsNewPress(InputEvent @event, StringName action)
    {
        if (!@event.IsAction(action))
        {
            return false;
        }

        if (@event is not InputEventJoypadMotion)
        {
            return @event.IsActionPressed(action, allowEcho: true);
        }

        if (@event.IsActionPressed(action))
        {
            return _heldZooms.Add(action);
        }

        _heldZooms.Remove(action);
        return false;
    }

    private void Zoom(int steps, InputEvent @event)
    {
        var target = @event is InputEventMouseButton button
            ? button.Position * WindowScale
            : (Focus - new Vector2((float)Frame.Left, (float)Frame.Top)) * Frame.Zoom;
        Frame.ZoomBy(steps, target.X, target.Y);
        Apply();
    }

    private Vector2 EdgeDirection()
    {
        if (!IsMouseFree)
        {
            return Vector2.Zero;
        }

        var mouse = Mouse!.Value;

        // What is at the bottom of the screen counts as its edge. Otherwise the last row that is seen could stay half behind it.
        var size = GetViewport().GetVisibleRect().Size - new Vector2(0, _taken / WindowScale.Y);
        return new Vector2(Side(mouse.X, size.X), Side(mouse.Y, size.Y));

        static float Side(float position, float length) =>
            position < EdgeSize ? -1 : position >= length - EdgeSize ? 1 : 0;
    }

    private void Resize()
    {
        if (Frame is null)
        {
            return;
        }

        var screen = GetWindow().Size;
        var taken = Taken();
        // In the same screen, what is taken or given back is only at the bottom, so the rest of the map stays where it is.
        Frame.Resize(screen.X, screen.Y - taken, keepsTop: screen == _screen && taken != _taken);
        (_screen, _taken) = (screen, taken);
        Apply();
    }

    private void Apply()
    {
        // Undoes Godot's scaling, so that each pixel of the map takes Zoom pixels of the screen.
        var scale = new Vector2(Frame.Zoom, Frame.Zoom) / WindowScale;
        _map.Scale = scale;
        _map.Position = -new Vector2((float)Frame.Left, (float)Frame.Top) * scale;
    }
}
