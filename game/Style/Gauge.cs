using Godot;

namespace Fe4.Game.Style;

/// <summary>A bar of the original, for the HP and the experience.</summary>
public partial class Gauge : Control
{
    // In pixels of the pictures: each end, and the part of it that never fills.
    private const int End = 8;
    private const int Edge = 2;

    private readonly int _max;
    private int _value;
    private bool _isFalling;

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private Gauge()
        : this(1, 0)
    {
    }

    /// <param name="length">The least it can take, in pixels of the original.</param>
    public Gauge(int max, int length)
    {
        _max = max;
        CustomMinimumSize = new Vector2(length, End) * PixelGrid.PixelSize;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Nearest;
        SetNotifyTransform(true);
    }

    public int Value
    {
        get => _value;
        set
        {
            _value = value;
            QueueRedraw();
        }
    }

    /// <summary>Whether it has the colors of what goes down.</summary>
    public bool IsFalling
    {
        get => _isFalling;
        set
        {
            _isFalling = value;
            QueueRedraw();
        }
    }

    /// <summary>How much of it is full. Something is always seen of the last point, and of the first one that is missing.</summary>
    internal static int FilledOf(int value, int max, int length) =>
        value <= 0 ? 0 : value >= max ? length : Math.Clamp(Mathf.RoundToInt((float)length * value / max), 1, length - 1);

    public override void _Notification(int what)
    {
        // The pictures go on the screen's pixels, and it is on other ones.
        if (what == NotificationTransformChanged)
        {
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        if (this.Style() is not { } style)
        {
            return;
        }

        var grid = PixelGrid.Of(this, new Rect2(Vector2.Zero, Size));
        var length = Mathf.FloorToInt(grid.Size.X);
        var top = Mathf.Floor((grid.Size.Y - End) / 2);
        DrawPart(_isFalling ? style.EmptyFallingGauge : style.EmptyGauge, length);
        if (_value > 0)
        {
            DrawPart(_isFalling ? style.FullFallingGauge : style.FullGauge, _value < _max ? Edge + FilledOf(_value, _max, length - 2 * Edge) : length);
        }

        // Its two ends, and the middle as many times as it takes.
        void DrawPart(Texture2D picture, int until)
        {
            for (var x = 0; x < until;)
            {
                var isEnd = x >= length - End;
                var from = x == 0 ? 0 : isEnd ? 2 * End + x - (length - End) : End;
                var width = Math.Min(x == 0 ? End : isEnd ? length - x : Math.Min(End, length - End - x), until - x);
                grid.Draw(this, picture, new Rect2(from, 0, width, End), new Vector2(x, top));
                x += width;
            }
        }
    }
}
