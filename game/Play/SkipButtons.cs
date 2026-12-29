using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Play;

/// <summary>What the mouse or a finger needs to leave a conversation or a whole event. They are at the top right.</summary>
public partial class SkipButtons : GameWindow
{
    private readonly PixelPanel _conversation = null!;

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private SkipButtons()
    {
    }

    public SkipButtons(Action skipConversation, Action skipEvent)
    {
        SetLook(WindowLook.Buttons);
        // Only the buttons take the mouse from the map.
        MouseFilter = MouseFilterEnum.Ignore;
        Lines.MouseFilter = MouseFilterEnum.Ignore;
        Lines.AddThemeConstantOverride("separation", 10);
        Lines.AddChild(StyledButton("Skip event", skipEvent));
        Lines.AddChild(_conversation = StyledButton("Skip", skipConversation));
    }

    /// <param name="isTalking">Whether there is a conversation to skip.</param>
    public void Refresh(bool isTalking)
    {
        _conversation.Visible = isTalking;
        PlaceAt(new Vector2(GetViewportRect().Size.X, 24));
    }
}
