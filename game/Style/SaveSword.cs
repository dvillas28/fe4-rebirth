using Godot;

namespace Fe4.Game.Style;

/// <summary>The sword of the original that points at the chosen one of the saved games. It takes the whole window, and nothing of the mouse.</summary>
public partial class SaveSword : PixelOrnament
{
    // In pixels of the original.
    private const int Width = 32;
    private const int Height = 16;

    // How much of it is over the frame.
    private const int Over = 8;

    private const float TicksPerSecond = 60;

    private readonly Func<Control?> _target = () => null;
    private IReadOnlyList<int> _ticks = [];
    private double _time;
    private int _picture;

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private SaveSword()
    {
    }

    /// <param name="target">Tells what it points at each time it is drawn. If it changes, call <see cref="CanvasItem.QueueRedraw"/>.</param>
    public SaveSword(Func<Control?> target)
        : base(Vector2I.Zero)
    {
        _target = target;
        SizeFlagsVertical = SizeFlags.Fill;
    }

    public override void _Process(double delta)
    {
        _time += delta * TicksPerSecond;
        if (_ticks.Count > 0 && PictureAt((int)_time, _ticks) is var picture && picture != _picture)
        {
            _picture = picture;
            QueueRedraw();
        }
    }

    /// <summary>Which of its pictures is seen, if each one lasts that much and then they start again.</summary>
    internal static int PictureAt(int time, IReadOnlyList<int> ticks)
    {
        var left = time % ticks.Sum();
        var picture = 0;
        while (left >= ticks[picture])
        {
            left -= ticks[picture++];
        }

        return picture;
    }

    protected override IEnumerable<ImageTexture> Load(ScreenPictures pictures)
    {
        _ticks = pictures.SwordTicks;
        return [pictures.TextureOf("save-sword")];
    }

    protected override void DrawOn(PixelGrid grid)
    {
        if (_target() is not { } target)
        {
            return;
        }

        var toPixels = grid.ToItem.AffineInverse() * GetGlobalTransform().AffineInverse();
        var place = toPixels * target.GetGlobalRect();
        grid.Draw(
            this,
            Textures[0],
            new Rect2(_picture * Width, 0, Width, Height),
            new Vector2(place.Position.X + Over - Width, place.GetCenter().Y - Height / 2f).Round());
    }
}
