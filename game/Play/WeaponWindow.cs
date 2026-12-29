using Fe4.Core.Rules;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Play;

/// <summary>What a weapon gives the unit, compared with the one it has equipped.</summary>
public partial class WeaponWindow : GameWindow
{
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
        var arrow = value > equipped ? " ▲" : value < equipped ? " ▼" : "";
        return Pair(name, value + arrow, size: WindowStyle.SmallText);
    }
}
