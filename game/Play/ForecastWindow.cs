using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;
using Godot;

namespace Fe4.Game.Play;

/// <summary>What to expect of an attack, before confirming it.</summary>
public partial class ForecastWindow : Control
{
    private const string Nothing = "--";
    private const int SideWidth = 230;
    private const int TopDistance = 110;

    private readonly Action _attack;
    private readonly Action _back;
    private readonly Action<int> _changeWeapon;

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

    /// <param name="attacker">Where it would attack from.</param>
    /// <param name="canChangeWeapon">Whether to offer other weapons.</param>
    /// <param name="isTargetOnLeft">Whether the target is on the left half of the screen, which the windows leave free.</param>
    public void Show(
        BattleForecast forecast,
        BattleUnit attacker,
        BattleUnit defender,
        GameSettings settings,
        bool canChangeWeapon,
        bool isTargetOnLeft)
    {
        foreach (var child in GetChildren())
        {
            RemoveChild(child);
            child.QueueFree();
        }

        Fighter[] fighters =
        [
            new(attacker, forecast.Attacker, forecast.HpLeft(attacker), Allegiance.Own),
            new(defender, forecast.Defender, forecast.HpLeft(defender), Allegiance.Enemy),
        ];
        if (settings.ForecastPlace == ForecastPlace.Bottom)
        {
            ShowBar(fighters, settings.ShowsOutcome, canChangeWeapon);
        }
        else
        {
            ShowSides(fighters, settings.ShowsOutcome, canChangeWeapon, isTargetOnLeft);
        }
    }

    private void ShowSides(Fighter[] fighters, bool showsOutcome, bool canChangeWeapon, bool isTargetOnLeft)
    {
        var both = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        both.AddThemeConstantOverride("separation", 8);
        // As in the original, the target's is on the left.
        foreach (var fighter in fighters.Reverse())
        {
            var isAttacker = fighter == fighters[0];
            var window = new Panel(fighter.Side) { CustomMinimumSize = new Vector2(SideWidth, 0), SizeFlagsVertical = SizeFlags.ShrinkBegin };
            window.Add(window.Title(fighter.Name));
            if (!isAttacker)
            {
                window.Add(window.Small($"{Names.Of(fighter.Unit.Class)}  Lv {fighter.Unit.Level}"));
            }

            window.Add(WeaponLine(window, fighter, isAttacker && canChangeWeapon));
            foreach (var (name, value) in Rows(fighter, showsOutcome))
            {
                window.Add(window.Line(name, value));
            }

            if (isAttacker)
            {
                window.Add(Buttons(window, new HBoxContainer()));
            }

            both.AddChild(window);
        }

        AddChild(both);
        both.Size = both.GetCombinedMinimumSize();
        var screen = GetViewportRect().Size;
        both.Position = new Vector2(
            isTargetOnLeft ? screen.X - both.Size.X - GameWindow.EdgeDistance : GameWindow.EdgeDistance, TopDistance);
    }

    private void ShowBar(Fighter[] fighters, bool showsOutcome, bool canChangeWeapon)
    {
        var window = new Panel(null);
        var line = new HBoxContainer();
        line.AddThemeConstantOverride("separation", 28);
        var names = Rows(fighters[0], showsOutcome).Select(row => row.Name).ToArray();
        var table = new GridContainer { Columns = names.Length + 2 };
        table.AddThemeConstantOverride("h_separation", 24);
        foreach (var title in new[] { "", "" }.Concat(names))
        {
            var label = window.Small(title);
            label.HorizontalAlignment = HorizontalAlignment.Right;
            table.AddChild(label);
        }

        foreach (var fighter in fighters)
        {
            var name = window.Title(fighter.Name);
            name.AddThemeColorOverride("font_color", GameWindow.ColorOf(fighter.Side).Lightened(0.5f));
            table.AddChild(name);
            table.AddChild(WeaponLine(window, fighter, fighter == fighters[0] && canChangeWeapon));
            foreach (var (_, value) in Rows(fighter, showsOutcome))
            {
                var label = window.Title(value);
                label.HorizontalAlignment = HorizontalAlignment.Right;
                table.AddChild(label);
            }
        }

        line.AddChild(table);
        line.AddChild(Buttons(window, new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center }));
        window.Add(line);
        AddChild(window);
        window.Size = window.GetCombinedMinimumSize();
        var screen = GetViewportRect().Size;
        window.PlaceAt(new Vector2((screen.X - window.Size.X) / 2, screen.Y));
    }

    /// <summary>As in the original, a side that cannot strike has no might, but does have a chance to hit.</summary>
    private static List<(string Name, string Value)> Rows(Fighter fighter, bool showsOutcome)
    {
        var (unit, forecast) = (fighter.Unit, fighter.Forecast);
        var strikes = forecast.Attacks > 0;
        List<(string, string)> rows =
        [
            ("HP", showsOutcome ? $"{unit.Hp} → {fighter.HpLeft}" : $"{unit.Hp}"),
            ("Might", strikes ? $"{forecast.Might}" : Nothing),
            ("Defense", $"{forecast.Defense}"),
            ("Hit", $"{forecast.HitChance}"),
        ];
        if (showsOutcome)
        {
            var times = forecast.Attacks > 1 ? $" ×{forecast.Attacks}" : "";
            rows.Add(("Damage", strikes ? $"{forecast.Damage}{times}" : Nothing));
        }

        return rows;
    }

    private Control WeaponLine(Panel window, Fighter fighter, bool canChange)
    {
        var name = window.Small(fighter.Forecast.Weapon is { } weapon ? Names.Of(weapon) : Nothing);
        if (!canChange)
        {
            return name;
        }

        var line = new HBoxContainer();
        line.AddThemeConstantOverride("separation", 4);
        line.AddChild(window.Press("‹", () => _changeWeapon(-1)));
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        name.HorizontalAlignment = HorizontalAlignment.Center;
        line.AddChild(name);
        line.AddChild(window.Press("›", () => _changeWeapon(1)));
        return line;
    }

    private BoxContainer Buttons(Panel window, BoxContainer box)
    {
        box.AddThemeConstantOverride("separation", 8);
        box.AddChild(window.Press("Attack", _attack, isMain: true));
        box.AddChild(window.Press("Back", _back));
        return box;
    }

    private sealed record Fighter(BattleUnit Unit, FighterForecast Forecast, int HpLeft, Allegiance Side)
    {
        public string Name => Names.Of(Unit);
    }

    private sealed partial class Panel(Allegiance? side) : GameWindow(side)
    {
        private Panel()
            : this(null)
        {
        }

        public void Add(Control line) => Lines.AddChild(line);

        public Label Title(string text) => Text(text, LargeText);

        public Label Small(string text) => Text(text, color: Dim);

        public Control Line(string name, string value) => Pair(name, value);

        public Control Press(string text, Action pressed, bool isMain = false)
        {
            var button = Button(text, pressed, isMain ? Highlight : new Color(0.23f, 0.25f, 0.33f));
            button.SizeFlagsHorizontal = text.Length == 1 ? SizeFlags.Fill : SizeFlags.ExpandFill;
            return button;
        }
    }
}
