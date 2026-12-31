using Godot;

namespace Fe4.Game.Map;

/// <summary>Puts a sign on each enemy that the player has marked. It goes with the enemy when it walks. It is over the cursor, whose
/// corner would cover it.</summary>
public partial class MarkedEnemies : Node2D
{
    // On the other side of the balloon of the talks, and below their arrow. A tall unit has its head in the tile above.
    private static readonly Vector2I SignPlace = new(-3, -4);
    private static readonly Vector2I TallHead = new(0, -6);

    private static readonly Color FillColor = new("ff7a1a");
    private static readonly Color EdgeColor = new("101830");
    private static readonly Color InkColor = Colors.White;

    // Drawn for this game. '#' is the edge, 'o' the sign and 'x' what it says.
    private static readonly string[] Sign =
    [
        "...###...",
        "..#ooo#..",
        ".#ooxoo#.",
        "#oooxooo#",
        "#oooxooo#",
        "#ooooooo#",
        ".#ooxoo#.",
        "..#ooo#..",
        "...###...",
    ];

    private MapUnits _units = null!;
    private Vector2I _mapSize;

    /// <summary>The numbers in the battle of those with a sign.</summary>
    public IReadOnlyCollection<int> UnitIds
    {
        get;
        set
        {
            field = value;
            // In this same frame, as the zone.
            Visible = value.Count > 0;
        }
    } = [];

    /// <param name="units">Those on the map, which the signs follow.</param>
    public void Start(MapUnits units, int width, int height) =>
        (_units, _mapSize) = (units, new Vector2I(width, height) * MapFrame.TileSize);

    /// <summary>Returns the place of the sign of a unit in pixels of the map, or null if the unit is not there.</summary>
    public Rect2I? SignOf(int unitId)
    {
        if (!UnitIds.Contains(unitId) || !_units.Has(unitId))
        {
            return null;
        }

        var unit = _units.Of(unitId);
        var corner = (Vector2I)unit.Position.Round() + (unit.IsTall ? TallHead : Vector2I.Zero) + SignPlace;
        var size = new Vector2I(Sign[0].Length, Sign.Length);
        return new Rect2I(corner.Clamp(Vector2I.Zero, _mapSize - size), size);
    }

    public override void _Process(double delta)
    {
        if (Visible)
        {
            // The units may be walking.
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        foreach (var id in UnitIds)
        {
            if (SignOf(id) is not { Position: var corner })
            {
                continue;
            }

            for (var y = 0; y < Sign.Length; y++)
            {
                for (var x = 0; x < Sign[y].Length; x++)
                {
                    if (Sign[y][x] is not '.' and var ink)
                    {
                        DrawRect(new Rect2(corner.X + x, corner.Y + y, 1, 1), ink == '#' ? EdgeColor : ink == 'x' ? InkColor : FillColor);
                    }
                }
            }
        }
    }
}
