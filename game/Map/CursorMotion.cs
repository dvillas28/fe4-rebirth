namespace Fe4.Game.Map;

/// <summary>Moves the cursor from tile to tile with the original's timing.</summary>
/// <remarks>
/// A press moves one tile. Holding it moves on after a while, or at once with the fast button.
/// </remarks>
public sealed class CursorMotion(int widthInTiles, int heightInTiles)
{
    // Per second. The original moves 4 or 8 pixels in each of its 60 frames.
    private const double Speed = 4 * 60;
    private const double FastSpeed = 8 * 60;
    private const double RepeatDelay = 10.0 / 60;

    private int _directionX;
    private int _directionY;
    private bool _isNewPress;
    private double _heldTime;

    /// <summary>The tile where the cursor is, or where it is arriving.</summary>
    public (int X, int Y) Tile { get; private set; }

    /// <summary>The cursor's left side, in pixels of the map.</summary>
    public double X { get; private set; }

    /// <summary>The cursor's top side, in pixels of the map.</summary>
    public double Y { get; private set; }

    public bool IsMoving => X != TargetX || Y != TargetY;

    private double TargetX => Tile.X * MapFrame.TileSize;

    private double TargetY => Tile.Y * MapFrame.TileSize;

    /// <summary>Puts the cursor on a tile at once.</summary>
    public void Place(int x, int y)
    {
        Tile = (Math.Clamp(x, 0, widthInTiles - 1), Math.Clamp(y, 0, heightInTiles - 1));
        X = TargetX;
        Y = TargetY;
    }

    /// <param name="directionX">-1 for left, 1 for right, 0 for none.</param>
    /// <param name="directionY">-1 for up, 1 for down, 0 for none.</param>
    public void Advance(double seconds, int directionX, int directionY, bool isFast)
    {
        ReadPress(seconds, directionX, directionY);

        var distance = (isFast ? FastSpeed : Speed) * seconds;
        while (distance > 0)
        {
            if (!IsMoving && !StartStep(isFast))
            {
                return;
            }

            // Both axes of a diagonal move at full speed, as in the original.
            var step = Math.Min(distance, Math.Max(Math.Abs(TargetX - X), Math.Abs(TargetY - Y)));
            X = Approach(X, TargetX, step);
            Y = Approach(Y, TargetY, step);
            distance -= step;
        }
    }

    private void ReadPress(double seconds, int directionX, int directionY)
    {
        var isNew = (directionX != 0 && directionX != _directionX) || (directionY != 0 && directionY != _directionY);
        if (isNew)
        {
            _isNewPress = true;
            _heldTime = 0;
        }
        else
        {
            _heldTime += seconds;
        }

        _directionX = directionX;
        _directionY = directionY;
    }

    private bool StartStep(bool isFast)
    {
        if (!_isNewPress && !isFast && _heldTime < RepeatDelay)
        {
            return false;
        }

        _isNewPress = false;
        Tile = (
            Math.Clamp(Tile.X + _directionX, 0, widthInTiles - 1),
            Math.Clamp(Tile.Y + _directionY, 0, heightInTiles - 1));
        return IsMoving;
    }

    private static double Approach(double value, double target, double step) =>
        Math.Abs(target - value) <= step ? target : value + Math.Sign(target - value) * step;
}
