using Godot;

namespace Fe4.Game.Style;

/// <summary>A picture of the original, on the pixels of the screen. See <see cref="PixelGrid"/>.</summary>
public partial class PixelPicture : Control
{
    private readonly Texture2D _picture = null!;

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private PixelPicture()
    {
    }

    public PixelPicture(Texture2D picture)
    {
        _picture = picture;
        CustomMinimumSize = picture.GetSize() * PixelGrid.PixelSize;
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Nearest;
        SetNotifyTransform(true);
    }

    public override void _Notification(int what)
    {
        if (what == NotificationTransformChanged)
        {
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        var grid = PixelGrid.Of(this, new Rect2(Vector2.Zero, Size));
        var size = _picture.GetSize();
        grid.Draw(this, _picture, new Rect2(Vector2.Zero, size), ((grid.Size - size) / 2).Floor());
    }
}
