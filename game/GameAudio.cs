using System.Buffers.Binary;
using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Game.Menus;
using Godot;

namespace Fe4.Game;

/// <summary>One mixer for the lifetime of a set of screens. The buses belong to the user's settings.</summary>
public partial class GameAudio : Node
{
    private const string Required = """
        precombat chapter-intro cry-1 cry-2 cry-3 prologue allied victory verdane talk death abduction game-over reinforcements arvis ending
        map-cursor menu-cursor menu-switch confirm menu-open accept save-write cancel invalid unit-previous unit-next
        exp-start exp-tick level-up obtained loss village-gold castle-taken transaction walk march ride gallop flight
        hit ranged fatal no-damage dodge critical skill raid destroyed fire-launch fire-impact valflame-orb valflame-impact
        heal edain-event evans-event
        """;

    private readonly Dictionary<string, AudioStreamWav> _clips = [];
    private readonly AudioStreamPlayer _music = new() { Bus = "Music" };
    private readonly AudioStreamPlayer _ui = new() { Bus = "Effects" };
    private readonly AudioStreamPlayer _impact = new() { Bus = "Effects" };
    private readonly AudioStreamPlayer _accent = new() { Bus = "Effects" };
    private readonly AudioStreamPlayer _steps = new() { Bus = "Effects" };
    private Tween? _fade;
    private string _folder = "";
    private string _phase = "prologue";

    public GameAudio()
    {
        AddChild(_music);
        AddChild(_ui);
        AddChild(_impact);
        AddChild(_accent);
        AddChild(_steps);
    }

    internal bool IsWalking => _steps.Playing;

    internal AudioStreamPlayer Music => _music;

    internal AudioStreamPlayer Effects => _ui;

    internal string? Song { get; private set; }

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

    private AudioStreamWav Clip(string name)
    {
        if (!_clips.TryGetValue(name, out var clip))
        {
            var path = FileOf(name);
            clip = AudioStreamWav.LoadFromFile(path) ?? throw new InvalidDataException($"Cannot play {path}. Run the extractor again.");
            if (clip.LoopMode != AudioStreamWav.LoopModeEnum.Disabled)
            {
                // WaveWriter ends the file at the inclusive smpl endpoint. Godot needs the next frame.
                clip.LoopEnd = (int)Math.Round(clip.GetLength() * clip.MixRate);
            }

            _clips.Add(name, clip);
        }

        return clip;
    }

    public override void _ExitTree()
    {
        _fade?.Kill();
        foreach (var clip in _clips.Values)
        {
            clip.Dispose();
        }

        _clips.Clear();
    }

    internal void Title()
    {
        StopEffects();
        _fade?.Kill();
        _phase = "prologue";
        _music.Stop();
        Song = null;
    }

    internal void StopEffects()
    {
        _ui.Stop();
        _impact.Stop();
        _accent.Stop();
        _steps.Stop();
    }

    internal void Play(string name, bool accent = false) => Start(accent ? _accent : _impact, name);

    internal void StopCounter() => _ui.Stop();

    internal void Interface(string name) => Start(_ui, name);

    private void Start(AudioStreamPlayer voice, string name)
    {
        voice.Stream = Clip(name);
        voice.Play();
    }

    internal void Walk(string? name)
    {
        if (name is null)
        {
            _steps.Stop();
        }
        else if (!_steps.Playing || _steps.Stream != Clip(name))
        {
            Start(_steps, name);
        }
    }

    internal void Phase(BattleState state, int army)
    {
        var relations = state.Armies[ChapterData.PlayerArmy].Relations;
        _phase = relations[army] switch
        {
            Allegiance.Enemy => "verdane",
            Allegiance.Allied => "allied",
            _ => state.Units.Any(unit => relations[unit.Army] == Allegiance.Enemy) ? "prologue" : "victory",
        };
        Resume();
    }

    internal void Resume() => Theme(_phase);

    internal void Victory()
    {
        _phase = "victory";
        Resume();
    }

    internal void Theme(string name)
    {
        _fade?.Kill();
        _music.VolumeDb = 0;
        if (Song != name)
        {
            Start(_music, name);
            Song = name;
        }
    }

    internal void Fade(double seconds)
    {
        _fade?.Kill();
        Song = null;
        _fade = CreateTween();
        _fade.TweenProperty(_music, "volume_linear", 0f, seconds);
        _fade.TweenCallback(Callable.From(_music.Stop));
    }

    internal void Quiet(bool quiet)
    {
        if (Song is not null)
        {
            _music.VolumeLinear = quiet ? 0.5f : 1;
        }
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
