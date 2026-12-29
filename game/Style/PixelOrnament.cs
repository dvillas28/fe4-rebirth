using Godot;

namespace Fe4.Game.Style;

/// <summary>Something small of the full screens, on the pixels of the screen. See <see cref="PixelGrid"/>.</summary>
/// <remarks>It keeps its pictures only while it is in the screens of the game, and lets go of them itself, as HealGlow.</remarks>
public partial class PixelOrnament : Control
{
    private readonly List<ImageTexture> _textures = [];
    private readonly Vector2I _size;

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    protected PixelOrnament()
        : this(Vector2I.Zero)
    {
    }

    /// <param name="size">In pixels of the original.</param>
    protected PixelOrnament(Vector2I size)
    {
        _size = size;
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Nearest;
        SetNotifyTransform(true);
    }

    /// <summary>What <see cref="Load"/> gave, or nothing outside of the screens of the game.</summary>
    protected IReadOnlyList<ImageTexture> Textures => _textures;

    public override void _EnterTree()
    {
        if (this.Style() is { } style)
        {
            _textures.AddRange(Load(style.Screens));
        }

        GetViewport().SizeChanged += Fit;
        Fit();
    }

    public override void _ExitTree()
    {
        GetViewport().SizeChanged -= Fit;
        foreach (var texture in _textures)
        {
            texture.Dispose();
        }

        _textures.Clear();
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
        if (_textures.Count > 0)
        {
            DrawOn(PixelGrid.Of(this, new Rect2(Vector2.Zero, Size), PixelScale));
        }
    }

    /// <summary>How many of the screen's pixels each of its own takes, or null for the same as in the rest of the interface.</summary>
    protected virtual int? PixelScale => null;

    /// <summary>What it needs to draw.</summary>
    protected virtual IEnumerable<ImageTexture> Load(ScreenPictures pictures) => [];

    protected virtual void DrawOn(PixelGrid grid)
    {
    }

    /// <summary>
    /// Takes the room it needs, because a pixel does not take the same with every size of the game's window. It does it by itself when that
    /// changes, but whoever measures it then may be told before.
    /// </summary>
    public void Fit()
    {
        CustomMinimumSize = (Vector2)_size * PixelGrid.UnitOf(this, PixelScale);
        QueueRedraw();
    }
}
