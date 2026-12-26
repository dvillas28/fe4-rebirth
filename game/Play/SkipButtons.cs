using Godot;

namespace Fe4.Game.Play;

/// <summary>What the mouse or a finger needs to leave a conversation or a whole event. They are at the top right.</summary>
public partial class SkipButtons : GameWindow
{
    private readonly PanelContainer _conversation = null!;

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private SkipButtons()
    {
    }

    public SkipButtons(Action skipConversation, Action skipEvent)
    {
        AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        // Only the buttons take the mouse from the map.
        MouseFilter = MouseFilterEnum.Ignore;
        Lines.MouseFilter = MouseFilterEnum.Ignore;
        Lines.AddThemeConstantOverride("separation", 10);
        var color = new Color(0.16f, 0.19f, 0.3f, 0.94f);
        Lines.AddChild(TallButton("Skip event", skipEvent, color, out _));
        Lines.AddChild(_conversation = TallButton("Skip", skipConversation, color, out _));
    }

    /// <param name="isTalking">Whether there is a conversation to skip.</param>
    public void Refresh(bool isTalking)
    {
        _conversation.Visible = isTalking;
        PlaceAt(new Vector2(GetViewportRect().Size.X, 24));
    }
}
