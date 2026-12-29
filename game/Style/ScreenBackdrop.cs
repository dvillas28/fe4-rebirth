using Fe4.Core.Data;
using Godot;

namespace Fe4.Game.Style;

/// <summary>A full screen of the original behind what the game writes on it. It fills its place, on the pixels of the screen.</summary>
public partial class ScreenBackdrop : Control
{
    private readonly ScreenPictures _pictures = null!;
    private readonly Screen _screen = null!;
    private readonly Func<PixelGrid, ScreenLayout> _arrange = _ => ScreenLayout.Whole;

    // Only C# has it. See _ExitTree.
    private ImageTexture? _texture;
    private Vector2I _size;
    private ScreenLayout? _layout;

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private ScreenBackdrop()
    {
    }

    /// <param name="arrange">
    /// Says how to fill the place, each time it is drawn. It can look at where the controls are, because by then they are in their place,
    /// but if they move without this one changing its size, call <see cref="CanvasItem.QueueRedraw"/>.
    /// </param>
    public ScreenBackdrop(ScreenPictures pictures, Screen screen, Func<PixelGrid, ScreenLayout> arrange)
    {
        (_pictures, _screen, _arrange) = (pictures, screen, arrange);
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Nearest;
        SetNotifyTransform(true);
    }

    public override void _EnterTree() => GetViewport().SizeChanged += QueueRedraw;

    public override void _ExitTree()
    {
        GetViewport().SizeChanged -= QueueRedraw;
        // As in HealGlow, so that the collector of C# does not free it in another thread.
        _texture?.Dispose();
        (_texture, _layout) = (null, null);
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
        // What is left of a pixel at the edges stays black, as the edge of the original's frames.
        DrawRect(new Rect2(Vector2.Zero, Size), Colors.Black);
        var grid = PixelGrid.Of(this, new Rect2(Vector2.Zero, Size));
        var size = (Vector2I)(grid.Size + new Vector2(0.001f, 0.001f)).Floor();
        if (size.X <= 0 || size.Y <= 0)
        {
            return;
        }

        var layout = _arrange(grid);
        if (_texture is null || size != _size || !layout.IsSameAs(_layout))
        {
            using var image = _pictures.Compose(_screen, size, layout);
            if (_texture is null)
            {
                _texture = ImageTexture.CreateFromImage(image);
            }
            else
            {
                _texture.SetImage(image);
            }

            (_size, _layout) = (size, layout);
        }

        grid.Draw(this, _texture, new Rect2(Vector2.Zero, size));
    }
}
