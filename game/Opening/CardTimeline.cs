using Fe4.Core.Data;

namespace Fe4.Game.Opening;

/// <summary>Where the card of a chapter is in each frame of the original. It does not know how it looks.</summary>
public sealed class CardTimeline(CardData data, ChapterCard chapter)
{
    // When it was skipped, and how it was then.
    private (int Tick, int Brightness, int Shade)? _skipped;

    /// <summary>How many frames have passed.</summary>
    public int Ticks { get; private set; }

    /// <summary>How far up the texture has gone.</summary>
    public int TextureTop => Ticks / data.TextureTicks;

    /// <summary>Of the whole screen.</summary>
    public int Brightness => _skipped is { } skipped
        ? Math.Max(0, skipped.Brightness - (Ticks - skipped.Tick))
        : LevelOf(fade => fade.Brightness, whole: ConsolePicture.Brightest, black: 0);

    /// <summary>How much each channel of the letters loses.</summary>
    public int Shade => _skipped?.Shade ?? LevelOf(fade => fade.Shade, whole: 0, black: ConsolePicture.Most);

    /// <summary>Whether it can be skipped. The original does not let the player do it.</summary>
    public bool CanSkip => _skipped is null && !IsOver;

    /// <summary>Whether the screen is black again.</summary>
    public bool IsOver => _skipped is { } skipped ? Ticks >= skipped.Tick + skipped.Brightness : Ticks >= FadeOut + data.FadeOut.Brightness.Length;

    private int FadeOut => data.FadeIn.Brightness.Length + chapter.HoldTicks;

    /// <summary>Lets one frame pass.</summary>
    public void Tick() => Ticks++;

    /// <summary>It gets dark from how it is now, by one level in each frame, as the history does.</summary>
    public void Skip()
    {
        if (CanSkip)
        {
            _skipped = (Ticks, Brightness, Shade);
        }
    }

    /// <param name="whole">While the card stays.</param>
    /// <param name="black">With nothing on the screen.</param>
    private int LevelOf(Func<CardFade, int[]> levels, int whole, int black) =>
        IsOver ? black
        : Ticks < data.FadeIn.Brightness.Length ? levels(data.FadeIn)[Ticks]
        : Ticks < FadeOut ? whole
        : levels(data.FadeOut)[Ticks - FadeOut];
}
