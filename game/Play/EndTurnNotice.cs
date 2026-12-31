using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Play;

/// <summary>Tells that the turn is about to end by itself, with a button to cancel that. It is where the messages are.</summary>
public partial class EndTurnNotice : GameWindow
{
    // As in the menu of the title, a button this soon after another is still hurrying what came before.
    private const double Hurry = 0.35;

    private const int TopDistance = 90;

    private readonly double _time;
    private double _passed;
    private double _sinceButton;

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private EndTurnNotice()
    {
    }

    /// <param name="time">How long it waits, in seconds.</param>
    /// <param name="cancel">What its button does, which is always an answer.</param>
    public EndTurnNotice(double time, Action cancel)
    {
        _time = time;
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

    /// <summary>Whether a button pressed now would be an answer. See <see cref="TakesButton"/>.</summary>
    public bool IsAnswered => _sinceButton >= Hurry;

    /// <summary>
    /// Whether a button that has just been pressed is an answer. It is not until the first pause, because whoever was hurrying what the
    /// last order did has not seen the notice.
    /// </summary>
    public bool TakesButton()
    {
        var isAnswer = IsAnswered;
        _sinceButton = 0;
        return isAnswer;
    }

    /// <summary>Whether it has waited enough, with the time that has just passed.</summary>
    public bool IsOver(double delta)
    {
        _sinceButton += delta;
        _passed += delta;
        return _passed >= _time;
    }
}
