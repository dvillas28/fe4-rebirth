using Fe4.Core.Rules;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Play;

/// <summary>What a weapon gives the unit, compared with the one it has equipped.</summary>
public partial class WeaponWindow : GameWindow
{
    // Room for the arrow, which is wider and higher than the letters, so that a value stays in its place when there is none.
    private const int ArrowWidth = 22;
    private const int LineHeight = 38;

    public WeaponWindow() => SetLook(WindowLook.Menu);

    public void Show(WeaponNumbers weapon, WeaponNumbers equipped)
    {
        Clear();
        Lines.AddChild(Line("Might", weapon.Might, equipped.Might));
        Lines.AddChild(Line("Hit", weapon.Hit, equipped.Hit));
        Lines.AddChild(Line("Avoid", weapon.Avoid, equipped.Avoid));
    }

    private static HBoxContainer Line(string name, int value, int equipped)
    {
        var line = Pair(name, $"{value}", size: WindowStyle.SmallText);
        var arrow = Text(value > equipped ? "▲" : value < equipped ? "▼" : "", WindowStyle.SmallText);
        arrow.CustomMinimumSize = new Vector2(ArrowWidth, 0);
        arrow.HorizontalAlignment = HorizontalAlignment.Right;
        line.CustomMinimumSize = new Vector2(0, LineHeight);
        line.AddThemeConstantOverride("separation", 6);
        line.AddChild(arrow);
        return line;
    }
}
