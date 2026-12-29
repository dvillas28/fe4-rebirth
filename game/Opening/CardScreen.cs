using Fe4.Core.Data;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Opening;

/// <summary>The card with the name of a chapter. Its color fills the window, and the name goes in the middle.</summary>
public partial class CardScreen : OpeningScreen
{
    // The lines that come from the right start a little outside of the original's screen, which cuts them.
    private const int Margin = 16;

    private static readonly Vector2I TextureSize = new(256, 256);
    private static readonly Vector2I PaintedSize = new(ScreenData.Width + 2 * Margin, ScreenData.Height);

    private readonly CardData _data = null!;
    private readonly ChapterCard _chapter = null!;
    private readonly CardTimeline _timeline = null!;
    private CardPainter _painter = null!;
    private string? _song;

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private CardScreen()
    {
    }

    public CardScreen(CardData data, ChapterCard chapter) => (_data, _chapter, _timeline) = (data, chapter, new CardTimeline(data, chapter));

    public override bool IsOver => _timeline.IsOver;

    public override bool CanSkip => _timeline.CanSkip;

    internal CardTimeline Timeline => _timeline;

    public override void Load(string folder)
    {
        _song = GameAudio.SongOfCard(_chapter.Song);
        var part = _chapter.English ?? _chapter.Japanese;
        var name = LoadPicture(folder, part.Picture);
        if (part.X < 0 || part.Y < 0 || part.X + name.Width > ScreenData.Width || part.Y + name.Height > ScreenData.Height)
        {
            throw new InvalidDataException(
                $"The name of the chapter {_chapter.Chapter} is out of the screen in {folder}. Run the extractor again, as the README says.");
        }

        _painter = new CardPainter(name, part.X, part.Y, LoadPicture(folder, _data.Texture, TextureSize), _data.Lines);
    }

    /// <summary>The song goes on, because the beginning of the chapter has the same one.</summary>
    public override void Skip() => _timeline.Skip();

    public override void _Draw()
    {
        var (color, light) = (_data.Background, _timeline.Brightness);
        DrawRect(
            new Rect2(Vector2.Zero, Size),
            Color.Color8(ConsolePicture.Lit(color.Red, light), ConsolePicture.Lit(color.Green, light), ConsolePicture.Lit(color.Blue, light)));
        var grid = PixelGrid.Of(this, new Rect2(Vector2.Zero, Size));
        DrawPainted(
            grid, PaintedSize, ((grid.Size - PaintedSize) / 2).Floor(),
            pixels => _painter.Paint(pixels, PaintedSize.X, _timeline.Ticks, _timeline.TextureTop, _timeline.Shade, light));
    }

    protected override void Begin()
    {
        if (_song is not null)
        {
            this.Audio()?.Theme(_song);
        }
    }

    protected override void Tick() => _timeline.Tick();
}
