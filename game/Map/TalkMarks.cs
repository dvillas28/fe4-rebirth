using Fe4.Core.Battle;
using Fe4.Core.Rules;
using Godot;

namespace Fe4.Game.Map;

/// <summary>PROTOTYPE.</summary>
public partial class TalkMarks : Node2D
{
    public static string Style { get; set; } = "A";

    private static readonly string[] Balloon =
    [
        "..########..", ".#wwwwwwww#.", "#wwwwwwwwww#", "#wddwddwddw#", "#wddwddwddw#", "#wwwwwwwwww#", ".#wwwwwwww#.",
        "..#ww#####..", "..#w#.......", "..##........",
    ];

    // The one of the original's options.
    private static readonly string[] Lines =
    [
        "..####..", ".#wwww#.", "#wdddww#", "#wwwwww#", "#wdddww#", ".#wwww#.", "..##w#..", "....##..",
    ];

    private static readonly string[] Arrow =
    [
        "###########", "#wwwwwwwww#", ".#wwwwwww#.", "..#wwwww#..", "...#www#...", "....#w#....", ".....#.....",
    ];

    private MapUnits _units = null!;
    private IReadOnlyList<PossibleTalk> _talks = [];
    private BattleState? _battle;
    private double _ticks;

    public bool IsShown { get; set; }

    public int? Focus { get; set; }

    public void Start(MapUnits units) => _units = units;

    public void ShowTalks(BattleState battle, IReadOnlyList<PossibleTalk> talks) => (_battle, _talks) = (battle, talks);

    public override void _Process(double delta)
    {
        Visible = IsShown;
        _ticks += delta;
        if (IsShown)
        {
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        if (_battle is null)
        {
            return;
        }

        var near = _talks.Where(talk => talk.TalkerId == Focus || talk.ListenerId == Focus).ToArray();
        foreach (var id in _talks.Select(talk => talk.TalkerId).Distinct())
        {
            var isLit = near.Any(talk => talk.TalkerId == id);
            var color = isLit ? new Color("ffd84a") : Colors.White;
            var (corner, isTall) = PlaceOf(id);
            if (Style == "C")
            {
                Ring(corner, color);
            }
            else
            {
                Picture(Style == "A" ? Balloon : Lines, corner + new Vector2(isTall ? 9 : 9, isTall ? -18 : -12), color);
            }
        }

        foreach (var id in near.Where(talk => talk.TalkerId == Focus || near.All(other => other.TalkerId != talk.ListenerId)).Select(talk => talk.ListenerId).Distinct())
        {
            var (corner, isTall) = PlaceOf(id);
            if (Style == "C")
            {
                Ring(corner, new Color("ffd84a"));
            }

            var bob = (int)(_ticks * 3) % 2;
            Picture(Arrow, corner + new Vector2(2.5f, (isTall ? -18 : -13) - bob), new Color("ffd84a"));
        }
    }

    private (Vector2 Corner, bool IsTall) PlaceOf(int id)
    {
        if (_units.Has(id))
        {
            return (_units.Of(id).Position, _units.Of(id).IsTall);
        }

        var unit = _battle!.Unit(id);
        var castle = _battle.Locations.First(place => place.Id == unit.InsideCastle);
        return (new Vector2(castle.X, castle.Y) * MapFrame.TileSize, false);
    }

    private void Ring(Vector2 corner, Color color)
    {
        DrawArc(corner + new Vector2(8, 8), 10, 0, Mathf.Tau, 32, new Color(0.05f, 0.05f, 0.12f), 3.5f);
        DrawArc(corner + new Vector2(8, 8), 10, 0, Mathf.Tau, 32, color, 1.8f);
    }

    private void Picture(string[] rows, Vector2 place, Color color)
    {
        place = place.Round();
        for (var y = 0; y < rows.Length; y++)
        {
            for (var x = 0; x < rows[y].Length; x++)
            {
                if (rows[y][x] is not '.' and var dot)
                {
                    DrawRect(new Rect2(place + new Vector2(x, y), Vector2.One), dot == 'w' ? color : new Color("101830"));
                }
            }
        }
    }
}
