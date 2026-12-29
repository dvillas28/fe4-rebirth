using Fe4.Core.Data;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Opening;

/// <summary>The history of Jugdral, which goes up as a scroll. At its sides, the edges of the paper go on as black.</summary>
public partial class HistoryScreen : OpeningScreen
{
    private static readonly Vector2I PaperSize = new(ScreenData.Width, 1088);
    private static readonly Vector2I CloudSize = new(256, 256);

    private readonly HistoryData _data = null!;
    private readonly HistoryTimeline _timeline = null!;
    private HistoryPainter _painter = null!;

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private HistoryScreen()
    {
    }

    public HistoryScreen(HistoryData data) => (_data, _timeline) = (data, new HistoryTimeline(data));

    public override bool IsOver => _timeline.IsOver;

    public override bool CanSkip => _timeline.CanSkip;

    internal HistoryTimeline Timeline => _timeline;

    public override void Load(string folder) => _painter = new HistoryPainter(
        LoadPicture(folder, _data.Paper.Name, PaperSize),
        LoadPicture(folder, (_data.English ?? _data.Japanese).Picture, PaperSize),
        LoadPicture(folder, _data.Clouds, CloudSize));

    public override void Skip()
    {
        // At the end, the song goes on until the next one takes its place.
        var isAtEnd = _timeline.IsAtEnd;
        if (_timeline.Skip() && !isAtEnd)
        {
            this.Audio()?.Fade();
        }
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), Colors.Black);
        var grid = PixelGrid.Of(this, new Rect2(Vector2.Zero, Size));
        var lines = (int)(grid.Size.Y + 0.001f);
        // In a higher window, what has already gone up is still seen, and nothing is seen before its time. In a lower one, both ends are cut.
        var extra = lines - ScreenData.Height;
        var first = extra > 0 ? -extra : -extra / 2;
        var place = new Vector2(MathF.Floor((grid.Size.X - _painter.Width) / 2), 0);
        DrawPainted(
            grid, new Vector2I(_painter.Width, lines), place,
            pixels => _painter.Paint(pixels, first, _timeline.Top, _timeline.Clouds, _timeline.Brightness));
    }

    protected override void Begin() => this.Audio()?.History();

    protected override void Tick() => _timeline.Tick();
}
