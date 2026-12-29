using Fe4.Core.Data;
using Godot;

namespace Fe4.Game.Style;

/// <summary>
/// The end of the game of the original: it appears on black, and then its shadow moves away from the letters. It takes the whole screen,
/// but not the mouse, so whoever is behind still knows what the player does.
/// </summary>
public partial class GameOverScreen : PixelOrnament
{
    private const float TicksPerSecond = 60;

    // In frames of the original, from the beginning. The console has 15 levels of brightness, and it goes up one at a time.
    private const int FadeStart = 32;
    private const int LevelTime = 6;
    private const int Levels = 15;
    private const int ShadowStart = 132;

    private IReadOnlyList<ScreenPoint> _places = [];
    private double _time;

    public GameOverScreen()
        : base(Vector2I.Zero) => SetAnchorsPreset(LayoutPreset.FullRect);

    /// <summary>Whether it has already appeared. The shadow may still be moving.</summary>
    public bool IsSeen => Light >= 1;

    /// <summary>Where the shadow is now, from the letters.</summary>
    internal Vector2I Shadow => PlaceAt(Ticks);

    /// <summary>How much of it is seen now, from 0 to 1.</summary>
    internal float Light => Math.Clamp((Ticks - FadeStart) / LevelTime, 0, Levels) / (float)Levels;

    // What is lost by adding the frames must not take one away.
    private int Ticks => (int)(_time + 0.001);

    public override void _Process(double delta)
    {
        var (shadow, light) = (Shadow, Light);
        _time += delta * TicksPerSecond;
        if (shadow != Shadow || light != Light)
        {
            QueueRedraw();
        }
    }

    protected override IEnumerable<ImageTexture> Load(ScreenPictures pictures)
    {
        _places = pictures.GameOverShadow;
        return [pictures.TextureOf("game-over-shadow"), pictures.TextureOf("game-over-letters")];
    }

    protected override void DrawOn(PixelGrid grid)
    {
        var size = new Vector2(ScreenData.Width, ScreenData.Height);
        var place = ((grid.Size - size) / 2).Floor();
        DrawRect(new Rect2(Vector2.Zero, Size), Colors.Black);
        grid.Draw(this, Textures[0], new Rect2(Vector2.Zero, size), place + Shadow);
        grid.Draw(this, Textures[1], new Rect2(Vector2.Zero, size), place);
        // As the brightness of the console, which also darkens the shadow over the black.
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0, 0, 0, 1 - Light));
    }

    private Vector2I PlaceAt(int time)
    {
        if (time < ShadowStart || _places.Count == 0)
        {
            return Vector2I.Zero;
        }

        var place = _places[Math.Min(time - ShadowStart, _places.Count - 1)];
        return new Vector2I(place.X, place.Y);
    }
}
