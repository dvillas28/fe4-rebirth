using Fe4.Core.Data;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Play;

/// <summary>The HP of a fighter while it fights, in the color of its army.</summary>
public partial class HpWindow : GameWindow
{
    // In pixels of the original: how high the label with the name is, and what it leaves at each side. The gauge has the original's length.
    private const int NameHeight = 13;
    private const int NameLeft = 6;
    private const int NameRight = 14;
    private const int GaugeLength = 64;

    // Room for two digits at each side, so that the gauge stays in its place.
    private const int NumbersWidth = 62;

    private readonly Label _numbers = null!;
    private readonly Gauge _gauge = null!;
    private readonly MarginContainer _name = null!;
    private readonly int _maxHp;

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private HpWindow()
    {
    }

    public HpWindow(string name, int hp, int maxHp, int army)
    {
        SetFightLook(army);
        _maxHp = maxHp;
        Lines.AddThemeConstantOverride("separation", 0);
        var text = Text(name, WindowStyle.FightText);
        text.HorizontalAlignment = HorizontalAlignment.Center;
        text.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        _name = new MarginContainer();
        _name.AddChild(text);
        Lines.AddChild(_name);

        var line = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        line.AddThemeConstantOverride("separation", 6);
        _numbers = Text("", WindowStyle.FightText);
        _numbers.CustomMinimumSize = new Vector2(NumbersWidth, 0);
        _numbers.HorizontalAlignment = HorizontalAlignment.Center;
        _numbers.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        line.AddChild(_numbers);
        line.AddChild(_gauge = new Gauge(maxHp, GaugeLength));
        Lines.AddChild(line);
        Set(hp);
    }

    /// <param name="isFalling">Whether they are still going down, which the gauge tells with other colors.</param>
    public void Set(int hp, bool isFalling = false)
    {
        (_gauge.Value, _gauge.IsFalling) = (hp, isFalling);
        _numbers.SetGameText($"{hp}/{_maxHp}");
    }

    protected override void FitPixels(float pixel)
    {
        _name.CustomMinimumSize = new Vector2(0, NameHeight * pixel);
        _name.AddThemeConstantOverride("margin_left", (int)(NameLeft * pixel));
        _name.AddThemeConstantOverride("margin_right", (int)(NameRight * pixel));
    }
}

/// <summary>The experience that a unit gains.</summary>
public partial class ExperienceWindow : GameWindow
{
    /// <summary>What a level takes.</summary>
    public const int PerLevel = 100;

    private const int GaugeLength = 104;

    private readonly Gauge _gauge = null!;

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private ExperienceWindow()
    {
    }

    /// <param name="total">What it had towards the next level.</param>
    public ExperienceWindow(string name, int gained, int total)
    {
        SetLook(WindowLook.Experience);
        Lines.Alignment = BoxContainer.AlignmentMode.Center;
        var line = new HBoxContainer();
        line.AddThemeConstantOverride("separation", 14);
        foreach (var text in new[] { name, "EXP", $"+{gained}" })
        {
            line.AddChild(Text(text, WindowStyle.SmallText));
        }

        line.AddChild(_gauge = new Gauge(PerLevel, GaugeLength));
        Lines.AddChild(line);
        Set(total);
    }

    public int Total => _gauge.Value;

    public void Set(int total) => _gauge.Value = total;
}

/// <summary>What a unit gains with a level.</summary>
public partial class LevelWindow : GameWindow
{
    // Room for what a stat goes up, so that its value stays in place when that appears.
    private const int GainWidth = 28;
    private const int GainSeparation = 9;

    private readonly List<(Label Value, Label Gain, int NewValue, int Points)> _gains = [];

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private LevelWindow()
    {
    }

    /// <param name="rows">Each stat as it was and as it is now, with what it went up. It shows what it was until <see cref="ShowGain"/>.</param>
    public LevelWindow(string name, int level, IEnumerable<(string Name, int Before, int Value, int Gain)> rows)
    {
        SetLook(WindowLook.Level);
        CustomMinimumSize = new Vector2(360, 0);
        IsInMiddle = true;
        SetAnchorsPreset(LayoutPreset.Center);
        (GrowHorizontal, GrowVertical) = (GrowDirection.Both, GrowDirection.Both);
        Lines.AddChild(Text($"{name}  Lv {level}", WindowStyle.TitleText));
        foreach (var row in rows)
        {
            var stat = Text(row.Name, WindowStyle.SmallText);
            stat.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            var value = Text($"{row.Before}", WindowStyle.SmallText);
            var gain = Text("", WindowStyle.SmallText);
            gain.CustomMinimumSize = new Vector2(GainWidth, 0);
            var line = new HBoxContainer();
            line.AddThemeConstantOverride("separation", GainSeparation);
            foreach (var label in new[] { stat, value, gain })
            {
                line.AddChild(label);
            }

            Lines.AddChild(line);
            if (row.Gain > 0)
            {
                _gains.Add((value, gain, row.Value, row.Gain));
            }
        }
    }

    /// <summary>How many stats went up.</summary>
    public int Gains => _gains.Count;

    /// <summary>Shows what a stat went up.</summary>
    /// <param name="index">Among those that went up, from 0.</param>
    public void ShowGain(int index)
    {
        var (value, gain, newValue, points) = _gains[index];
        value.SetGameText($"{newValue}");
        gain.SetGameText($"+{points}");
        value.ThemeTypeVariation = gain.ThemeTypeVariation = WindowStyle.Gain;
    }
}

/// <summary>A short message, near the top of the screen.</summary>
public partial class MessageWindow : GameWindow
{
    private const int TopDistance = 90;

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private MessageWindow()
    {
    }

    /// <param name="side">See <see cref="WindowStyle.ThemeOf"/>.</param>
    public MessageWindow(string text, WindowLook look = WindowLook.Menu, Allegiance? side = null)
    {
        SetLook(look, side);
        var label = Text(text, WindowStyle.LargeText);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        CustomMinimumSize = new Vector2(280, 0);
        SetAnchorsPreset(LayoutPreset.CenterTop);
        GrowHorizontal = GrowDirection.Both;
        OffsetTop = OffsetBottom = TopDistance;
        Lines.Alignment = BoxContainer.AlignmentMode.Center;
        Lines.AddChild(label);
    }
}

/// <summary>Says whose turn it is, from side to side of the screen, with the emblem of the army.</summary>
public partial class PhaseWindow : GameWindow
{
    // Of the original's screen, where it starts 88 lines below the top.
    private const float Top = 88f / 224;

    private readonly int _army;
    private readonly HBoxContainer _line = new() { Alignment = BoxContainer.AlignmentMode.Center };

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private PhaseWindow()
    {
    }

    /// <param name="turn">Its number, or null if it does not begin with this phase.</param>
    public PhaseWindow(string phase, int? turn, int army, Allegiance side)
    {
        _army = army;
        SetLook(WindowLook.Phase, side);
        // It takes the middle of the screen, and the map goes on having the mouse.
        MouseFilter = Lines.MouseFilter = _line.MouseFilter = MouseFilterEnum.Ignore;
        Lines.Alignment = BoxContainer.AlignmentMode.Center;
        _line.AddThemeConstantOverride("separation", 28);
        var texts = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore };
        texts.AddThemeConstantOverride("separation", 0);
        if (turn is not null)
        {
            texts.AddChild(Text($"Turn {turn}", WindowStyle.LargeText));
        }

        texts.AddChild(Text(phase, WindowStyle.PhaseText));
        _line.AddChild(texts);
        Lines.AddChild(_line);
    }

    public override void _EnterTree()
    {
        base._EnterTree();
        if (this.Style() is { } style)
        {
            var emblem = new PixelPicture(style.EmblemOf(_army));
            _line.AddChild(emblem);
            _line.MoveChild(emblem, 0);
        }
    }

    protected override void FitPixels(float pixel)
    {
        var screen = GetViewportRect().Size;
        Size = new Vector2(screen.X, GetCombinedMinimumSize().Y);
        Position = new Vector2(0, screen.Y * Top);
    }
}
