using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;
using Fe4.Game.Map;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Play;

/// <summary>What to expect of an attack, before confirming it.</summary>
public partial class ForecastWindow : Control
{
    private const string Nothing = "--";

    // Enough for any name and any number, so that nothing moves when the weapon or the target changes. With more at the side, there
    // would be less room between them for those who fight.
    private const int SideWidth = 288;

    // With the letters of the original: the longest names of a weapon and of a unit, in their pixels, and what is around them in each place.
    private const int LongestWeapon = 83;
    private const int LongestName = 79;
    private const int AroundName = 32;
    private const int AroundWeaponAtSide = 134;
    private const int AroundWeaponBelow = 84;
    private const int NameWidth = 206;
    private const int WeaponWidth = 246;
    private const int WeaponHeight = 44;
    private const int OriginalWeaponHeight = 46;
    private const string WidestHp = "88 → 88";
    private const string WidestDamage = "88 ×2";

    private const int TopDistance = 110;
    private const int Separation = 8;

    // Those at the side go first where they always were, and then apart. Only if that covers someone do they go up or down.
    private static readonly Row[] SideRows = [Row.Usual, Row.Top, Row.Bottom];
    private static readonly Row[] BarRows = [Row.Bottom, Row.Top];

    private readonly Action _attack;
    private readonly Action _back;
    private readonly Action<int> _changeWeapon;

    // One with both sides at the bottom, or the target's and the attacker's.
    private Panel[] _windows = [];

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private ForecastWindow()
        : this(() => { }, () => { }, _ => { })
    {
    }

    /// <param name="changeWeapon">Called with 1 for the next one and -1 for the previous one.</param>
    public ForecastWindow(Action attack, Action back, Action<int> changeWeapon)
    {
        (_attack, _back, _changeWeapon) = (attack, back, changeWeapon);
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
    }

    internal enum Column
    {
        Left,
        Right,
        Apart,
    }

    internal enum Row
    {
        Usual,
        Top,
        Bottom,
    }

    /// <summary>Where the windows are, or null before the first time. A forecast that takes over from another starts with its place.</summary>
    public Spot? Place { get; set; }

    /// <summary>Changes what the windows say. They have no place until <see cref="PlaceAway"/>.</summary>
    /// <param name="attacker">Where it would attack from.</param>
    /// <param name="canChangeWeapon">Whether to offer other weapons.</param>
    public void Show(BattleForecast forecast, BattleUnit attacker, BattleUnit defender, GameSettings settings, bool canChangeWeapon)
    {
        foreach (var child in GetChildren())
        {
            RemoveChild(child);
            child.QueueFree();
        }

        Fighter[] fighters =
        [
            new(attacker, forecast.Attacker, forecast.HpLeft(attacker)),
            new(defender, forecast.Defender, forecast.HpLeft(defender)),
        ];
        // As in the original, the target's is on the left.
        _windows = settings.ForecastPlace == ForecastPlace.Bottom
            ? [BarOf(fighters, settings.ShowsOutcome, canChangeWeapon)]
            : [.. fighters.Reverse().Select(fighter => SideOf(fighter, fighter == fighters[0], settings.ShowsOutcome, canChangeWeapon))];
        foreach (var window in _windows)
        {
            AddChild(window);
        }
    }

    /// <summary>
    /// Puts the windows where they cover nobody, or as few as possible. They stay where they are if that is as good, and if not, they
    /// prefer the half of the screen without the target, as in the original.
    /// </summary>
    /// <param name="target">In the units of the window, as the others.</param>
    /// <param name="attacker">Where it is shown now.</param>
    /// <param name="others">Where it would be with other weapons, so that the windows do not move when changing to one.</param>
    public void PlaceAway(Rect2 target, Rect2 attacker, IReadOnlyList<Rect2> others)
    {
        var screen = this.Room();
        Column[] columns = target.GetCenter().X < screen.X / 2
            ? [Column.Right, Column.Left, Column.Apart]
            : [Column.Left, Column.Right, Column.Apart];
        IEnumerable<Spot> spots = _windows.Length == 1
            ? BarRows.Select(row => new Spot(Column.Apart, row))
            : SideRows.SelectMany(row => columns.Select(column => new Spot(column, row)));
        if (Place is { } place)
        {
            spots = spots.OrderBy(spot => spot != place);
        }

        // The first of those that cover the least.
        var best = spots.MinBy(spot =>
        {
            var windows = PlacesAt(spot, screen);
            return (CoveredBy(windows, [target, attacker]), CoveredBy(windows, others));
        });
        Place = best;
        foreach (var (window, rect) in _windows.Zip(PlacesAt(best, screen)))
        {
            window.PlaceAt(rect.Position);
        }

        static int CoveredBy(Rect2[] windows, IReadOnlyList<Rect2> bodies) =>
            bodies.Count(body => windows.Any(window => window.Intersects(body)));
    }

    private Rect2[] PlacesAt(Spot spot, Vector2 screen)
    {
        Vector2[] sizes = [.. _windows.Select(window => window.GetCombinedMinimumSize())];
        // The two have the same top, and only the highest one reaches the bottom.
        var top = spot.Row switch
        {
            Row.Usual => TopDistance,
            Row.Top => GameWindow.EdgeDistance,
            _ => screen.Y - GameWindow.EdgeDistance - sizes.Max(size => size.Y),
        };
        if (sizes is [var bar])
        {
            return [new(new Vector2((screen.X - bar.X) / 2, top), bar)];
        }

        var (left, right) = (GameWindow.EdgeDistance, screen.X - GameWindow.EdgeDistance - sizes[1].X);
        return
        [
            new(new Vector2(spot.Column == Column.Right ? right - Separation - sizes[0].X : left, top), sizes[0]),
            new(new Vector2(spot.Column == Column.Left ? left + sizes[0].X + Separation : right, top), sizes[1]),
        ];
    }

    private Panel SideOf(Fighter fighter, bool isAttacker, bool showsOutcome, bool canChangeWeapon)
    {
        var window = new Panel { CustomMinimumSize = new Vector2(WidthWith(SideWidth, AroundWeaponAtSide, LongestWeapon), 0) };
        window.Add(Panel.Name(fighter.Name, fighter.Unit.Army));
        if (!isAttacker)
        {
            window.Add(Panel.Small($"{Names.Of(fighter.Unit.Class)}  Lv {fighter.Unit.Level}", WindowStyle.FightText));
        }

        window.Add(WeaponLine(fighter, isAttacker && canChangeWeapon));
        foreach (var (name, value, _) in Rows(fighter, showsOutcome))
        {
            window.Add(Panel.Line(name, value));
        }

        if (isAttacker)
        {
            window.Add(Buttons(new HBoxContainer()));
        }

        return window;
    }

    private Panel BarOf(Fighter[] fighters, bool showsOutcome, bool canChangeWeapon)
    {
        var window = new Panel();
        var line = new HBoxContainer();
        // With larger letters it would not fit in the screen.
        var isClose = LabelText.Original?.IsLarger == true;
        line.AddThemeConstantOverride("separation", isClose ? 14 : 28);
        var columns = Rows(fighters[0], showsOutcome);
        var table = new GridContainer { Columns = columns.Count + 2, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        table.AddThemeConstantOverride("h_separation", isClose ? 11 : 22);
        foreach (var title in new[] { "", "" }.Concat(columns.Select(column => column.Name)))
        {
            var label = Panel.Small(title);
            label.HorizontalAlignment = HorizontalAlignment.Right;
            table.AddChild(label);
        }

        foreach (var fighter in fighters)
        {
            var name = Panel.Name(fighter.Name, fighter.Unit.Army);
            name.CustomMinimumSize = new Vector2(WidthWith(NameWidth, AroundName, LongestName), 0);
            table.AddChild(name);
            var weapon = WeaponLine(fighter, fighter == fighters[0] && canChangeWeapon);
            weapon.CustomMinimumSize = new Vector2(WidthWith(WeaponWidth, AroundWeaponBelow, LongestWeapon), WeaponHeightNow);
            table.AddChild(weapon);
            foreach (var (_, value, widest) in Rows(fighter, showsOutcome))
            {
                var label = Panel.Title(value);
                label.HorizontalAlignment = HorizontalAlignment.Right;
                label.CustomMinimumSize = new Vector2(LabelText.WidestOf(widest, WindowStyle.LargeText), 0);
                table.AddChild(label);
            }
        }

        line.AddChild(table);
        line.AddChild(Buttons(new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center }));
        window.Add(line);
        return window;
    }

    /// <summary>As in the original, a side that cannot strike has no might, but does have a chance to hit.</summary>
    /// <returns>Also the widest that each value can be.</returns>
    private static List<(string Name, string Value, string Widest)> Rows(Fighter fighter, bool showsOutcome)
    {
        var (unit, forecast) = (fighter.Unit, fighter.Forecast);
        var strikes = forecast.Attacks > 0;
        List<(string, string, string)> rows =
        [
            ("HP", showsOutcome ? $"{unit.Hp} → {fighter.HpLeft}" : $"{unit.Hp}", showsOutcome ? WidestHp : "88"),
            ("Might", strikes ? $"{forecast.Might}" : Nothing, "88"),
            ("Defense", $"{forecast.Defense}", "88"),
            ("Hit", $"{forecast.HitChance}", "888"),
        ];
        if (showsOutcome)
        {
            var times = forecast.Attacks > 1 ? $" ×{forecast.Attacks}" : "";
            rows.Add(("Damage", strikes ? $"{forecast.Damage}{times}" : Nothing, WidestDamage));
        }

        return rows;
    }

    private static int WeaponHeightNow => LabelText.Original is null ? WeaponHeight : OriginalWeaponHeight;

    private static float WidthWith(int own, int around, int longest) =>
        LabelText.Original is { } letters ? Math.Max(own, around * letters.Growth + longest * letters.Pixel) : own;

    private HBoxContainer WeaponLine(Fighter fighter, bool canChange)
    {
        var name = Panel.Small(fighter.Forecast.Weapon is { } weapon ? Names.Of(weapon) : Nothing);
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        // As high with the arrows as without them.
        var line = new HBoxContainer { CustomMinimumSize = new Vector2(0, WeaponHeightNow) };
        line.AddThemeConstantOverride("separation", 4);
        line.AddChild(name);
        if (canChange)
        {
            name.HorizontalAlignment = HorizontalAlignment.Center;
            var back = Panel.Arrow("‹", () => _changeWeapon(-1));
            line.AddChild(back);
            line.MoveChild(back, 0);
            line.AddChild(Panel.Arrow("›", () => _changeWeapon(1)));
        }

        return line;
    }

    private BoxContainer Buttons(BoxContainer box)
    {
        box.AddThemeConstantOverride("separation", 8);
        box.AddChild(Panel.Press("Attack", _attack, isMain: true));
        box.AddChild(Panel.Press("Back", _back));
        return box;
    }

    /// <summary>One of the places for the windows.</summary>
    public readonly record struct Spot
    {
        internal Spot(Column column, Row row) => (Column, Row) = (column, row);

        internal Column Column { get; }

        internal Row Row { get; }
    }

    private sealed record Fighter(BattleUnit Unit, FighterForecast Forecast, int HpLeft)
    {
        public string Name => Names.Of(Unit);
    }

    private sealed partial class Panel : GameWindow
    {
        public Panel() => SetLook(WindowLook.Menu);

        public void Add(Control line) => Lines.AddChild(line);

        public static Label Title(string text) => Text(text, WindowStyle.LargeText);

        public static Label Small(string text, int size = WindowStyle.SmallText) => Styled(text, size, WindowStyle.Dim);

        public static Control Line(string name, string value) => Pair(name, value, size: WindowStyle.SmallText);

        public static new Control Name(string text, int army) => ArmyName(text, army);

        public static Control Press(string text, Action pressed, bool isMain = false) => StyledButton(text, pressed, isMain);

        public static Control Arrow(string text, Action pressed)
        {
            var button = StyledButton(text, pressed);
            button.ThemeTypeVariation = WindowStyle.NarrowButton;
            button.SizeFlagsHorizontal = SizeFlags.Fill;
            return button;
        }
    }
}
