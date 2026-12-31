namespace Fe4.Game.Map;

/// <summary>The part of a map that is on screen.</summary>
/// <remarks>
/// Distances on the map are in pixels of the original, and on the screen in real pixels. Each of the
/// first takes a whole number of the second, so that none looks wider than its neighbors.
/// </remarks>
public sealed class MapFrame
{
    public const int TileSize = 16;

    private const int OriginalHeight = 216;
    private const int FewestTilesHigh = 8;
    private const int FollowMargin = 3 * TileSize;

    // What the screen can show past each side of the map.
    private const int WidestBar = TileSize;

    private readonly int _mapWidth;
    private readonly int _mapHeight;
    private double _left;
    private double _top;
    private int _screenWidth;
    private int _screenHeight;

    // What was seen before losing the bottom, and what that left, to give it back if the player has not moved since.
    private (View Before, View After)? _lost;

    /// <summary>Starts at the middle of the map, about as close as the original.</summary>
    public MapFrame(int widthInTiles, int heightInTiles, int screenWidth, int screenHeight)
    {
        _mapWidth = widthInTiles * TileSize;
        _mapHeight = heightInTiles * TileSize;
        SetScreen(screenWidth, screenHeight);
        Zoom = Math.Clamp((int)Math.Round((double)screenHeight / OriginalHeight), MinZoom, MaxZoom);
        MoveTo((_mapWidth - Width) / 2, (_mapHeight - Height) / 2);
    }

    /// <summary>Screen pixels for each pixel of the map.</summary>
    public int Zoom { get; private set; }

    /// <summary>The farthest at which the map fills the screen, or leaves only a narrow bar at each side.</summary>
    public int MinZoom => Math.Max(
        DivideUp(_screenWidth, _mapWidth + 2 * WidestBar),
        DivideUp(_screenHeight, _mapHeight + 2 * WidestBar));

    public int MaxZoom => Math.Max(MinZoom, _screenHeight / (FewestTilesHigh * TileSize));

    public double Width => (double)_screenWidth / Zoom;

    public double Height => (double)_screenHeight / Zoom;

    /// <summary>The map's position at the left of the screen, on a whole screen pixel. Negative if there is a bar.</summary>
    public double Left => Math.Round(_left * Zoom) / Zoom;

    /// <summary>The map's position at the top of the screen, on a whole screen pixel. Negative if there is a bar.</summary>
    public double Top => Math.Round(_top * Zoom) / Zoom;

    /// <summary>What is in the middle of the screen, in pixels of the map.</summary>
    public (double X, double Y) Center => (_left + Width / 2, _top + Height / 2);

    /// <summary>Puts a point of the map in the middle of the screen, or as near as the edges of the map let it.</summary>
    public void CenterOn(double x, double y) => MoveTo(x - Width / 2, y - Height / 2);

    /// <summary>Keeps the same center after the window changes.</summary>
    /// <param name="keepsTop">Whether it keeps the same top instead, because only the bottom has changed.</param>
    public void Resize(int screenWidth, int screenHeight, bool keepsTop = false)
    {
        var before = new View(_left, _top, Zoom);
        var isLosing = keepsTop && screenHeight < _screenHeight;
        var (x, y) = Center;
        var top = _top;
        SetScreen(screenWidth, screenHeight);
        Zoom = Math.Clamp(Zoom, MinZoom, MaxZoom);
        CenterOn(x, y);
        if (keepsTop)
        {
            MoveTo(_left, top);
        }

        if (keepsTop && !isLosing && _lost is { } lost && lost.After == before)
        {
            Zoom = lost.Before.Zoom;
            MoveTo(lost.Before.Left, lost.Before.Top);
        }

        _lost = isLosing ? (before, new View(_left, _top, Zoom)) : null;
    }

    /// <summary>Moves by a distance on the map.</summary>
    public void Pan(double x, double y) => MoveTo(_left + x, _top + y);

    /// <summary>Changes the zoom without moving what is under a point of the screen.</summary>
    public void ZoomBy(int steps, double screenX, double screenY)
    {
        var x = _left + screenX / Zoom;
        var y = _top + screenY / Zoom;
        Zoom = Math.Clamp(Zoom + steps, MinZoom, MaxZoom);
        MoveTo(x - screenX / Zoom, y - screenY / Zoom);
    }

    /// <summary>Moves just enough to keep a tile away from the sides of the screen.</summary>
    /// <param name="x">The tile's left side, in pixels of the map.</param>
    /// <param name="y">The tile's top side, in pixels of the map.</param>
    public void Follow(double x, double y) => MoveTo(Follow(_left, Width, x), Follow(_top, Height, y));

    /// <summary>Whether a point of the screen is on the map, and not on a bar.</summary>
    public bool IsOnMap(double screenX, double screenY) =>
        Left + screenX / Zoom is var x && x >= 0 && x < _mapWidth
        && Top + screenY / Zoom is var y && y >= 0 && y < _mapHeight;

    /// <summary>The tile under a point of the screen, or the nearest one.</summary>
    public (int X, int Y) TileAt(double screenX, double screenY) => (
        TileAt(Left + screenX / Zoom, _mapWidth),
        TileAt(Top + screenY / Zoom, _mapHeight));

    /// <summary>Whether a tile is on the left half of the screen.</summary>
    public bool IsOnLeft(int tileX) => (tileX + 0.5) * TileSize < Left + Width / 2;

    /// <summary>The nearest tile that the screen shows whole.</summary>
    public (int X, int Y) NearestVisible(int tileX, int tileY) =>
        (NearestVisible(tileX, Left, Width), NearestVisible(tileY, Top, Height));

    private static double Follow(double start, double length, double tile)
    {
        var margin = Math.Clamp((length - TileSize) / 2, 0, FollowMargin);
        // On a small screen both limits are the same, except for rounding.
        return Math.Min(Math.Max(start, tile + TileSize + margin - length), tile - margin);
    }

    private static int TileAt(double position, int length) =>
        Math.Clamp((int)Math.Floor(position / TileSize), 0, length / TileSize - 1);

    private static int NearestVisible(int tile, double start, double length)
    {
        var first = (int)Math.Ceiling(start / TileSize);
        var last = (int)Math.Floor((start + length) / TileSize) - 1;
        return Math.Clamp(tile, first, Math.Max(first, last));
    }

    private static int DivideUp(int value, int divisor) => (value + divisor - 1) / divisor;

    private void SetScreen(int width, int height)
    {
        // A minimized window has no size.
        _screenWidth = Math.Max(width, 1);
        _screenHeight = Math.Max(height, 1);
    }

    private void MoveTo(double left, double top)
    {
        _left = Place(left, Width, _mapWidth);
        _top = Place(top, Height, _mapHeight);
    }

    /// <summary>Stops at the edges of the map. If the screen shows more than the map, the map goes in the middle.</summary>
    private static double Place(double start, double length, int mapLength) =>
        length > mapLength ? (mapLength - length) / 2 : Math.Clamp(start, 0, mapLength - length);

    private readonly record struct View(double Left, double Top, int Zoom);
}
