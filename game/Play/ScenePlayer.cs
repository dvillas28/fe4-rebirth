using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Game.Map;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Play;

/// <summary>Shows what the events of the chapter have besides the battle: conversations, walks, and where the camera looks.</summary>
/// <remarks>
/// As in the original, what takes time goes on while the next steps begin, until the event waits for it. Skipping an event
/// takes each step to its end, so what is left on the map is the same.
/// </remarks>
public partial class ScenePlayer : Node
{
    private const double TicksPerSecond = 60;
    private const int FadeSteps = 15;

    // What the original waits after it takes the music away.
    private const int FramesToFade = 35;

    // The original does not walk more at the same time.
    private const int MostWalkers = 4;

    // In tiles. The camera of the events is that of the original, whose screen is smaller.
    private const int OriginalWidth = 16;
    private const int OriginalHeight = 14;

    // How a picture goes away. See Backdrop.Exit.
    private const int BackToMap = 3;
    private const int StayBlack = 5;

    private readonly List<IEnumerator<bool>> _acts = [];
    private readonly List<Walker> _walkers = [];
    private readonly HashSet<int> _hidden = [];
    private readonly CanvasLayer _layer = new() { Layer = 2 };
    private readonly ColorRect _dark = new() { Color = Colors.Transparent, MouseFilter = Control.MouseFilterEnum.Ignore };
    private SkipButtons _buttons = null!;
    private MapScreen _map = null!;
    private BattleSession _session = null!;
    private GameSettings _settings = null!;
    private string _dataFolder = "";
    private BattleState _shown = null!;
    private Dictionary<int, BattleUnit> _units = [];
    // What the last step skipped would have done to the music.
    private Action<GameAudio>? _skippedMusic;
    private string[] _footsteps = [];
    private DialogueScript? _script;
    private DialogueView? _view;
    private ConversationLog? _log;
    // The conversations of this event, also the one on the screen.
    private readonly List<DialogueScript> _said = [];
    private Vector2 _camera;
    private Vector2? _cameraAfterPicture;
    private bool _isBehindPicture;
    private double _ticks;

    public ScenePlayer()
    {
        // From the beginning, so that they go away with this even if the map fails to open.
        AddChild(_layer);
        _dark.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _layer.AddChild(_dark);
    }

    public bool IsInEvent { get; private set; }

    /// <summary>Whether the player does not want to see the rest of the event.</summary>
    public bool IsSkipping { get; private set; }

    /// <summary>The conversation on the screen, if any.</summary>
    public DialogueScript? Conversation => _script is { IsOver: false } ? _script : null;

    /// <summary>What holds the conversations, over the map and its windows.</summary>
    public CanvasLayer Layer => _layer;

    /// <summary>How dark the map is, from 0 to 1.</summary>
    public float Darkness => _dark.Color.A;

    /// <summary>How many sprites the scene has on the map.</summary>
    public int WalkerCount => _walkers.Count;

    /// <param name="dataFolder">Where the extractor left its files.</param>
    public void Start(MapScreen map, BattleSession session, GameSettings settings, string dataFolder)
    {
        (_map, _session, _settings, _dataFolder) = (map, session, settings, dataFolder);
        // A saved game goes on without the event that begins the chapter.
        _shown = session.State;
        _buttons = new SkipButtons(SkipConversation, SkipEvent, SwitchLog) { Visible = false };
        _layer.AddChild(_buttons);
    }

    /// <summary>Goes on with the conversation. Returns whether there was one.</summary>
    public bool Accept()
    {
        if (Conversation is not { } script)
        {
            return false;
        }

        script.Accept();
        return true;
    }

    /// <summary>As in the original, the event goes on with what comes after the conversation.</summary>
    public void SkipConversation()
    {
        // Nothing goes on while the player reads what was said.
        if (_log is null)
        {
            Conversation?.Skip();
        }
    }

    /// <summary>Goes to the end of the event. The original cannot do it.</summary>
    public void SkipEvent()
    {
        if (_log is not null)
        {
            return;
        }

        IsSkipping = IsInEvent;
        if (IsSkipping)
        {
            this.Audio()?.StopEffects();
            SkipConversation();
        }
    }

    /// <summary>What was said in the event, while the player reads it. All the rest waits.</summary>
    internal ConversationLog? Log => _log;

    public bool CanOpenLog => _settings.HasConversationLog && IsInEvent && !IsSkipping && _log is null;

    /// <summary>Shows what was said until now in the event, and stops the game until the player closes it.</summary>
    public void OpenLog()
    {
        if (!CanOpenLog)
        {
            return;
        }

        _log = new ConversationLog([.. _said.Select(script => script.Said)], NameOf, Path.Combine(_dataFolder, "portraits"), CloseLog);
        _layer.AddChild(_log);
        // Its button closes it too, so it stays in front and goes on.
        _layer.MoveChild(_buttons, -1);
        _buttons.ProcessMode = ProcessModeEnum.Always;
        RefreshButtons();
        this.Sound("menu-open");
    }

    private void SwitchLog()
    {
        if (_log is null)
        {
            OpenLog();
        }
        else
        {
            CloseLog();
        }
    }

    private void CloseLog()
    {
        this.Sound("cancel");
        // At once, so that the game goes on from here, but it may be what is asking to close.
        _layer.RemoveChild(_log);
        _log!.QueueFree();
        _log = null;
        _buttons.ProcessMode = ProcessModeEnum.Inherit;
        RefreshButtons();
    }

    internal string? NameOf(int portrait) => _session.SpeakerOf(portrait) is { } speaker ? Names.Of(speaker) : Names.OfPortrait(portrait);

    /// <summary>Gets ready for an event.</summary>
    /// <param name="steps">All that it shows.</param>
    /// <param name="shown">The battle, with the tiles that the map has now.</param>
    /// <param name="units">As they are now. Whoever shows the event keeps it up to date.</param>
    public void Begin(IReadOnlyList<StageStep> steps, BattleState shown, Dictionary<int, BattleUnit> units)
    {
        (_skippedMusic, _footsteps) = (null, []);
        _said.Clear();
        (IsInEvent, IsSkipping, _shown, _units) = (true, false, shown, units);
        // It takes the whole screen, and that moves what is in the middle.
        _map.Strip.Refresh();
        var (x, y) = _map.Camera.Frame.Center;
        _camera = new Vector2((float)x, (float)y) - OriginalScreen / 2;
        if (steps.OfType<ShowUnit>().Any())
        {
            // They come one by one.
            foreach (var unit in shown.Units)
            {
                Hide(unit.Id);
            }
        }

        // An event that begins by showing the map finds it black.
        if (steps.FirstOrDefault(step => step is FadeIn or FadeOut) is FadeIn)
        {
            Darken(1);
        }

        _buttons.Visible = true;
    }

    /// <summary>Waits for all that is still going on, and leaves the map as the battle has it.</summary>
    public async Task End()
    {
        await Until(() => _acts.Count == 0 && _walkers.All(walker => walker.Walk.IsStill));
        foreach (var walker in _walkers.ToArray())
        {
            Remove(walker);
        }

        foreach (var id in _hidden.ToArray())
        {
            Reveal(id);
        }

        if (this.Audio() is { } audio)
        {
            audio.Walk();
            if (IsSkipping)
            {
                audio.Raise();
                _skippedMusic?.Invoke(audio);
            }
        }

        Darken(0);
        _buttons.Visible = false;
        _said.Clear();
        (IsInEvent, IsSkipping) = (false, false);
    }

    /// <summary>The event has changed the map.</summary>
    public void Change(TileChange change) => _shown = _shown.WithTiles(change);

    /// <summary>Whether a unit of the map is not seen now.</summary>
    public bool IsHidden(int unitId) => _map.Units.Has(unitId) && !_map.Units.Of(unitId).Visible;

    public void Forget(int unitId) => _hidden.Remove(unitId);

    /// <summary>A unit that was not in the battle walks to its tile, or just appears.</summary>
    public async Task Arrive(BattleUnit unit, ArrivalWalk? walk)
    {
        if (walk is not null)
        {
            await Walk(unit, unit.Id, walk, unit.Position);
        }
    }

    /// <summary>Begins a step, and waits only if it is one that waits.</summary>
    public async Task Show(StageStep step)
    {
        switch (step)
        {
            case Speak { Music: 0x43 } speak:
                await Settle();
                await FadeBeforeDialogue();
                ChangeMusic(audio => audio.Theme("precombat"));
                Launch(Talk(_session.ConversationOf(speak.Dialogue), speak.Backdrop));
                await Settle();
                await FadeBeforeDialogue();
                ChangeMusic(audio => audio.Resume());
                break;
            case Speak { Music: not null } speak:
                throw new InvalidDataException($"Unknown dialogue song {speak.Music}. Check the extracted events.");
            case Speak speak:
                Launch(Talk(_session.ConversationOf(speak.Dialogue), speak.Backdrop));
                break;
            case SpeakAtHome speak:
                Launch(Talk(
                    [.. _session.ConversationOf(speak.Greeting), .. _session.ConversationOf(speak.Reply)],
                    speak.Backdrop,
                    (speak.ArrivingId, speak.WaitingId)));
                break;
            case ShowCastleName name:
                Launch(NameCastle(name));
                break;
            case Pause pause:
                Launch(Rest(pause.Frames));
                break;
            case FadeOut fade:
                Launch(Fade(0, 1, fade.Speed));
                break;
            case FadeIn fade:
                Launch(Fade(1, 0, fade.Speed));
                break;
            case PlaceCamera place when _isBehindPicture:
                // It is where the map comes back.
                _cameraAfterPicture = PixelOf(place.X, place.Y);
                break;
            case PlaceCamera place:
                PutCamera(PixelOf(place.X, place.Y));
                break;
            case ScrollCamera scroll:
                Launch(Scroll(PixelOf(scroll.X, scroll.Y), scroll.Speed));
                break;
            case ScrollCameraAlong along:
                Launch(Scroll(along));
                break;
            case WalkAlong along:
                await Add(
                    _session.ActorOf(along.CharacterId),
                    SideOf(along.Color),
                    SceneWalk.OfSprite(along.FromX, along.FromY, along.Moves, along.Speed),
                    unitId: null);
                break;
            case WalkAway away when UnitOf(away.CharacterId) is { InsideCastle: null } unit:
                Hide(unit.Id);
                await Add(
                    unit, SideOf(away.Color), WalkOf(unit, unit.Position, new Tile(away.ToX, away.ToY), away.Speed), unitId: null);
                break;
            case WalkAway:
                break;
            case WaitForWalkers:
                await Until(() => _walkers.All(walker => walker.Walk.IsStill));
                break;
            case ResumeWalkers:
                foreach (var walker in _walkers)
                {
                    walker.Walk.Resume();
                }

                break;
            case WaitForScene:
                await Settle();
                break;
            case GoIntoCastle enter when UnitOf(enter.CharacterId) is { InsideCastle: null } unit:
                // It is not seen again in this chapter.
                _map.Units.Of(unit.Id).Hide();
                break;
            case GoIntoCastle:
                break;
            case PointAt point when UnitOf(point.CharacterId) is { InsideCastle: null } unit:
                _map.Cursor.PlaceAt(VectorOf(unit.Position));
                break;
            case PointAt:
                break;
            case ShowUnit show when show.Walk is { } walk:
                await Walk(_units[show.Unit], show.Unit, walk, _units[show.Unit].Position);
                break;
            case ShowUnit show:
                Reveal(show.Unit);
                break;
            case ShowOtherUnits:
                foreach (var id in _hidden.Where(id => _walkers.All(walker => walker.UnitId != id)).ToArray())
                {
                    Reveal(id);
                }

                break;
            case PlayMusic music:
                var theme = music.Song switch
                {
                    0x68 => "talk",
                    0x6A => "death",
                    0x6C => "abduction",
                    0x73 => "reinforcements",
                    0x74 => "arvis",
                    0x76 => "ending",
                    _ => throw new InvalidDataException($"Unknown song {music.Song}. Check the extracted events."),
                };
                ChangeMusic(audio => audio.Theme(theme));
                break;
            case ResumeMusic:
                ChangeMusic(audio => audio.Resume());
                break;
            case PlaySound effect:
                PlayEffect(effect.Sound);
                break;
            default:
                throw new NotSupportedException($"The game does not show {step.GetType().Name} yet.");
        }
    }

    /// <summary>Waits until what the steps before began is over.</summary>
    public Task Settle() => Until(() => _acts.Count == 0);

    /// <summary>Shows a conversation of a fight, and waits until it is over.</summary>
    public async Task Say(int dialogue)
    {
        Launch(Talk(_session.ConversationOf(dialogue), backdrop: null));
        await Settle();
    }

    /// <summary>Takes a unit from the sight until the event ends or shows it again.</summary>
    public void Hide(int unitId)
    {
        if (_map.Units.Has(unitId))
        {
            _map.Units.Of(unitId).Hide();
            _hidden.Add(unitId);
        }
    }

    private async Task FadeBeforeDialogue()
    {
        if (!IsSkipping)
        {
            this.Audio()?.Fade();
            Launch(Rest(FramesToFade));
            await Settle();
        }
    }

    /// <summary>Changes the music now, or at the end of the event if it is being skipped, where only the last change counts.</summary>
    private void ChangeMusic(Action<GameAudio> change)
    {
        if (IsSkipping)
        {
            _skippedMusic = change;
        }
        else if (this.Audio() is { } audio)
        {
            change(audio);
        }
    }

    private void PlayEffect(int command)
    {
        var audio = IsSkipping ? null : this.Audio();
        switch (command)
        {
            case 0x6A:
            case 0x6B:
                audio?.Play(command == 0x6A ? "edain-event" : "evans-event");
                break;
            case 0xE0:
            case 0xE1:
                ChangeMusic(music => music.Fade(isSlow: command == 0xE1));
                break;
            case 0x7FF7:
                audio?.Lower();
                break;
            case 0xE8:
                audio?.Raise();
                break;
            default:
                throw new InvalidDataException($"Unknown sound {command}. Check the extracted events.");
        }
    }

    public override void _Process(double delta)
    {
        if (!IsInEvent)
        {
            return;
        }

        for (_ticks += delta * TicksPerSecond; _ticks >= 1; _ticks--)
        {
            Tick();
        }

        foreach (var walker in _walkers)
        {
            walker.Node.WalkAt(
                new Vector2((float)walker.Walk.X, (float)walker.Walk.Y), walker.Walk.Facing, _map.Units.WalkFrameAt(walker.Ticks));
        }

        // Only when it changes, because a unit of the battle may walk too in a fight of the event.
        string[] footsteps =
            [.. _walkers.Where(walker => !walker.Walk.IsStill).Select(walker => walker.Footsteps).OfType<string>().TakeLast(2)];
        if (!IsSkipping && !footsteps.SequenceEqual(_footsteps))
        {
            _footsteps = footsteps;
            this.Audio()?.Walk(footsteps);
        }

        _view?.Refresh();
        RefreshButtons();
    }

    private void RefreshButtons() => _buttons.Refresh(Conversation is not null, _settings.HasConversationLog, _log is not null);

    private static Vector2 OriginalScreen => new(OriginalWidth * MapFrame.TileSize, OriginalHeight * MapFrame.TileSize);

    private void Tick()
    {
        foreach (var act in _acts.ToArray())
        {
            if (!act.MoveNext())
            {
                _acts.Remove(act);
            }
        }

        foreach (var walker in _walkers.ToArray())
        {
            walker.Ticks++;
            walker.Walk.Tick();
            if (IsSkipping)
            {
                walker.Walk.Hurry();
            }

            if (walker.Walk.IsOver)
            {
                Remove(walker);
            }
        }
    }

    /// <summary>Starts something that takes time. It begins now, and ends when it has nothing else to return.</summary>
    private void Launch(IEnumerable<bool> act)
    {
        var steps = act.GetEnumerator();
        if (steps.MoveNext())
        {
            _acts.Add(steps);
        }
    }

    private async Task Until(Func<bool> isDone)
    {
        // What comes next also waits for the player to close what was said.
        while (GetTree().Paused || !isDone())
        {
            if (IsSkipping)
            {
                // Everything ends at once, so there is no need to wait for the next frame.
                Tick();
                continue;
            }

            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private IEnumerable<bool> Rest(int frames)
    {
        for (var i = 0; i < frames && !IsSkipping; i++)
        {
            yield return true;
        }
    }

    /// <param name="speed">How many frames each step of the light takes.</param>
    private IEnumerable<bool> Fade(float from, float to, int speed)
    {
        for (var i = 0; i < FadeSteps * speed && !IsSkipping; i++)
        {
            Darken(Mathf.Lerp(from, to, (float)(i / speed) / FadeSteps));
            yield return true;
        }

        Darken(to);
    }

    private IEnumerable<bool> Scroll(Vector2 to, int speed)
    {
        while (_camera != to && !IsSkipping)
        {
            // Both ways at once, until one is there.
            PutCamera(new Vector2(Mathf.MoveToward(_camera.X, to.X, speed), Mathf.MoveToward(_camera.Y, to.Y, speed)));
            yield return true;
        }

        PutCamera(to);
    }

    private IEnumerable<bool> Scroll(ScrollCameraAlong along)
    {
        var walk = SceneWalk.OfCamera(_camera.X, _camera.Y, along.Moves, along.Speed);
        while (!walk.IsOver)
        {
            if (IsSkipping)
            {
                walk.Hurry();
            }
            else
            {
                walk.Tick();
            }

            PutCamera(new Vector2((float)walk.X, (float)walk.Y));
            yield return true;
        }
    }

    private IEnumerable<bool> NameCastle(ShowCastleName name)
    {
        var text = string.Concat(_session.ConversationOf(name.Text).OfType<DialogueText>().Select(text => text.Text));
        var window = new MessageWindow(text, WindowLook.CastleName, SideOfCastle(name.Color));
        _layer.AddChild(window);
        for (var i = 0; i < name.Frames && !IsSkipping; i++)
        {
            yield return true;
        }

        window.QueueFree();
    }

    /// <param name="present">See <see cref="DialogueScript"/>.</param>
    private IEnumerable<bool> Talk(IReadOnlyList<DialogueCue> cues, Backdrop? backdrop, (int Left, int Right)? present = null)
    {
        if (IsSkipping && backdrop is null)
        {
            yield break;
        }

        _isBehindPicture = backdrop is not null;
        if (backdrop is { Exit: not (BackToMap or StayBlack) })
        {
            throw new NotSupportedException($"A conversation ends in the way {backdrop.Exit}, which the game does not know.");
        }

        if (backdrop is not null)
        {
            if (Darkness < 1)
            {
                foreach (var step in Fade(0, 1, backdrop.Fade))
                {
                    yield return step;
                }
            }

            foreach (var walker in _walkers.ToArray())
            {
                Remove(walker);
            }
        }

        if (!IsSkipping)
        {
            foreach (var step in Talk(cues, backdrop?.Picture, backdrop?.Fade ?? 0, present))
            {
                yield return step;
            }
        }

        if (backdrop is null)
        {
            yield break;
        }

        // The camera goes there while nobody sees the map.
        PutCamera(_cameraAfterPicture ?? _camera);
        (_isBehindPicture, _cameraAfterPicture) = (false, null);
        if (backdrop.Exit == BackToMap)
        {
            foreach (var step in Fade(1, 0, backdrop.Fade))
            {
                yield return step;
            }
        }
    }

    private IEnumerable<bool> Talk(IReadOnlyList<DialogueCue> cues, int? picture, int fade, (int Left, int Right)? present)
    {
        var font = LabelText.FontFor(string.Concat(cues.OfType<DialogueText>().Select(text => text.Text)), DialogueSide.FontSize);
        var script = new DialogueScript(cues, _settings.TicksPerCharacter, present);
        var view = new DialogueView(script, font, _dataFolder, _session.Backdrops, picture);
        (_script, _view) = (script, view);
        _said.Add(script);
        // The buttons stay in front.
        _layer.AddChild(view);
        _layer.MoveChild(_buttons, -1);
        view.Modulate = picture is null ? Colors.White : Colors.Transparent;
        view.Refresh();
        for (var i = 1; i <= FadeSteps * fade && !script.IsOver; i++)
        {
            // As in the original, they start to talk while the picture appears.
            Tick(view, script);
            view.Modulate = new Color(1, 1, 1, (float)(i / fade) / FadeSteps);
            yield return true;
        }

        while (!script.IsOver)
        {
            Tick(view, script);
            yield return true;
        }

        for (var i = FadeSteps * fade; i > 0 && !IsSkipping; i--)
        {
            view.Modulate = new Color(1, 1, 1, (float)(i / fade) / FadeSteps);
            yield return true;
        }

        (_script, _view) = (null, null);
        view.QueueFree();
    }

    private void Tick(DialogueView view, DialogueScript script)
    {
        view.Tick();
        if (script.IsLetterHeard)
        {
            this.Audio()?.Letter();
        }
    }

    private Task Walk(BattleUnit unit, int unitId, ArrivalWalk walk, Tile to)
    {
        Hide(unitId);
        return Add(unit, SideOf(walk.Color), WalkOf(unit, new Tile(walk.FromX, walk.FromY), to, walk.Speed), unitId);
    }

    private SceneWalk WalkOf(BattleUnit unit, Tile from, Tile to, int speed)
    {
        var route = _session.SceneRouteOf(unit, _shown.Map, from, to);
        return SceneWalk.OfSprite(from.X, from.Y, SceneWalk.Through(from.X, from.Y, route.Select(tile => (tile.X, tile.Y))), speed);
    }

    /// <summary>Puts a sprite that walks. If there are too many, it waits until one ends.</summary>
    /// <param name="unitId">The unit that is seen in its place when it arrives, if any.</param>
    private async Task Add(BattleUnit unit, Allegiance side, SceneWalk walk, int? unitId)
    {
        await Until(() => _walkers.Count < MostWalkers);
        var node = _map.Units.PictureOf(unit with { Status = UnitStatus.Healthy, HasActed = false }, side);
        _map.Units.AddChild(node);
        node.WalkAt(new Vector2((float)walk.X, (float)walk.Y), walk.Facing, _map.Units.WalkFrameAt(0));
        _walkers.Add(new Walker(node, walk, unitId, _map.Units.Footsteps(unit)));
    }

    private void Remove(Walker walker)
    {
        _walkers.Remove(walker);
        walker.Node.QueueFree();
        if (walker.UnitId is { } id)
        {
            Reveal(id);
        }
    }

    private void Reveal(int unitId)
    {
        if (_hidden.Remove(unitId) && _map.Units.Has(unitId))
        {
            _map.Units.Of(unitId).Show();
        }
    }

    /// <param name="place">What the original would have at the top left of its screen, in pixels of the map.</param>
    private void PutCamera(Vector2 place)
    {
        _camera = place;
        var center = place + OriginalScreen / 2;
        _map.Camera.CenterOn(center.X, center.Y);
    }

    private void Darken(float darkness) => _dark.Color = new Color(0, 0, 0, darkness);

    private BattleUnit? UnitOf(int characterId) =>
        _units.Values.FirstOrDefault(unit => unit.Character.Id == characterId && _map.Units.Has(unit.Id));

    private static Vector2 PixelOf(int x, int y) => new Vector2(x, y) * MapFrame.TileSize;

    private static Vector2I VectorOf(Tile tile) => new(tile.X, tile.Y);

    /// <param name="color">As the original's sprites have it.</param>
    private static Allegiance SideOf(int color) => color switch
    {
        2 => Allegiance.Own,
        4 => Allegiance.Enemy,
        6 => Allegiance.Allied,
        8 => Allegiance.Neutral,
        _ => throw new NotSupportedException($"A scene has a sprite with the colors {color}, which the game does not know."),
    };

    /// <param name="color">As the original's windows have it.</param>
    private static Allegiance SideOfCastle(int color) => color switch
    {
        0 => Allegiance.Own,
        1 => Allegiance.Enemy,
        2 => Allegiance.Allied,
        3 => Allegiance.Neutral,
        _ => throw new NotSupportedException($"A castle has the color {color}, which the game does not know."),
    };

    /// <param name="unitId">The unit that is seen in its place when it arrives, if any.</param>
    private sealed class Walker(MapUnit node, SceneWalk walk, int? unitId, string? footsteps)
    {
        public string? Footsteps => footsteps;

        public MapUnit Node => node;

        public SceneWalk Walk => walk;

        public int? UnitId => unitId;

        public int Ticks { get; set; }
    }
}
