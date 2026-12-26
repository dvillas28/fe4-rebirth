using Fe4.Core.Data;

namespace Fe4.Game.Play;

/// <summary>A walk of a scene as it goes on: that of a sprite, or that of the camera.</summary>
/// <remarks>Time goes in the original's frames, of which there are 60 in a second.</remarks>
public sealed class SceneWalk
{
    public const int TileSize = 16;

    private readonly IReadOnlyList<WalkMove> _moves;
    private readonly Func<int, double> _pixelsPerTick;
    private double _speed;
    private int _next;
    private int _pause;
    private (int X, int Y) _step;
    private double _left;

    private SceneWalk(double x, double y, IReadOnlyList<WalkMove> moves, double speed, Func<int, double> pixelsPerTick) =>
        (X, Y, _moves, _speed, _pixelsPerTick) = (x, y, moves, speed, pixelsPerTick);

    /// <summary>In pixels of the map.</summary>
    public double X { get; private set; }

    public double Y { get; private set; }

    /// <summary>0 for left, 1 for right, 2 for up and 3 for down, as in the sprites.</summary>
    public int Facing { get; private set; } = 3;

    /// <summary>Whether it stays until <see cref="Resume"/>.</summary>
    public bool IsStopped { get; private set; }

    public bool IsOver { get; private set; }

    /// <summary>Whether nothing has to wait for it.</summary>
    public bool IsStill => IsStopped || IsOver;

    /// <summary>The walk of a sprite from the pixel of a tile. Each speed is twice as fast as the one before, and 4 is a pixel in each frame.</summary>
    public static SceneWalk OfSprite(int tileX, int tileY, IReadOnlyList<WalkMove> moves, int speed) =>
        new(tileX * TileSize, tileY * TileSize, moves, SpeedOfSprite(speed), SpeedOfSprite);

    /// <param name="speed">In pixels in each frame.</param>
    public static SceneWalk OfCamera(double x, double y, IReadOnlyList<WalkMove> moves, int speed) =>
        new(x, y, moves, speed, speed => speed);

    /// <summary>Returns the moves that go through some tiles, one after another.</summary>
    public static IReadOnlyList<WalkMove> Through(int fromX, int fromY, IEnumerable<(int X, int Y)> tiles)
    {
        var moves = new List<WalkMove>();
        foreach (var (x, y) in tiles)
        {
            moves.Add(new WalkMove(
                x < fromX ? WalkAction.Left : x > fromX ? WalkAction.Right : y < fromY ? WalkAction.Up : WalkAction.Down, 1));
            (fromX, fromY) = (x, y);
        }

        return moves;
    }

    public void Resume() => IsStopped = false;

    /// <summary>Goes at once to the end, or to where it has to stop next.</summary>
    public void Hurry()
    {
        while (!IsStill)
        {
            Tick();
        }
    }

    /// <summary>Lets one frame of the original pass.</summary>
    public void Tick()
    {
        var distance = _speed;
        while (!IsStill)
        {
            if (_pause > 0)
            {
                _pause--;
                return;
            }

            if (_left > 0)
            {
                var step = Math.Min(distance, _left);
                (X, Y) = (X + _step.X * step, Y + _step.Y * step);
                _left -= step;
                distance -= step;
                if (distance <= 0)
                {
                    // It is over as soon as it arrives.
                    IsOver = _left <= 0 && _next == _moves.Count;
                    return;
                }
            }
            else if (_next == _moves.Count)
            {
                IsOver = true;
            }
            else
            {
                // A new speed counts from the next tile, which is from now if it has not gone anywhere yet.
                var isWhole = distance == _speed;
                Begin(_moves[_next++]);
                distance = isWhole ? _speed : Math.Min(distance, _speed);
            }
        }
    }

    private static double SpeedOfSprite(int speed) => Math.Pow(2, speed - 4);

    private void Begin(WalkMove move)
    {
        switch (move.Action)
        {
            case WalkAction.Pause:
                _pause = move.Amount;
                break;
            case WalkAction.Stop:
                IsStopped = true;
                break;
            case WalkAction.ChangeSpeed:
                _speed = _pixelsPerTick(move.Amount);
                break;
            case WalkAction.FaceLeft or WalkAction.FaceRight or WalkAction.FaceUp or WalkAction.FaceDown:
                Facing = move.Action - WalkAction.FaceLeft;
                break;
            default:
                _step = move.Action switch
                {
                    WalkAction.Left => (-1, 0),
                    WalkAction.Right => (1, 0),
                    WalkAction.Up => (0, -1),
                    WalkAction.Down => (0, 1),
                    WalkAction.UpLeft => (-1, -1),
                    WalkAction.DownLeft => (-1, 1),
                    WalkAction.UpRight => (1, -1),
                    WalkAction.DownRight => (1, 1),
                    _ => throw new NotSupportedException($"A walk has {move.Action}, which the game does not know."),
                };
                _left = move.Amount * TileSize;
                Facing = _step.X < 0 ? 0 : _step.X > 0 ? 1 : _step.Y < 0 ? 2 : 3;
                break;
        }
    }
}
