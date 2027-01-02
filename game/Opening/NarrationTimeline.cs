using Fe4.Core.Data;
using Fe4.Game.Play;

namespace Fe4.Game.Opening;

/// <summary>Where a narration over the map of the continent is in each frame of the original. It does not know how it looks.</summary>
public sealed class NarrationTimeline
{
    /// <summary>The order that takes the music away in 64 frames. It is not a sound.</summary>
    private const int FadeMusicSlowly = 0xE1;

    private readonly NarrationData _narration;
    private readonly WorldMapData _data;
    private readonly bool _isEnglish;
    private int _step;
    private int _pause;
    private bool _isAppearing;

    // When it started to go dark, and how bright it was then.
    private (int Tick, int Brightness)? _leaving;

    /// <summary>Throws an <see cref="InvalidDataException"/> if it asks for something that the data do not have, or that the game does not know.</summary>
    /// <param name="isEnglish">Whether the texts are in English. Those that have no translation stay in Japanese.</param>
    public NarrationTimeline(NarrationData narration, WorldMapData data, bool isEnglish)
    {
        (_narration, _data, _isEnglish, Map) = (narration, data, isEnglish, new WorldMapStage(data));
        Check();
    }

    public WorldMapStage Map { get; }

    /// <summary>The text of the box, or null before the first one and between one and the next.</summary>
    public NarrationText? Text { get; private set; }

    /// <summary>How many frames have passed.</summary>
    public int Ticks { get; private set; }

    /// <summary>Of the whole screen.</summary>
    public int Brightness { get; private set; }

    /// <summary>Whether it asks for a button. The arrow is seen.</summary>
    public bool IsWaiting => _leaving is null && Text is { IsWaiting: true };

    public bool IsArrowDark => Ticks % _data.Box.Next.Ticks < _data.Box.Next.DarkTicks;

    /// <summary>Whether a letter that is heard came in the last frame.</summary>
    public bool IsLetterHeard { get; private set; }

    /// <summary>Whether the music started to go away in the last frame.</summary>
    public bool HasFadedMusic { get; private set; }

    /// <summary>Whether it can be skipped. As in the original, also while the map appears.</summary>
    public bool CanSkip => _leaving is null;

    /// <summary>Whether the screen is black again.</summary>
    public bool IsOver => _leaving is not null && Brightness == 0;

    /// <summary>Its song, by its number in the original, or null if the music does not change.</summary>
    public int? Song => _narration.Steps.OfType<PlayMusic>().FirstOrDefault()?.Song;

    /// <summary>All that the texts say and ask for, in their language.</summary>
    public IEnumerable<DialogueCue> Cues => _narration.Steps.OfType<Narrate>().SelectMany(CuesOf);

    /// <summary>What each line of the box says when it is complete, in the order in which they come. Some can be empty.</summary>
    public IEnumerable<string> Lines
    {
        get
        {
            foreach (var narrate in _narration.Steps.OfType<Narrate>())
            {
                var line = "";
                foreach (var cue in CuesOf(narrate))
                {
                    if (cue is DialogueText text)
                    {
                        line += text.Text;
                    }
                    else if (cue is DialogueCommand { Action: DialogueAction.NewLine or DialogueAction.Scroll or DialogueAction.Clear })
                    {
                        yield return line;
                        line = "";
                    }
                    else if (cue is DialogueCommand command && LetterGaps.Of(command.Action) is { } gap)
                    {
                        line += gap;
                    }
                }

                yield return line;
            }
        }
    }

    /// <summary>Lets one frame of the original pass.</summary>
    public void Tick()
    {
        Ticks++;
        (IsLetterHeard, HasFadedMusic) = (false, false);
        if (_leaving is null)
        {
            Run();
        }

        Map.Tick(Ticks);
        ChangeBrightness();
    }

    /// <summary>The player goes on with the text, if there is one, or sees at once what is left of it until it waits. The original only does the first.</summary>
    public void Accept()
    {
        if (_leaving is null)
        {
            Text?.Accept();
        }
    }

    /// <summary>It gets dark from how it is now, as at the end.</summary>
    public void Skip()
    {
        if (CanSkip)
        {
            Leave();
        }
    }

    private void Leave() => _leaving = (Ticks, Brightness);

    private void ChangeBrightness()
    {
        if (_leaving is { } leaving)
        {
            Brightness = Math.Max(0, leaving.Brightness - (Ticks - leaving.Tick) / _data.View.FadeOutTicks);
        }
        else if (_isAppearing && Brightness < WorldMapData.Brightest && Ticks % _data.View.FadeInTicks == 0)
        {
            Brightness++;
        }
    }

    private void Run()
    {
        _pause = Math.Max(0, _pause - 1);
        if (Text is { IsOver: false } text)
        {
            text.Tick();
            IsLetterHeard = text.IsLetterHeard;
        }

        while (_leaving is null && !(_narration.Steps[_step] is WaitForScene && IsBusy))
        {
            var step = _narration.Steps[_step++];
            Do(step);
            if (step is WaitForScene or HighlightRegion)
            {
                // The next ones come in the next frame.
                break;
            }
        }
    }

    /// <summary>Whether something that the steps wait for goes on. The other changes are not waited for.</summary>
    private bool IsBusy => _pause > 0 || Map.IsMoving || Text is { IsOver: false };

    private void Do(EventStep step)
    {
        switch (step)
        {
            // Whoever shows this puts the song.
            case PlayMusic or WaitForScene:
                break;
            case PlaySound:
                HasFadedMusic = true;
                break;
            case Pause pause:
                _pause = pause.Frames - 1;
                break;
            case PlaceCamera place:
                Map.Place(place.X * NarrationData.MapPixels / NarrationData.MapTiles, place.Y * NarrationData.MapPixels / NarrationData.MapTiles);
                break;
            case FadeInWorldMap:
                _isAppearing = true;
                break;
            case FadeOutWorldMap:
                Leave();
                break;
            case ScrollWorldMap scroll:
                Map.Scroll(scroll.X, scroll.Y);
                break;
            case HighlightRegion highlight:
                Map.Light(highlight.Region);
                break;
            case Narrate narrate:
                Text = new NarrationText(CuesOf(narrate), _data.Box.LetterTicks, Map.Do);
                break;
            case ClearNarration:
                Text = null;
                Map.PutOut();
                break;
            default:
                throw new NotSupportedException($"A narration has {step.GetType().Name}, which the game does not know.");
        }
    }

    private DialogueCue[] CuesOf(Narrate narrate) => (_isEnglish ? narrate.Text.English : null) ?? narrate.Text.Japanese;

    private void Check()
    {
        var steps = _narration.Steps;
        Require(steps[^1] is FadeOutWorldMap, "does not end by going dark");
        Require(steps.OfType<PlaySound>().All(sound => sound.Sound == FadeMusicSlowly), "has an unknown sound");
        Require(steps.OfType<PlayMusic>().Count() <= 1, "changes its song");
        Require(steps.OfType<PlayMusic>().All(music => music == steps[0]), "starts its song late");
        Require(PortraitsAreLoaded(), "shows a portrait that it has not loaded");
        Require(
            steps.OfType<HighlightRegion>().Select(step => step.Region).Concat(Cues.OfType<HighlightCue>().Select(cue => cue.Region))
                .All(region => _data.Regions.Any(known => known.Region == region)),
            "lights up a region without a picture");
        Require(Cues.OfType<ShowMarker>().All(cue => _data.Markers.Any(marker => marker.Marker == cue.Marker)), "shows a marker without pictures");

        bool PortraitsAreLoaded()
        {
            var loaded = new HashSet<int>();
            return Cues.All(cue => cue is LoadMapPortrait load ? loaded.Add(load.Slot) || true : cue is not FadeInMapPortrait fade || loaded.Contains(fade.Slot));
        }

        static void Require(bool condition, string problem)
        {
            if (!condition)
            {
                throw new InvalidDataException($"The narration {problem}. Run the extractor again, as the README says.");
            }
        }
    }
}
