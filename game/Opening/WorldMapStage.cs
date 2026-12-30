using Fe4.Core.Data;

namespace Fe4.Game.Opening;

/// <summary>What is on the map of the continent in each frame of a narration. It does not know how it looks.</summary>
/// <remarks>As in the original, what changes little by little does it in the frames that a counter for all of them says.</remarks>
public sealed class WorldMapStage(WorldMapData data)
{
    private readonly WorldMapMarkerTimes _times = data.MarkerTimes;
    private readonly StageMarker?[] _markers = new StageMarker?[NarrationData.MarkerSlots];
    private readonly StagePortrait?[] _portraits = new StagePortrait?[NarrationData.PortraitSlots];
    private readonly int[] _loaded = new int[NarrationData.PortraitSlots];
    private readonly int[] _shadow = new int[WorldMapData.MostOfChannel + 1];
    private (int X, int Y) _target;

    // How many frames ago the map was told to move.
    private int _moving;

    private int _lightStep;
    private int _lightWay;
    private int _shadowStep;

    // Whose shadow lights up or goes away, which is 1 or -1. It goes on even if the marker is hidden.
    private int _shadowWay;

    /// <summary>What part of the map is at the corner of the original's screen.</summary>
    public (int X, int Y) Camera { get; private set; }

    public bool IsMoving => Camera != _target;

    /// <summary>The region that is lit, or null.</summary>
    public MapRegion? Region { get; private set; }

    /// <summary>How much red the region takes from the map.</summary>
    public int RegionLevel { get; private set; }

    /// <summary>The shadow of a marker, or null if there is none or a region is lit instead. Only one of them can be seen.</summary>
    public WorldMapShadow? Shadow { get; private set; }

    /// <summary>What the shadow takes now from the map, for what it takes when it is fully lit.</summary>
    public IReadOnlyList<int> ShadowLevels => _shadow;

    /// <summary>From the ones behind to the ones in front.</summary>
    public IEnumerable<StageMarker> Markers => _markers.OfType<StageMarker>();

    /// <summary>The same. They are in front of the markers.</summary>
    public IEnumerable<StagePortrait> Portraits => _portraits.OfType<StagePortrait>();

    /// <summary>Which color the markers that shine have.</summary>
    public int MarkerColor { get; private set; }

    public void Place(int x, int y) => (Camera, _target) = ((x, y), (x, y));

    public void Scroll(int x, int y) => (_target, _moving) = ((x, y), 0);

    public void Light(MapRegion region) => (Region, Shadow, _lightStep, _lightWay, RegionLevel) = (region, null, 0, 1, data.Light.Levels[0]);

    /// <summary>Removes the region or the shadow at once.</summary>
    public void PutOut() => (Region, Shadow) = (null, null);

    public void Do(DialogueCue cue)
    {
        switch (cue)
        {
            case HighlightCue highlight:
                Light(highlight.Region);
                break;
            case EndHighlightCue:
                (_lightStep, _lightWay) = (data.Light.Levels.Length - 1, -1);
                break;
            case ShowMarker show:
                var marker = data.Markers.First(marker => marker.Marker == show.Marker);
                _markers[show.Slot] = new StageMarker(marker, show.X, show.Y);
                // It takes the place of the region even if it has no shadow.
                (Region, Shadow, _shadowStep, _shadowWay) = (null, marker.Shadow, 0, 0);
                Array.Clear(_shadow);
                break;
            case HideMarker hide:
                _markers[hide.Slot] = null;
                break;
            case LoadMapPortrait load:
                _loaded[load.Slot] = load.Id;
                break;
            case FadeInMapPortrait fade:
                _portraits[fade.Slot] = new StagePortrait(_loaded[fade.Slot], fade.X, fade.Y, data.PortraitFade);
                break;
            case FadeOutMapPortrait fade:
                _portraits[fade.Slot]?.Leave();
                break;
            default:
                throw new NotSupportedException($"A narration has {cue.GetType().Name}, which the game does not know.");
        }
    }

    /// <summary>Lets one frame of the original pass.</summary>
    /// <param name="counter">Of all the frames.</param>
    public void Tick(int counter)
    {
        Move();
        ChangeLight(counter);
        ChangeShadow(counter);
        ChangeMarkers(counter);
        for (var slot = 0; slot < _portraits.Length; slot++)
        {
            _portraits[slot]?.Tick(counter);
            if (_portraits[slot] is { IsGone: true })
            {
                _portraits[slot] = null;
            }
        }
    }

    private void Move()
    {
        // The original stops for a frame after the first step.
        if (_moving++ == 1)
        {
            return;
        }

        Camera = (Closer(Camera.X, _target.X), Closer(Camera.Y, _target.Y));

        int Closer(int from, int to) => from + Math.Clamp(to - from, -data.View.ScrollStep, data.View.ScrollStep);
    }

    private void ChangeLight(int counter)
    {
        if (Region is null)
        {
            return;
        }

        RegionLevel = data.Light.Levels[_lightStep];
        if (counter % data.Light.Ticks != 0)
        {
            return;
        }

        var step = _lightStep + _lightWay;
        if (step >= 0 && step < data.Light.Levels.Length)
        {
            _lightStep = step;
        }
        else if (_lightWay < 0)
        {
            Region = null;
        }
    }

    private void ChangeShadow(int counter)
    {
        if (_shadowWay == 0 || counter % (_shadowWay > 0 ? _times.ShadowInTicks : _times.ShadowOutTicks) != 0)
        {
            return;
        }

        // A step without changes, the equal ones, one that makes sure of the last colors, and one that only ends.
        if (_shadowStep > _times.ShadowSteps + 1)
        {
            (_shadowStep, _shadowWay) = (0, _shadowWay > 0 ? -1 : 0);
            return;
        }

        for (var full = 0; full < _shadow.Length; full++)
        {
            _shadow[full] = Approach(_shadow[full], _shadowWay > 0 ? full : 0);
        }

        _shadowStep++;
    }

    private void ChangeMarkers(int counter)
    {
        MarkerColor = counter / _times.ColorTicks % _times.Colors;
        foreach (var marker in Markers)
        {
            if (counter % _times.PieceTicks == 0 && marker.Grow() && Shadow is not null && Shadow == marker.Marker.Shadow)
            {
                (_shadowStep, _shadowWay) = (0, 1);
            }
        }
    }

    /// <summary>An equal share of what is left, without the fraction, as the original divides it.</summary>
    private int Approach(int level, int goal)
    {
        if (_shadowStep == 0 || _shadowStep == _times.ShadowSteps + 1)
        {
            return _shadowStep == 0 ? level : goal;
        }

        const int one = 256;
        var share = Math.Abs(goal - level) * one / (_times.ShadowSteps - _shadowStep + 1);
        return (level * one + (goal >= level ? share : -share)) >> 8;
    }
}

/// <summary>A marker on the map, whose pieces appear one by one.</summary>
/// <param name="x">Of its place in the original's screen, like <paramref name="y"/>.</param>
public sealed class StageMarker(WorldMapMarker marker, int x, int y)
{
    public WorldMapMarker Marker => marker;

    public int X => x;

    public int Y => y;

    /// <summary>How many of its pieces are seen.</summary>
    public int Seen { get; private set; }

    /// <summary>Shows one more piece. Returns whether it is the last one.</summary>
    internal bool Grow() => Seen < marker.Pieces.Length && ++Seen == marker.Pieces.Length;
}

/// <summary>A portrait over the map, which comes from almost white and goes away the same way.</summary>
/// <param name="x">Of its corner in the original's screen, like <paramref name="y"/>.</param>
public sealed class StagePortrait(int id, int x, int y, WorldMapPortraitFade fade)
{
    // How many steps it has taken to appear and to go away. The first ones go on even if it is already leaving.
    private int _seen;
    private int? _gone;

    public int Id => id;

    public int X => x;

    public int Y => y;

    /// <summary>The least that each of its channels has.</summary>
    public int Floor { get; private set; } = fade.Floors[0];

    public bool IsGone { get; private set; }

    internal void Leave() => _gone = 0;

    internal void Tick(int counter)
    {
        var last = fade.Floors.Length - 1;
        Floor = fade.Floors[Math.Min(_seen, last)];
        _seen += counter % fade.InTicks == 0 ? 1 : 0;
        if (_gone is not { } step)
        {
            return;
        }

        IsGone = step > last;
        Floor = Math.Max(Floor, fade.Floors[Math.Max(0, last - step)]);
        _gone += counter % fade.OutTicks == 0 ? 1 : 0;
    }
}
