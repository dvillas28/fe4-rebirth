using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Play;

/// <summary>What the mouse or a finger needs to leave a conversation or a whole event, or to read again what was said. They are at the top right.</summary>
public partial class SkipButtons : GameWindow
{
    private readonly PixelPanel _conversation = null!;
    private readonly PixelPanel _log = null!;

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
        // The other one comes and goes, so it is the last one. Whoever goes for one of them should not find another.
        Lines.AddChild(_log = StyledButton("Log", openLog));
        Lines.AddChild(_conversation = StyledButton("Skip", skipConversation));
    }

    /// <param name="isTalking">Whether there is a conversation to skip.</param>
    /// <param name="hasLog">Whether the player wants to be able to read what was said.</param>
    public void Refresh(bool isTalking, bool hasLog)
    {
        _log.Visible = hasLog;
        _conversation.Visible = isTalking;
        PlaceAt(new Vector2(GetViewportRect().Size.X, 24));
    }
}
