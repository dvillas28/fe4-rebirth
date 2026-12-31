using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Play;

/// <summary>What the mouse or a finger needs to leave a conversation or a whole event, or to read again what was said. They are at the top right.</summary>
public partial class SkipButtons : GameWindow
{
    /// <summary>How much of the right of the screen they take at most, with some room.</summary>
    public const int Room = 200;

    private readonly PixelPanel _event = null!;
    private readonly PixelPanel _conversation = null!;
    private readonly PixelPanel _log = null!;

    // They take the places of the first two while these are not there. Otherwise, whoever goes for the last one could find another instead.
    private readonly Control _eventGap = new() { MouseFilter = MouseFilterEnum.Ignore };
    private readonly Control _conversationGap = new() { MouseFilter = MouseFilterEnum.Ignore };

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private SkipButtons()
    {
    }

    /// <param name="switchLog">Opens what was said, or closes it.</param>
    public SkipButtons(Action skipConversation, Action skipEvent, Action switchLog)
    {
        SetLook(WindowLook.Buttons);
        // Only the buttons take the mouse from the map.
        MouseFilter = MouseFilterEnum.Ignore;
        Lines.MouseFilter = MouseFilterEnum.Ignore;
        Lines.AddThemeConstantOverride("separation", 10);
        Lines.AddChild(_event = StyledButton("Skip event", skipEvent));
        Lines.AddChild(_eventGap);
        Lines.AddChild(_conversation = StyledButton("Skip", skipConversation));
        Lines.AddChild(_conversationGap);
        Lines.AddChild(_log = StyledButton("Log", switchLog));
    }

    /// <param name="isTalking">Whether there is a conversation to skip.</param>
    /// <param name="hasLog">Whether the player wants to be able to read what was said.</param>
    /// <param name="isReading">Whether the player is reading it, when nothing can be skipped.</param>
    public void Refresh(bool isTalking, bool hasLog, bool isReading = false)
    {
        (_event.Visible, _conversation.Visible, _log.Visible) = (!isReading, isTalking && !isReading, hasLog);
        (_eventGap.Visible, _conversationGap.Visible) = (isReading, hasLog && !_conversation.Visible);
        (_eventGap.CustomMinimumSize, _conversationGap.CustomMinimumSize) = (_event.GetCombinedMinimumSize(), _conversation.GetCombinedMinimumSize());
        Place();
    }

    // The window of the game can change while the player reads, when nobody else refreshes this.
    public override void _Process(double delta) => Place();

    private void Place() => PlaceAt(new Vector2(GetViewportRect().Size.X, 24));
}
