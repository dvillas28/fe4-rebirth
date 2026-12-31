using Fe4.Core.Battle;
using Fe4.Core.Rules;
using Godot;

namespace Fe4.Game.Map;

/// <summary>
/// Marks who can start a conversation with a balloon. That of the unit in focus, or of those who can talk to it, is gold. An arrow
/// points at those to whom the one in focus can talk.
/// </summary>
public partial class TalkMarks : Node2D
{
    private const double ArrowMovesPerSecond = 3;

    // An action that shows nothing hides them only for a moment.
    private const float FadeSeconds = 0.12f;

    // From the corner of the tile. A tall unit has its head in the tile above.
    private static readonly Vector2I BalloonPlace = new(9, -12);
    private static readonly Vector2I ArrowPlace = new(3, -12);
    private static readonly Vector2I TallHead = new(0, -6);

    private static readonly Color PlainColor = Colors.White;
    private static readonly Color FocusColor = new("ffd84a");
    private static readonly Color EdgeColor = new("101830");

    // Drawn for this game: the original has nothing like it. '#' is the edge, and 'o' the rest.
    private static readonly string[] Balloon =
    [
        "..########..",
        ".#oooooooo#.",
        "#oooooooooo#",
        "#o##o##o##o#",
        "#o##o##o##o#",
        "#oooooooooo#",
        ".#oooooooo#.",
        "..#oo#####..",
        "..#o#.......",
        "..##........",
    ];

    private static readonly string[] Arrow =
    [
        "###########",
        "#ooooooooo#",
        ".#ooooooo#.",
        "..#ooooo#..",
        "...#ooo#...",
        "....#o#....",
        ".....#.....",
    ];

    private MapUnits _units = null!;
    private Vector2I _mapSize;
    private BattleState? _battle;
    private double _seconds;

    public TalkMarks()
    {
        Visible = false;
        Modulate = Colors.Transparent;
    }

    /// <summary>Whether they are on the map. They take a moment to come and to go.</summary>
    public bool IsShown { get; set; }

    /// <summary>The unit to which the player is paying attention, by its number in the battle.</summary>
    public int? Focus { get; set; }

    /// <summary>What they mark when they are shown.</summary>
    public IReadOnlyList<PossibleTalk> Talks { get; private set; } = [];

    /// <summary>
    /// Those with a balloon, and whether it is gold. The gold ones come last, to be in front: those inside a castle have all theirs
    /// in the same place.
    /// </summary>
    public IEnumerable<(int UnitId, bool IsGold)> Balloons => Talks
        .GroupBy(talk => talk.TalkerId)
        .Select(talks => (UnitId: talks.Key, IsGold: talks.Key == Focus || talks.Any(talk => talk.ListenerId == Focus)))
        .OrderBy(balloon => balloon.IsGold);

    /// <summary>Those with an arrow.</summary>
    public IEnumerable<int> Arrows => Talks.Where(talk => talk.TalkerId == Focus).Select(talk => talk.ListenerId);

    /// <param name="units">Those on the map, which the marks follow.</param>
    public void Start(MapUnits units, int width, int height) =>
        (_units, _mapSize) = (units, new Vector2I(width, height) * MapFrame.TileSize);

    /// <param name="battle">It tells the castle of those who are inside one.</param>
    public void ShowTalks(BattleState battle, IReadOnlyList<PossibleTalk> talks) => (_battle, Talks) = (battle, talks);

    /// <summary>Returns the place of the balloon of a unit in pixels of the map, or null if the unit is nowhere.</summary>
    public Rect2I? BalloonOf(int unitId) => PlaceOf(unitId, BalloonPlace, Balloon);

    /// <summary>Returns the place of the arrow of a unit in pixels of the map, or null if the unit is nowhere.</summary>
    public Rect2I? ArrowOf(int unitId) => PlaceOf(unitId, ArrowPlace, Arrow);

    /// <summary>Returns the places of all that is on the map now, in its pixels.</summary>
    public IReadOnlyList<Rect2I> Places => !Visible ? [] :
        [.. Balloons.Select(balloon => BalloonOf(balloon.UnitId)).Concat(Arrows.Select(ArrowOf)).OfType<Rect2I>()];

    public override void _Process(double delta)
    {
        var opacity = Mathf.MoveToward(Modulate.A, IsShown ? 1 : 0, (float)delta / FadeSeconds);
        if (opacity != Modulate.A)
        {
            Modulate = new Color(1, 1, 1, opacity);
        }

        Visible = opacity > 0;
        if (Visible)
        {
            _seconds += delta;
            // The units may be walking.
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        foreach (var (id, isGold) in Balloons)
        {
            DrawPicture(Balloon, BalloonOf(id), isGold ? FocusColor : PlainColor);
        }

        var rise = new Vector2I(0, (int)(_seconds * ArrowMovesPerSecond) % 2);
        foreach (var id in Arrows)
        {
            DrawPicture(Arrow, ArrowOf(id) is { } place ? new Rect2I(place.Position + rise, place.Size) : null, FocusColor);
        }
    }

    private Rect2I? PlaceOf(int unitId, Vector2I offset, string[] picture)
    {
        Vector2I corner;
        if (_units.Has(unitId))
        {
            var unit = _units.Of(unitId);
            corner = (Vector2I)unit.Position.Round() + (unit.IsTall ? TallHead : Vector2I.Zero);
        }
        else if (_battle?.UnitsInside.FirstOrDefault(unit => unit.Id == unitId)?.InsideCastle is { } inside)
        {
            var castle = _battle.Locations.First(place => place.Id == inside);
            corner = new Vector2I(castle.X, castle.Y) * MapFrame.TileSize;
        }
        else
        {
            // It has just left the map, and the marks are going too.
            return null;
        }

        // Past the edges of the map it would not be seen.
        var size = new Vector2I(picture[0].Length, picture.Length);
        return new Rect2I((corner + offset).Clamp(Vector2I.Zero, _mapSize - size), size);
    }

    private void DrawPicture(string[] picture, Rect2I? place, Color color)
    {
        if (place is not { Position: var corner })
        {
            return;
        }

        for (var y = 0; y < picture.Length; y++)
        {
            var row = picture[y];
            for (var (start, end) = (0, 0); start < row.Length; start = end)
            {
                while (end < row.Length && row[end] == row[start])
                {
                    end++;
                }

                if (row[start] != '.')
                {
                    DrawRect(new Rect2(corner.X + start, corner.Y + y, end - start, 1), row[start] == '#' ? EdgeColor : color);
                }
            }
        }
    }
}
