using Godot;

namespace Fe4.Game.Style;

/// <summary>A box whose style can have pictures of the original. See <see cref="PixelGrid"/>.</summary>
public partial class PixelPanel : PanelContainer
{
    public PixelPanel() => SetNotifyTransform(true);

    public override void _EnterTree() => GetViewport().SizeChanged += QueueRedraw;

    public override void _ExitTree() => GetViewport().SizeChanged -= QueueRedraw;

    public override void _Notification(int what)
    {
        // The pictures go on the screen's pixels, and it is on other ones.
        if (what == NotificationTransformChanged)
        {
            QueueRedraw();
        }
    }
}
