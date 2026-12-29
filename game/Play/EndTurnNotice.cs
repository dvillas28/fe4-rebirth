using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Play;

/// <summary>Tells that the turn is about to end by itself, with a button to cancel that. It is where the messages are.</summary>
public partial class EndTurnNotice : GameWindow
{
    /// <summary>How long it waits, in seconds.</summary>
    public const double Time = 2;

    private const int TopDistance = 90;

    private double _passed;

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private EndTurnNotice()
    {
    }

    public EndTurnNotice(Action cancel)
    {
        SetLook(WindowLook.Menu);
        SetAnchorsPreset(LayoutPreset.CenterTop);
        GrowHorizontal = GrowDirection.Both;
        OffsetTop = OffsetBottom = TopDistance;
        var line = new HBoxContainer();
        line.AddThemeConstantOverride("separation", 24);
        line.AddChild(Text("Ending turn…", WindowStyle.LargeText));
        line.AddChild(StyledButton("Cancel", cancel));
        Lines.AddChild(line);
    }

    /// <summary>Whether it has waited enough, with the time that has just passed.</summary>
    public bool IsOver(double delta) => (_passed += delta) >= Time;
}
