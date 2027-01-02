using System.Buffers.Binary;
using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Game.Menus;
using Godot;

namespace Fe4.Game;

/// <summary>One mixer for the lifetime of a set of screens. The buses belong to the user's settings.</summary>
public partial class GameAudio : Node
{
    /// <summary>The sound of each letter of a narration.</summary>
    internal const string NarrationText = "narration-text";

    private const string Required = """
        precombat chapter-intro cry-1 cry-2 cry-3 prologue allied victory verdane talk death abduction town-grannvale town-verdane game-over reinforcements arvis ending
        text narration-text map-cursor menu-cursor menu-switch confirm menu-open accept save-write cancel invalid unit-previous unit-next
        exp-start exp-tick stat-gain level-up obtained loss village-gold castle-taken transaction sortie walk march ride gallop flight
        hit ranged fatal no-damage dodge critical skill raid destroyed fire-launch fire-impact valflame-orb valflame-impact
        heal recover edain-event evans-event title title-intro-end title-name title-fade jugdral-history world-map
        """;

    // In seconds. Measured in the original's sound driver, whose volume changes in even steps, one in each of 60 frames.
    private const double FullFade = 32.0 / 60;
    private const double SlowFade = 64.0 / 60;

    // What is left of the music under a jingle or inside a castle, and under the scene that asks for it.
    private const float UnderJingle = 0.2f;
    private const float UnderScene = 0.48f;

    // In a fight, a strike has up to three sounds at once.
    private const int EffectVoices = 3;

    private readonly Dictionary<string, AudioStreamWav> _clips = [];
    private readonly AudioStreamPlayer _music = new() { Bus = "Music" };
    // It is also heard while the rest waits for the player to read what was said.
    private readonly AudioStreamPlayer _interface = new() { Bus = "Effects", ProcessMode = ProcessModeEnum.Always };
    private readonly AudioStreamPlayer _jingle = new() { Bus = "Effects" };
    private readonly AudioStreamPlayer _counter = new() { Bus = "Effects" };
    private readonly AudioStreamPlayer _letters = new() { Bus = "Effects" };
    private readonly AudioStreamPlayer[] _effects = [.. Enumerable.Range(0, EffectVoices).Select(_ => new AudioStreamPlayer { Bus = "Effects" })];
    // As in the original, two of those who walk are heard at once.
    private readonly List<AudioStreamPlayer> _steps = [];
    private readonly List<AudioStreamPlayer> _stepVoices = [];
    private Tween? _fade;
    private Tween? _count;
    private int _nextEffect;
    private string _folder = "";
    private string _phase = "prologue";
    private bool _isInCastle;

    // How loud the music is when nothing is over it.
    private float _full = 1;

    public GameAudio()
    {
        foreach (var voice in (AudioStreamPlayer[])[_music, _interface, _jingle, _counter, _letters, .. _effects])
        {
            AddChild(voice);
            // Godot pauses a voice that leaves the tree, and a stop that comes right after may be lost (godotengine/godot#125785).
            voice.TreeExiting += voice.Stop;
        }

        _jingle.Finished += Raise;
    }

    internal bool IsWalking => _steps.Count != 0;

    internal bool IsQuiet { get; private set; }

    /// <summary>Whether an effect that belongs to the map or to a jingle is heard.</summary>
    internal bool IsBusy => _jingle.Playing || _counter.Playing || IsWalking || _effects.Any(voice => voice.Playing);

    internal AudioStreamPlayer Music => _music;

    internal AudioStreamPlayer Jingles => _jingle;

    internal AudioStreamPlayer Counter => _counter;

    /// <summary>The voice of the menus.</summary>
    internal AudioStreamPlayer Menus => _interface;

    /// <summary>The voice of the letters of a conversation.</summary>
    internal AudioStreamPlayer Letters => _letters;

    /// <summary>What plays, or null if there is nothing or it is fading.</summary>
    internal string? Song { get; private set; }

    /// <summary>Tells the name of each sound that begins, but for the music, the steps and the letters.</summary>
    internal event Action<string>? Began;

    internal void Open(string folder)
    {
        _folder = Path.Combine(folder, "audio");
        foreach (var name in Required.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            var path = FileOf(name);
            CheckWave(path);
        }
    }

    // Validate the extractor's fixed PCM layout before accepting a game. Decode the samples only on demand.
    private static void CheckWave(string path)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Missing sound {path}. Run the extractor again.", path);
        }

        using var file = File.OpenRead(path);
        Span<byte> header = stackalloc byte[112];
        var count = file.ReadAtLeast(header, header.Length, throwOnEndOfStream: false);
        var loop = header[36..40].SequenceEqual("smpl"u8);
        var offset = loop ? 112 : 44;
        if (count < offset || !header[..4].SequenceEqual("RIFF"u8) || !header[8..16].SequenceEqual("WAVEfmt "u8)
            || BinaryPrimitives.ReadInt32LittleEndian(header[4..]) != file.Length - 8
            || BinaryPrimitives.ReadInt32LittleEndian(header[24..]) != 32000
            || !header[(offset - 8)..(offset - 4)].SequenceEqual("data"u8)
            || BinaryPrimitives.ReadInt32LittleEndian(header[(offset - 4)..]) != file.Length - offset
            || file.Length <= offset || file.Length % 4 != 0)
        {
            throw new InvalidDataException($"Damaged sound {path}. Run the extractor again.");
        }
    }

    private string FileOf(string name) => Path.Combine(_folder, name + ".wav");

    internal AudioStreamWav Clip(string name)
    {
        if (!_clips.TryGetValue(name, out var clip))
        {
            var path = FileOf(name);
            clip = AudioStreamWav.LoadFromFile(path) ?? throw new InvalidDataException($"Cannot play {path}. Run the extractor again.");
            var data = clip.Data;
            if (clip.LoopMode != AudioStreamWav.LoopModeEnum.Disabled)
            {
                // Godot 4.8 may decode through LoopEnd before wrapping to LoopBegin + 1.
                // Supply that frame without changing the period written by WaveWriter.
                clip.LoopEnd = data.Length / 4;
                Array.Resize(ref data, data.Length + 4);
                data.AsSpan(clip.LoopBegin * 4, 4).CopyTo(data.AsSpan(^4));
            }
            else
            {
                // Godot can discard the tail near a 512-frame mix boundary. Let it end in silence.
                Array.Resize(ref data, data.Length + 512 * 4);
            }

            clip.Data = data;
            _clips.Add(name, clip);
        }

        return clip;
    }

    public override void _ExitTree()
    {
        _fade?.Kill();
        _count?.Kill();
        foreach (var voice in GetChildren().OfType<AudioStreamPlayer>())
        {
            voice.Stream = null;
        }

        foreach (var clip in _clips.Values)
        {
            clip.Dispose();
        }

        _clips.Clear();
    }

    /// <summary>
    /// Waits until the mixer lets go of the voices that have stopped, which it does as it mixes. If the game closes before,
    /// Godot 4.8 never frees them. Godot 4.9 does (godotengine/godot#122742), and then this can go.
    /// </summary>
    internal static void WaitForMixer()
    {
        // It mixes every 11 ms with PulseAudio and every 93 ms without a device. One that does not answer must not keep the game open.
        var limit = Time.GetTicksMsec() + 500;
        // This waits for a mix under way, which may have missed the stop.
        var before = AudioServer.GetTimeSinceLastMix();
        // Godot mixes 512 frames at once. A device that asks for fewer may get what was left from before, so one time is not enough.
        for (var mixes = 0; mixes < 2 && Time.GetTicksMsec() < limit;)
        {
            OS.DelayMsec(1);
            var now = AudioServer.GetTimeSinceLastMix();
            mixes += now < before ? 1 : 0;
            before = now;
        }
    }

    /// <summary>The title opens, from the beginning of the game or after a battle. Its song starts again.</summary>
    internal void Title()
    {
        PrepareTitle();
        Theme("title");
    }

    /// <summary>The title is put together, with the song that the original already has when it does.</summary>
    /// <param name="start">Where the song starts, in seconds. It appears there little by little.</param>
    internal void TitleIntro(double start)
    {
        PrepareTitle();
        Theme("title-intro-end");
        _music.Seek((float)start);
        _music.VolumeLinear = 0;
        Level(1);
    }

    /// <summary>The song of the title ends, if a battle has not put another one.</summary>
    internal void LeaveTitle()
    {
        if (Song is "title" or "title-intro-end")
        {
            PrepareTitle();
        }
    }

    /// <summary>
    /// Gets a song or an effect ready, so that a file that is not usable any more is known before it has to play. Throws an <see cref="IOException"/>
    /// or <see cref="InvalidDataException"/> then.
    /// </summary>
    internal void Prepare(string name)
    {
        // Also if it is already there from another time, so that the same is said each time.
        CheckWave(FileOf(name));
        Clip(name);
    }

    /// <summary>What the song of the card of a chapter is called, or null if the music does not change. Throws an <see cref="InvalidDataException"/> if it is not known.</summary>
    /// <param name="song">Its number in the original.</param>
    internal static string? SongOfCard(int? song) => song switch
    {
        null => null,
        0x6B => "chapter-intro",
        _ => throw new InvalidDataException($"Unknown song {song} for the card of a chapter. Check the extracted opening."),
    };

    /// <summary>The same for the narration before a chapter.</summary>
    internal static string? SongOfNarration(int? song) => song switch
    {
        null => null,
        0x5E => "world-map",
        _ => throw new InvalidDataException($"Unknown song {song} for the narration of a chapter. Check the extracted narration."),
    };

    private void PrepareTitle()
    {
        StopEffects();
        _fade?.Kill();
        (_phase, _isInCastle, _full) = ("prologue", false, 1);
        _music.Stop();
        Song = null;
    }

    /// <summary>Cuts short all but the menus, and the music goes back to how it was before any jingle.</summary>
    internal void StopEffects()
    {
        _count?.Kill();
        Walk();
        foreach (var voice in (AudioStreamPlayer[])[_jingle, _counter, _letters, .. _effects])
        {
            voice.Stop();
        }

        Raise();
    }

    internal void Interface(string name) => Begin(_interface, name);

    internal void Play(string name)
    {
        Begin(_effects[_nextEffect], name);
        _nextEffect = (_nextEffect + 1) % _effects.Length;
    }

    /// <summary>Plays the sound of a letter of a conversation, which cuts short that of the one before.</summary>
    internal void Letter() => Start(_letters, "text");

    /// <summary>The same for the narrator, who has another one.</summary>
    internal void NarrationLetter() => Start(_letters, NarrationText);

    /// <summary>Plays a jingle over the music, which is lower until it ends.</summary>
    internal void Jingle(string name)
    {
        LowerForJingle();
        Begin(_jingle, name);
    }

    /// <summary>Lowers the music for a jingle that is about to begin.</summary>
    internal void LowerForJingle() => Lower(UnderJingle);

    /// <summary>Plays the counter of the experience for some time.</summary>
    internal void Count(double seconds)
    {
        _count?.Kill();
        _counter.VolumeLinear = 1;
        Begin(_counter, "exp-start");
        _count = CreateTween();
        // Finish within the time allotted to the counter, including for a single point.
        var release = Math.Min(seconds, 0.035);
        _count.TweenInterval(seconds - release);
        _count.TweenProperty(_counter, "volume_linear", 0.0, release);
        _count.TweenCallback(Callable.From(_counter.Stop));
    }

    /// <summary>Plays one tick of the HP that go up. It has a voice of its own, so that many of them do not cut short what heals.</summary>
    internal void Tick()
    {
        _count?.Kill();
        _counter.VolumeLinear = 1;
        Begin(_counter, "exp-tick");
    }

    /// <summary>Whether an effect of the map is still heard.</summary>
    internal bool IsHeard(string name) => _effects.Any(voice => voice.Playing && voice.Stream == Clip(name));

    private void Begin(AudioStreamPlayer voice, string name)
    {
        Start(voice, name);
        Began?.Invoke(name);
    }

    private void Start(AudioStreamPlayer voice, string name)
    {
        voice.Stream = Clip(name);
        voice.Play();
    }

    /// <summary>Makes heard only the steps of these, or of nobody.</summary>
    /// <param name="names">Two at most.</param>
    internal void Walk(params ReadOnlySpan<string> names)
    {
        // Match by gait, not by unit. When two gaits are identical, keep the first matching voice.
        var leaving = _steps.ToList();
        _steps.Clear();
        foreach (var name in names)
        {
            var clip = Clip(name);
            var voice = leaving.Find(player => player.Stream == clip);
            if (voice is not null)
            {
                leaving.Remove(voice);
            }
            else
            {
                // A previous gait may still be fading out. Reuse it only after the mixer has stopped it.
                voice = _stepVoices.Find(player => !player.Playing);
                if (voice is null)
                {
                    voice = new AudioStreamPlayer { Bus = "Effects" };
                    AddChild(voice);
                    voice.TreeExiting += voice.Stop;
                    _stepVoices.Add(voice);
                }

                voice.VolumeLinear = 1;
                Start(voice, name);
            }

            _steps.Add(voice);
        }

        foreach (var voice in leaving)
        {
            // A stop can land on the attack of the next footfall. Give the mixer time to reach silence.
            var release = CreateTween();
            release.TweenProperty(voice, "volume_linear", 0.0, 0.035);
            release.TweenInterval(0.025);
            release.TweenCallback(Callable.From(voice.Stop));
        }
    }

    /// <summary>Returns whether no enemy is left on the map, which changes the music of the player's phase.</summary>
    internal static bool IsWon(BattleState state) =>
        !state.Units.Any(unit => state.Armies[ChapterData.PlayerArmy].Relations[unit.Army] == Allegiance.Enemy);

    internal void Phase(BattleState state, int army)
    {
        _phase = state.Armies[ChapterData.PlayerArmy].Relations[army] switch
        {
            Allegiance.Enemy => "verdane",
            Allegiance.Allied => "allied",
            _ => IsWon(state) ? "victory" : "prologue",
        };
        Resume();
    }

    internal void Resume() => Theme(_phase);

    /// <summary>The player sees who is inside the castle. Whatever plays goes on, but lower.</summary>
    internal void Courtyard()
    {
        _isInCastle = true;
        Fill(UnderJingle);
    }

    /// <summary>The player is in the town of a castle, which has its own song.</summary>
    /// <param name="song">Its number in the original.</param>
    internal void Town(int song)
    {
        _isInCastle = true;
        Fill(1);
        Theme(song switch
        {
            0x6D => "town-grannvale",
            0x88 => "town-verdane",
            _ => throw new InvalidDataException($"Unknown town song {song}. Check the extracted chapter."),
        });
    }

    /// <summary>The player is on the map again, with the music of the phase. Does nothing if it was already there.</summary>
    internal void LeaveCastle()
    {
        if (!_isInCastle)
        {
            return;
        }

        _isInCastle = false;
        Fill(1);
        if (Song is not null)
        {
            Resume();
        }
    }

    /// <summary>
    /// The player ends the turn, maybe from the castle. As in the original, what plays goes on until the next phase takes it away,
    /// and whatever comes then has all its volume.
    /// </summary>
    internal void EndTurn() => (_isInCastle, _full) = (false, 1);

    /// <summary>Changes how loud the music is, but a jingle or a song that is about to begin finds it later.</summary>
    private void Fill(float level)
    {
        _full = level;
        if (Song is not null && !IsQuiet)
        {
            Level(level);
        }
    }

    /// <summary>No enemy is left in the player's phase.</summary>
    /// <param name="isInEvent">The event has its own music, so it is heard only when the event goes back to that of the phase.</param>
    internal void Victory(bool isInEvent)
    {
        _phase = "victory";
        if (!isInEvent && Song != _phase)
        {
            FadeTo(_phase, SlowFade);
        }
    }

    /// <summary>Changes the song, at once. If it is the same one, it goes on.</summary>
    internal void Theme(string name)
    {
        if (Song == name)
        {
            return;
        }

        _fade?.Kill();
        // A jingle that goes on is still over the new one, until it ends.
        IsQuiet = _jingle.Playing;
        _music.VolumeLinear = IsQuiet ? UnderJingle : _full;
        Start(_music, name);
        Song = name;
    }

    /// <summary>Takes the music away. Returns how many seconds it takes.</summary>
    internal double Fade(bool isSlow = false)
    {
        var seconds = isSlow ? SlowFade : FullFade;
        FadeOut(seconds).TweenCallback(Callable.From(_music.Stop));
        return seconds;
    }

    /// <summary>The music goes away, and then another song begins.</summary>
    internal void FadeTo(string name, double seconds = FullFade) =>
        FadeOut(seconds).TweenCallback(Callable.From(() => Theme(name)));

    private Tween FadeOut(double seconds)
    {
        _fade?.Kill();
        (Song, IsQuiet) = (null, false);
        _fade = CreateTween();
        _fade.TweenProperty(_music, "volume_linear", 0f, seconds);
        return _fade;
    }

    /// <summary>Lowers the music for a scene.</summary>
    internal void Lower() => Lower(UnderScene);

    private void Lower(float level)
    {
        if (Song is not null)
        {
            IsQuiet = true;
            Level(level);
        }
    }

    /// <summary>Nothing is over the music any more.</summary>
    internal void Raise()
    {
        if (IsQuiet)
        {
            IsQuiet = false;
            Level(_full);
        }
    }

    private void Level(float level)
    {
        _fade?.Kill();
        _fade = CreateTween();
        _fade.TweenProperty(_music, "volume_linear", level, Math.Abs(level - _music.VolumeLinear) * FullFade);
    }
}

internal static class ScreenSounds
{
    internal static GameAudio? Audio(this Node node)
    {
        for (Node? owner = node; owner is not null; owner = owner.GetParent())
        {
            if (owner is GameScreens screens)
            {
                return screens.Sound;
            }
        }

        return null;
    }

    internal static void Sound(this Node node, string name) => node.Audio()?.Interface(name);
}
