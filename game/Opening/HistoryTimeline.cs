using Fe4.Core.Data;

namespace Fe4.Game.Opening;

/// <summary>Where the history of Jugdral is in each frame of the original. It does not know how it looks.</summary>
public sealed class HistoryTimeline(HistoryData data)
{
    // How long the original still shows it before it gets dark, by one level in each frame.
    private const int StillTicks = 13;

    private int _ticks;
    private int? _leaving;

    // Where the paper was when it was skipped.
    private int _moved;

    /// <summary>How far up the paper and the text have gone.</summary>
    public int Top => Math.Min(Moved / data.ScrollTicks, data.ScrollPixels);

    /// <summary>The same for the clouds. As in the original, they go back when it gets dark.</summary>
    public int Clouds => IsDarkening ? 0 : Moved / data.CloudTicks;

    /// <summary>Of the screen. It comes from black, and not from another screen with the same paper, as in the original.</summary>
    public int Brightness => IsDarkening
        ? Math.Max(0, ConsolePicture.Brightest - 1 - (_ticks - _leaving!.Value - StillTicks))
        : Math.Min(ConsolePicture.Brightest, _ticks);

    /// <summary>Whether it can be skipped, which the original does not let the player do before the paper moves.</summary>
    public bool CanSkip => _leaving is null && _ticks >= data.StartTicks;

    /// <summary>Whether all of it has gone up, so its song is ending.</summary>
    public bool IsAtEnd => _ticks >= data.StartTicks + ScrollTime;

    /// <summary>Whether the screen is black again.</summary>
    public bool IsOver => _leaving is { } start && _ticks >= start + StillTicks + ConsolePicture.Brightest;

    private int ScrollTime => data.ScrollTicks * (data.ScrollPixels + 1);

    private int Moved => _leaving is null ? MovedNow : _moved;

    private int MovedNow => Math.Clamp(_ticks - data.StartTicks, 0, ScrollTime);

    private bool IsDarkening => _leaving is { } start && _ticks >= start + StillTicks;

    /// <summary>Lets one frame pass.</summary>
    public void Tick()
    {
        _ticks++;
        if (_leaving is null && _ticks >= data.StartTicks + ScrollTime + data.HoldTicks)
        {
            Leave();
        }
    }

    /// <summary>Starts to leave, if it can be skipped. Returns whether it does.</summary>
    public bool Skip()
    {
        if (!CanSkip)
        {
            return false;
        }

        Leave();
        return true;
    }

    private void Leave() => (_moved, _leaving) = (MovedNow, _ticks);
}
