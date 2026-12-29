using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Play;

/// <summary>What to expect of an attack, before confirming it.</summary>
public partial class ForecastWindow : Control
{
    private const string Nothing = "--";

    // Enough for any name and any number, so that nothing moves when the weapon or the target changes. With more at the side, they
    // would cover a target in the middle of the screen.
    private const int SideWidth = 288;
    private const int NameWidth = 206;
    private const int WeaponWidth = 246;
    private const int WeaponHeight = 44;
    private const string WidestHp = "88 → 88";
    private const string WidestDamage = "88 ×2";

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
            new(attacker, forecast.Attacker, forecast.HpLeft(attacker)),
            new(defender, forecast.Defender, forecast.HpLeft(defender)),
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
            var window = new Panel { CustomMinimumSize = new Vector2(SideWidth, 0), SizeFlagsVertical = SizeFlags.ShrinkBegin };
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

            both.AddChild(window);
        }

        AddChild(both);
        // It stays there if the screen changes its size.
        both.SetAnchorsAndOffsetsPreset(
            isTargetOnLeft ? LayoutPreset.TopRight : LayoutPreset.TopLeft, LayoutPresetMode.Minsize, GameWindow.EdgeDistance);
        both.Position = both.Position with { Y = TopDistance };
    }

    private void ShowBar(Fighter[] fighters, bool showsOutcome, bool canChangeWeapon)
    {
        var window = new Panel();
        var line = new HBoxContainer();
        line.AddThemeConstantOverride("separation", 28);
        var columns = Rows(fighters[0], showsOutcome);
        var table = new GridContainer { Columns = columns.Count + 2, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        table.AddThemeConstantOverride("h_separation", 22);
        foreach (var title in new[] { "", "" }.Concat(columns.Select(column => column.Name)))
        {
            var label = Panel.Small(title);
            label.HorizontalAlignment = HorizontalAlignment.Right;
            table.AddChild(label);
        }

        foreach (var fighter in fighters)
        {
            var name = Panel.Name(fighter.Name, fighter.Unit.Army);
            name.CustomMinimumSize = new Vector2(NameWidth, 0);
            table.AddChild(name);
            var weapon = WeaponLine(fighter, fighter == fighters[0] && canChangeWeapon);
            weapon.CustomMinimumSize = new Vector2(WeaponWidth, WeaponHeight);
            table.AddChild(weapon);
            foreach (var (_, value, widest) in Rows(fighter, showsOutcome))
            {
                var label = Panel.Title(value);
                label.HorizontalAlignment = HorizontalAlignment.Right;
                label.CustomMinimumSize = LabelText.FontFor(widest).GetStringSize(widest, fontSize: WindowStyle.LargeText) with { Y = 0 };
                table.AddChild(label);
            }
        }

        line.AddChild(table);
        line.AddChild(Buttons(new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center }));
        window.Add(line);
        AddChild(window);
        window.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterBottom, LayoutPresetMode.Minsize, GameWindow.EdgeDistance);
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

    private HBoxContainer WeaponLine(Fighter fighter, bool canChange)
    {
        var name = Panel.Small(fighter.Forecast.Weapon is { } weapon ? Names.Of(weapon) : Nothing);
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        // As high with the arrows as without them.
        var line = new HBoxContainer { CustomMinimumSize = new Vector2(0, WeaponHeight) };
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
