using Fe4.Core.Battle;
using Fe4.Core.Data;
using Godot;

namespace Fe4.Game.Play;

/// <summary>The HP of a fighter while it fights.</summary>
public partial class HpWindow : GameWindow
{
    private readonly Label _numbers = null!;
    private readonly ProgressBar _bar = null!;

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private HpWindow()
    {
    }

    public HpWindow(string name, int hp, int maxHp, Allegiance side)
        : base(side)
    {
        CustomMinimumSize = new Vector2(210, 0);
        var line = new HBoxContainer();
        var text = Text(name);
        text.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        line.AddChild(text);
        line.AddChild(_numbers = Text(""));
        Lines.AddChild(line);
        Lines.AddChild(_bar = Bar(maxHp, new Color(0.37f, 0.82f, 0.44f)));
        Set(hp);
    }

    public void Set(int hp)
    {
        _bar.Value = hp;
        _numbers.Text = $"{hp}/{(int)_bar.MaxValue}";
    }

    public static ProgressBar Bar(double max, Color color)
    {
        var bar = new ProgressBar { MaxValue = max, ShowPercentage = false, CustomMinimumSize = new Vector2(0, 8) };
        bar.AddThemeStyleboxOverride("background", new StyleBoxFlat { BgColor = new Color(0.23f, 0.25f, 0.33f) });
        bar.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = color });
        return bar;
    }
}

/// <summary>The experience that a unit gains.</summary>
public partial class ExperienceWindow : GameWindow
{
    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private ExperienceWindow()
    {
    }

    /// <param name="total">What it has now towards the next level.</param>
    public ExperienceWindow(string name, int gained, int total)
        : base(Allegiance.Own)
    {
        CustomMinimumSize = new Vector2(300, 0);
        Lines.AddChild(Pair($"{name}  EXP", $"+{gained}"));
        var bar = HpWindow.Bar(100, new Color(1, 0.89f, 0.48f));
        bar.Value = total;
        Lines.AddChild(bar);
    }
}

/// <summary>What a unit gains with a level.</summary>
public partial class LevelWindow : GameWindow
{
    private static readonly Color Gain = new(0.48f, 0.88f, 0.54f);

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private LevelWindow()
    {
    }

    /// <param name="rows">Each stat as it is now, with what it went up.</param>
    public LevelWindow(string name, int level, IEnumerable<(string Name, int Value, int Gain)> rows)
        : base(Allegiance.Own)
    {
        CustomMinimumSize = new Vector2(320, 0);
        Lines.AddChild(Text($"{name}  Lv {level}", LargeText));
        foreach (var row in rows)
        {
            Lines.AddChild(
                row.Gain > 0 ? Pair(row.Name, $"{row.Value}  +{row.Gain}", Gain) : Pair(row.Name, $"{row.Value}"));
        }
    }
}

/// <summary>A short message.</summary>
public partial class MessageWindow : GameWindow
{
    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private MessageWindow()
    {
    }

    public MessageWindow(string text, Allegiance? side = null)
        : base(side)
    {
        var label = Text(text, LargeText);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        CustomMinimumSize = new Vector2(280, 0);
        Lines.AddChild(label);
    }
}
