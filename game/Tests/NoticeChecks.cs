using Fe4.Core;
using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;
using Fe4.Game.Play;

namespace Fe4.Game.Tests;

/// <summary>When the game tells what an event gives.</summary>
public partial class InputCheck
{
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
            IReadOnlyList<BattleEvent> events, BattleState before, BattleState after, bool isSkipping, string song, string sounds, string seen)
        {
            var heard = Listen();
            var shown = new List<string>();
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
            Check(string.Join("|", shown) == seen, $"it was seen \"{string.Join("|", shown)}\", not \"{seen}\"");
            CheckSounds(heard.Where(name => name != "map-cursor"), sounds);
            CheckThatNothingIsLeft();
            CheckThatTheMapIsRight();
            Screens.Sound.StopEffects();
            await Seconds(0.6);
            Check(Screens.Sound.Song == song && !Screens.Sound.IsQuiet && IsVolume(1));
        }
    }
}
