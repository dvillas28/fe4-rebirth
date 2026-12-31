using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Play;

/// <summary>What the mouse or a finger needs to leave a conversation or a whole event, or to read again what was said. They are at the top right.</summary>
public partial class SkipButtons : GameWindow
{
    private readonly PixelPanel _conversation = null!;
    private readonly PixelPanel _log = null!;

    // Takes the place of the one above while it is not there. Otherwise, whoever goes for the last one could find that one instead.
    private readonly Control _gap = new() { MouseFilter = MouseFilterEnum.Ignore };

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private SkipButtons()
    {
    }

    public SkipButtons(Action skipConversation, Action skipEvent, Action openLog)
    {
        SetLook(WindowLook.Buttons);
        // Only the buttons take the mouse from the map.
        MouseFilter = MouseFilterEnum.Ignore;
        Lines.MouseFilter = MouseFilterEnum.Ignore;
        Lines.AddThemeConstantOverride("separation", 10);
        Lines.AddChild(StyledButton("Skip event", skipEvent));
        Lines.AddChild(_conversation = StyledButton("Skip", skipConversation));
        Lines.AddChild(_gap);
        Lines.AddChild(_log = StyledButton("Log", openLog));
    }

    /// <param name="isTalking">Whether there is a conversation to skip.</param>
    /// <param name="hasLog">Whether the player wants to be able to read what was said.</param>
    public void Refresh(bool isTalking, bool hasLog)
    {
        (_conversation.Visible, _log.Visible, _gap.Visible) = (isTalking, hasLog, hasLog && !isTalking);
        _gap.CustomMinimumSize = _conversation.GetCombinedMinimumSize();
        PlaceAt(new Vector2(GetViewportRect().Size.X, 24));
    }
}
