using Fe4.Core;
using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;
using Fe4.Game.Play;
using Godot;

namespace Fe4.Game.Tests;

/// <summary>When the game tells what an event gives, and for how long.</summary>
public partial class InputCheck
{
    // In frames, as measured in the original.
    private const int GiftFrames = 148;
    private const int VillageGoldFrames = 181;
    private const int HurriedFrames = 60;

    /// <summary>As in the original, the item and then the gold are told once the conversation is over, even if it is skipped.</summary>
    private async Task CheckNotices()
    {
        await OpenGame();
        var chapter = ChapterData.Load(Path.Combine(DataFolder, "chapters", "prologue.json"));
        var session = BattleSession.Load(
            DataFolder, "prologue", chapter, MapData.Load(Path.Combine(DataFolder, "maps", "prologue")));
        var setup = new BattleSetup(GameData.Load(DataFolder), HolyBloodData.Load(Path.Combine(DataFolder, "holy-blood.json")));
        var state = _map.Battle.State;
        var sigurd = state.Unit(0);
        var arvis = setup.Create(
            state.NextUnitId, new UnitPlacement(260, 26, 8, 3, IsLeader: true, Ai: null, Formation: null));
        var together = state.With(sigurd with { Position = new Tile(26, 9) }).WithArrival(arvis);
        const string Ring = "event|Got Speed ring|Sigurd received 5000 gold";
        (BattleState Start, Order Order, string Song, string Sounds, string Seen)[] cases =
        [
            (together, new TalkOrder(sigurd.Id, new Tile(26, 9), arvis.Id), "prologue", "obtained", "event|Got Silver sword"),
            (together.WithPhase(3, 3), new TalkOrder(arvis.Id, arvis.Position, sigurd.Id), "allied", "obtained", "event|Got Silver sword"),
            (Near(28, 29), new VisitVillageOrder(sigurd.Id, new Tile(28, 30)), "prologue", "obtained village-gold", Ring),
            (Near(49, 8), new VisitVillageOrder(sigurd.Id, new Tile(49, 7)), "prologue", "village-gold", "event|Sigurd received 5000 gold"),
        ];
        foreach (var (start, order, song, sounds, seen) in cases)
        {
            foreach (var isSkipping in new[] { false, true })
            {
                await OpenGame();
                if (start.Units.Contains(arvis))
                {
                    _map.Units.Add(arvis, Allegiance.Neutral);
                }

                Restart(start);
                session.Restart(start);
                Screens.Sound.Phase(start, start.ActiveArmy);
                var events = session.Execute(order);
                _map.Battle.Restart(session.State);
                await Watch(events, start, session.State, isSkipping, song, sounds, seen);
            }
        }

        // Only what an event or a village gives lasts longer. What a fight gives does not.
        await OpenGame();
        await Watch(
            [new ItemObtained(sigurd.Id, sigurd.Inventory[0].Item)],
            state, state, isSkipping: false, "prologue", "obtained", $"Got {Names.Of(sigurd.Inventory[0].Item)}", isGift: false);

        // One event after another: each tells what it gives before the next begins.
        await OpenGame();
        var item = sigurd.Inventory[0].Item;
        BattleEvent[] two =
        [
            new ChapterEventStarted(),
            new ItemObtained(sigurd.Id, item),
            new SceneShown(new Pause(20)),
            new ChapterEventEnded(),
            new ChapterEventStarted(),
            new SceneShown(new Pause(20)),
            new ChapterEventEnded(),
        ];
        await Watch(two, state, state, isSkipping: false, "prologue", "obtained", $"event|Got {Names.Of(item)}|event");

        // Nobody else may be at the gate of the village, right above or below.
        BattleState Near(int x, int y) => state
            .WithUnits(state.Units.Where(unit => unit.Position.X != x || Math.Abs(unit.Position.Y - y) > 1))
            .With(sigurd with { Position = new Tile(x, y) });

        async Task Watch(
            IReadOnlyList<BattleEvent> events, BattleState before, BattleState after, bool isSkipping, string song, string sounds,
            string seen, bool isGift = true)
        {
            var scale = Engine.TimeScale;
            Engine.TimeScale = 1;
            await Frames(2);
            var heard = Listen();
            var shown = new List<string>();
            using var notices = new NoticeWatch(this);
            var show = _map.Battle.Playback.Show(events, before, after);
            for (var i = 0; !show.IsCompleted; i++)
            {
                if (i == 10_000)
                {
                    throw new InvalidOperationException("An event does not end.");
                }

                var window = _map.Interface.GetChildren().OfType<MessageWindow>().LastOrDefault(window => !window.IsQueuedForDeletion());
                var message = window is null ? "" : string.Concat(LabelsIn(window).Select(label => label.Text));
                // A notice that comes during an event counts as such.
                var now = message.Length > 0 ? message : Scene.IsInEvent ? "event" : "";
                if (now.Length > 0 && shown.LastOrDefault() != now)
                {
                    shown.Add(now);
                    if (message.Length > 0)
                    {
                        Check(!Scene.IsInEvent, $"\"{message}\" is told during the event");
                        Check(Screens.Sound.Song == song && Screens.Sound.IsQuiet && Screens.Sound.Jingles.Playing);
                    }
                }

                if (Scene.Conversation is { IsWaiting: true })
                {
                    Scene.Accept();
                }

                if (isSkipping)
                {
                    Scene.SkipEvent();
                }

                await Frames(1);
            }

            await show;
            Engine.TimeScale = scale;
            foreach (var (text, frames, sound) in notices.Seen)
            {
                CheckFrames(text, frames, !isGift ? 54 : text.StartsWith("Got") ? GiftFrames : VillageGoldFrames);
                Check(!isGift || frames / 60.0 >= sound, $"\"{text}\" ends before its sound, of {sound} seconds");
            }

            Check(string.Join("|", shown) == seen, $"it was seen \"{string.Join("|", shown)}\", not \"{seen}\"");
            CheckSounds(heard.Where(name => name != "map-cursor"), sounds);
            CheckThatNothingIsLeft();
            Check(!_map.Interface.GetChildren().OfType<MessageWindow>().Any(window => !window.IsQueuedForDeletion()), "a notice is left");
            CheckThatTheMapIsRight();
            Screens.Sound.StopEffects();
            await Seconds(0.6);
            Check(Screens.Sound.Song == song && !Screens.Sound.IsQuiet && IsVolume(1));
        }
    }

    /// <summary>
    /// As in the original, a button takes 60 frames off each notice, and only once. It does not cut the sound, and whoever keeps
    /// it down does not hurry the next one.
    /// </summary>
    private async Task CheckHurriedNotices()
    {
        var enter = PhysicalKey(Key.Enter);
        await Visit(new Mouse(this), Twice(new Mouse(this)), GiftFrames - HurriedFrames, VillageGoldFrames - HurriedFrames);
        await Visit(new Keyboard(this), Twice(new Keyboard(this)), GiftFrames - HurriedFrames, VillageGoldFrames - HurriedFrames);
        await Visit(new Gamepad(this), Twice(new Gamepad(this)), GiftFrames - HurriedFrames, VillageGoldFrames - HurriedFrames);
        await Visit(new Keyboard(this), Hold, GiftFrames - HurriedFrames, VillageGoldFrames);
        // Too late to take the 60, so it closes at once.
        await Visit(new Keyboard(this), Late, 101, 151);

        Func<NoticeWatch, Task> Twice(Device device) => async _ =>
        {
            await Frames(8);
            await device.Hurry();
            Check(Screens.Sound.Jingles.Playing && Screens.Sound.IsQuiet, "hurrying a notice cuts its sound");
            await device.Hurry();
        };

        async Task Hold(NoticeWatch notices)
        {
            var isGift = notices.Seen.Count == 1;
            if (isGift)
            {
                await Frames(8);
                await Send(enter, true);
            }

            for (var i = 0; i < 40; i++)
            {
                var again = (InputEventKey)enter.Duplicate();
                (again.Pressed, again.Echo) = (true, true);
                Input.ParseInputEvent(again);
                await Frames(1);
            }

            if (!isGift)
            {
                await Send(enter, false);
            }
        }

        async Task Late(NoticeWatch notices)
        {
            var frames = notices.Seen.Count == 1 ? 100 : 150;
            for (var i = 0; notices.Seen[^1].Frames < frames; i++)
            {
                if (i > frames)
                {
                    throw new InvalidOperationException($"\"{notices.Seen[^1].Text}\" closed before frame {frames}.");
                }

                await Frames(1);
            }

            await Send(enter, true);
            await Send(enter, false);
        }

        // The village of the Speed ring, which tells two in a row.
        async Task Visit(Device device, Func<NoticeWatch, Task> press, int gift, int gold)
        {
            await OpenGame();
            var state = _map.Battle.State;
            Restart(state.WithUnits(state.Units.Where(unit => unit.Army == ChapterData.PlayerArmy))
                .With(state.Unit(0) with { Position = new Tile(28, 28) }));
            await device.Choose(new Vector2I(28, 28));
            await device.Choose(new Vector2I(28, 30));
            await UntilReady();
            Check(MenuText.StartsWith("Visit|"));
            var scale = Engine.TimeScale;
            Engine.TimeScale = 1;
            using var notices = new NoticeWatch(this);
            await device.ChooseOption("Visit");
            var pressed = 0;
            for (var i = 0; _map.Battle.Step == BattleStep.Busy; i++)
            {
                if (i == 10_000)
                {
                    throw new InvalidOperationException("The notices do not end.");
                }

                Scene.SkipEvent();
                if (notices.Seen.Count > pressed)
                {
                    pressed++;
                    await press(notices);
                }

                await Frames(1);
            }

            Engine.TimeScale = scale;
            Check(notices.Seen.Count == 2, $"{notices.Seen.Count} notices were seen, not 2");
            CheckFrames(notices.Seen[0].Text, notices.Seen[0].Frames, gift);
            CheckFrames(notices.Seen[^1].Text, notices.Seen[^1].Frames, gold);
            CheckThatNothingIsLeft();
            Check(!_map.Interface.GetChildren().OfType<MessageWindow>().Any(window => !window.IsQueuedForDeletion()), "a notice is left");
            // The sound of the last one goes on, and then the music has its volume again.
            for (var i = 0; Screens.Sound.IsBusy && i < 10_000; i++)
            {
                OS.DelayMsec(1);
                await Frames(1);
            }

            await Seconds(0.6);
            Check(Screens.Sound.Song == "prologue" && !Screens.Sound.IsQuiet && IsVolume(1));
        }
    }

    // The frame in which it opens or closes may count or not.
    private void CheckFrames(string text, int frames, int expected) =>
        Check(Math.Abs(frames - expected) <= 2, $"\"{text}\" lasted {frames} frames, not {expected}");

    /// <summary>Counts how many frames each message is seen, and tells how many seconds its sound takes.</summary>
    private sealed class NoticeWatch : IDisposable
    {
        private readonly InputCheck _check;

        public NoticeWatch(InputCheck check)
        {
            _check = check;
            check.GetTree().ProcessFrame += Look;
        }

        public List<(string Text, int Frames, double Sound)> Seen { get; } = [];

        public void Dispose() => _check.GetTree().ProcessFrame -= Look;

        private void Look()
        {
            var window = _check._map.Interface.GetChildren().OfType<MessageWindow>().LastOrDefault(window => !window.IsQueuedForDeletion());
            if (window is null)
            {
                return;
            }

            var text = string.Concat(LabelsIn(window).Select(label => label.Text));
            if (Seen.Count == 0 || Seen[^1].Text != text)
            {
                Seen.Add((text, 0, _check.Screens.Sound.Jingles.Stream?.GetLength() ?? 0));
            }

            Seen[^1] = Seen[^1] with { Frames = Seen[^1].Frames + 1 };
        }
    }
}
