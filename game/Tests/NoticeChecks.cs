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
    private const int CastleFrames = 366;
    private const int HurriedFrames = 60;

    // What a fight leaves, when it is the first thing that it tells. The music goes down before the sound, only once.
    private const int FightGainFrames = 134;
    private const int FightLossFrames = 150;
    private const int LowerMusicFrames = 16;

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
            IReadOnlyList<BattleEvent> events, BattleState before, BattleState after, bool isSkipping, string song, string sounds,
            string seen)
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
            foreach (var (text, frames, sound, _) in notices.Seen)
            {
                CheckFrames(text, frames, text.StartsWith("Got") ? GiftFrames : VillageGoldFrames);
                Check(frames / 60.0 >= sound, $"\"{text}\" ends before its sound, of {sound} seconds");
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
        foreach (var button in NoticeButtons)
        {
            await Visit(new Gamepad(this), Press(button), GiftFrames - HurriedFrames, VillageGoldFrames - HurriedFrames);
        }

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

        Func<NoticeWatch, Task> Press(JoyButton button) => async _ =>
        {
            for (var i = 0; i < 2; i++)
            {
                await Frames(8);
                await Push(button);
                Check(Screens.Sound.Jingles.Playing && Screens.Sound.IsQuiet, $"{button} cuts the sound of a notice");
            }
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

            // Whatever hurried the last one does nothing else.
            Check(_map.Battle.Step == BattleStep.Free && MenuText == "", "hurrying a notice opens something");
            Engine.TimeScale = scale;
            Check(notices.Seen.Count == 2, $"{notices.Seen.Count} notices were seen, not 2");
            CheckFrames(notices.Seen[0].Text, notices.Seen[0].Frames, gift);
            CheckFrames(notices.Seen[^1].Text, notices.Seen[^1].Frames, gold);
            CheckThatNothingIsLeft();
            Check(!_map.Interface.GetChildren().OfType<MessageWindow>().Any(window => !window.IsQueuedForDeletion()), "a notice is left");
            await CheckThatTheMusicReturns(isWaiting: device is Mouse);
        }
    }

    /// <summary>
    /// As in the original, what a fight leaves cannot be hurried and does not lose its sound, and the music goes down once, before
    /// the first sound.
    /// </summary>
    private async Task CheckFightNotices()
    {
        await OpenGame();
        var state = _map.Battle.State;
        var sigurd = state.Unit(0);
        var foe = state.Units.First(unit => unit.Army == 1);
        var item = sigurd.Inventory[0].Item;
        var begun = new FightStarted(new BattleForecast(1, FighterOf(sigurd.Id), FighterOf(foe.Id)));
        var attacked = new FightStarted(new BattleForecast(1, FighterOf(foe.Id), FighterOf(sigurd.Id)));
        var healed = new StaffUsed(2, 0, sigurd.Id);
        var got = new ItemObtained(sigurd.Id, item);
        var stole = new GoldStolen(sigurd.Id, foe.Id, 100);
        var lost = new GoldStolen(foe.Id, sigurd.Id, 100);
        var broke = new WeaponBroke(sigurd.Id, 0);
        var level = new LevelGained(sigurd.Id, 5, new Stats(1, 0, 0, 0, 0, 0, 0, 0));
        var gotIt = $"Got {Names.Of(item)}";
        var brokeIt = $"{Names.Of(item)} broke";
        // How long each notice lasts, how much of it goes before its sound, which one it is, and what it says.
        (int, int, string, string) Gain(string text) => (FightGainFrames, LowerMusicFrames, "obtained", text);
        (int, int, string, string) Loss(string text) => (FightLossFrames, LowerMusicFrames, "loss", text);
        (int, int, string, string) Later((int Frames, int Silent, string Sound, string Text) first) =>
            (first.Frames - LowerMusicFrames, 0, first.Sound, first.Text);
        string Stole(BattleUnit thief, int amount) => $"{Names.Of(thief)} stole {amount} gold";
        (BattleEvent[] Events, (int, int, string, string)[] Notices)[] cases =
        [
            ([begun, got], [Gain(gotIt)]),
            ([begun, stole], [Gain(Stole(sigurd, 100))]),
            ([begun, lost], [Loss(Stole(foe, 100))]),
            ([begun, broke], [Loss(brokeIt)]),
            ([healed, broke], [Loss(brokeIt)]),
            // Told in the order of the original, whatever the one in which they happened.
            (
                [begun, broke, lost, stole, got],
                [Gain(Stole(sigurd, 100)), Later(Loss(Stole(foe, 100))), Later(Gain(gotIt)), Later(Loss(brokeIt))]),
            ([begun, broke, level], [Later(Loss(brokeIt))]),
            // When an enemy attacks, it is still what the player's side gains or loses.
            ([attacked, lost], [Loss(Stole(foe, 100))]),
            ([attacked, stole], [Gain(Stole(sigurd, 100))]),
            // All that each one takes is told at once.
            ([attacked, lost, stole, lost], [Gain(Stole(sigurd, 100)), Later(Loss(Stole(foe, 200)))]),
            // Whoever falls gains nothing, but what was lost is lost.
            ([begun, stole, new UnitDefeated(sigurd.Id, foe.Id, Defeat.Died)], []),
            ([begun, lost, stole, new UnitDefeated(foe.Id, sigurd.Id, Defeat.Died)], [Gain(Stole(sigurd, 100)), Later(Loss(Stole(foe, 100)))]),
            // Each fight of an enemy phase begins with the music as it was. The experience ends the one before.
            ([begun, broke, new ExperienceGained(sigurd.Id, 1), begun, lost], [Loss(brokeIt), Loss(Stole(foe, 100))]),
        ];
        foreach (var (events, expected) in cases)
        {
            await Watch(events, expected);
        }

        // In a fight of the player, whose sword breaks.
        InputEvent?[] presses =
        [
            null, PhysicalKey(Key.Enter), PhysicalKey(Key.Escape), PhysicalKey(Key.M),
            .. new[] { JoyButton.A, JoyButton.B, JoyButton.X, JoyButton.Y, JoyButton.Start }
                .Select(button => new InputEventJoypadButton { ButtonIndex = button }),
        ];
        foreach (var press in presses)
        {
            await Fight(sigurd.Experience, FightLossFrames, press is null ? " with the mouse" : $" with {press.AsText()}", press is null ? new Mouse(this).Hurry : async () =>
            {
                await Send(press, true);
                await Send(press, false);
            });
        }

        // As measured in the original, where it goes up a level too.
        await Fight(ExperienceWindow.PerLevel - 1, FightLossFrames - LowerMusicFrames, " after a new level", () => Frames(1));

        FighterForecast FighterOf(int id) => new(id, 0, null, 0, 0, 0, 0, 0, 0, 0, 0, 0, false);

        async Task Watch(BattleEvent[] events, (int, int, string, string)[] expected)
        {
            await OpenGame();
            var scale = Engine.TimeScale;
            Engine.TimeScale = 1;
            var playback = _map.Battle.Playback;
            using var notices = new NoticeWatch(this);
            var heard = Listen();
            var show = playback.Show(events, state, state);
            var isQuiet = true;
            for (var i = 0; !show.IsCompleted; i++)
            {
                if (i == 10_000)
                {
                    throw new InvalidOperationException("The notices of a fight do not end.");
                }

                if (playback.IsWaitingForPlayer)
                {
                    playback.Hurry();
                }

                isQuiet &= !notices.IsOpen || Screens.Sound.IsQuiet;
                await Frames(1);
            }

            await show;
            Engine.TimeScale = scale;
            Check(isQuiet, "the music is not low under a notice");
            Check(notices.Seen.Count == expected.Length, $"{notices.Seen.Count} notices were seen, not {expected.Length}");
            CheckSounds(heard.Where(name => name is "obtained" or "loss"), string.Join(" ", expected.Select(notice => notice.Item3)));
            foreach (var (seen, (lasts, silent, _, text)) in notices.Seen.Zip(expected))
            {
                Check(seen.Text == text, $"it was told \"{seen.Text}\", not \"{text}\"");
                CheckFrames(seen.Text, seen.Frames, lasts);
                CheckFrames($"{seen.Text}, until its sound,", seen.SoundAt, silent);
            }

            CheckThatNothingIsLeft();
            await CheckThatTheMusicReturns(isWaiting: events == cases[5].Events);
        }

        async Task Fight(int experience, int lasts, string how, Func<Task> press)
        {
            await OpenGame();
            var worn = sigurd.Inventory.SetItem(0, sigurd.Inventory[0] with { UsesLeft = 1 });
            Restart(state.With(sigurd with { Experience = experience, Inventory = worn }));
            var keyboard = new Keyboard(this);
            await keyboard.Choose(Sigurd);
            await keyboard.Choose(new Vector2I(52, 14));
            await UntilReady();
            await keyboard.ChooseOption("Attack");
            await keyboard.ChooseOption("Steel sword");
            var scale = Engine.TimeScale;
            Engine.TimeScale = 1;
            using var notices = new NoticeWatch(this);
            await keyboard.Accept();
            for (var i = 0; !notices.IsOpen; i++)
            {
                if (i == 2000)
                {
                    throw new InvalidOperationException("The sword does not break.");
                }

                if (_map.Battle.Playback.IsWaitingForPlayer)
                {
                    _map.Battle.Playback.Hurry();
                }

                await Frames(1);
            }

            var isHeard = true;
            while (notices.IsOpen)
            {
                Check(_map.Battle.Step == BattleStep.Busy);
                await press();
                isHeard &= !notices.IsOpen || notices.Seen[^1].Frames < LowerMusicFrames + 4 || Screens.Sound.Jingles.Playing;
            }

            Engine.TimeScale = scale;
            Check(isHeard, $"the sound of a broken weapon is cut{how}");
            CheckFrames(notices.Seen.Single().Text + how, notices.Seen[0].Frames, lasts);
            await UntilReady();
            Check(_map.Battle.Step != BattleStep.Sheet && MenuText != MapMenu, $"a notice that was not hurried opens something{how}");
        }
    }

    /// <summary>
    /// As in the original, a new level opens its window and lowers the music, and its sound comes 16 frames later. It does so once in
    /// each fight, whatever the volumes are, and what comes next in the same fight does not wait again.
    /// </summary>
    private async Task CheckLevelSound()
    {
        await OpenGame();
        var state = _map.Battle.State;
        var sigurd = state.Unit(0);
        var foe = state.Units.First(unit => unit.Army == 1);
        var begun = new FightStarted(new BattleForecast(1, FighterOf(sigurd.Id), FighterOf(foe.Id)));
        var attacked = new FightStarted(new BattleForecast(1, FighterOf(foe.Id), FighterOf(sigurd.Id)));
        var healed = new StaffUsed(2, 0, sigurd.Id);
        var gained = new ExperienceGained(sigurd.Id, 1);
        var level = new LevelGained(sigurd.Id, 5, new Stats(1, 0, 0, 0, 0, 0, 0, 0));
        var broke = new WeaponBroke(sigurd.Id, 0);
        var lost = new GoldStolen(foe.Id, sigurd.Id, 100);
        (BattleEvent[] Events, int Levels, int[] Notices)[] cases =
        [
            ([begun, gained, level], 1, []),
            ([healed, gained, level], 1, []),
            ([begun, gained, level, broke], 1, [FightLossFrames - LowerMusicFrames]),
            ([healed, gained, level, broke], 1, [FightLossFrames - LowerMusicFrames]),
            // Several in an enemy phase, each in its fight.
            ([new PhaseStarted(1, IsAnnounced: true), attacked, gained, level, attacked, broke, gained, level, attacked, lost], 2, [FightLossFrames - LowerMusicFrames, FightLossFrames]),
        ];
        foreach (var (events, levels, lasts) in cases)
        {
            await Watch(events, levels, lasts);
        }

        // Hurried while the music goes down, it makes no sound, and the notice that follows still does.
        await Watch(cases[2].Events, cases[2].Levels, cases[2].Notices, isHurried: true);
        foreach (var bus in new[] { "Music", "Effects" })
        {
            await Watch(cases[2].Events, cases[2].Levels, cases[2].Notices, silent: bus);
            AudioServer.SetBusVolumeLinear(AudioServer.GetBusIndex(bus), 1);
        }

        FighterForecast FighterOf(int id) => new(id, 0, null, 0, 0, 0, 0, 0, 0, 0, 0, 0, false);

        async Task Watch(BattleEvent[] events, int levels, int[] lasts, bool isHurried = false, string? silent = null)
        {
            await OpenGame();
            // Opening the game puts the volumes of the settings.
            if (silent is not null)
            {
                AudioServer.SetBusVolumeLinear(AudioServer.GetBusIndex(silent), 0);
            }

            var scale = Engine.TimeScale;
            Engine.TimeScale = 1;
            var playback = _map.Battle.Playback;
            // When each window opened, and what was heard and when.
            var opened = new List<int>();
            var heard = new List<(string Name, int Frame)>();
            var (frame, isOpen, isQuiet) = (0, false, true);
            void Look()
            {
                frame++;
                var isSeen = _map.Interface.GetChildren().OfType<LevelWindow>().Any(window => !window.IsQueuedForDeletion());
                if (isSeen && !isOpen)
                {
                    opened.Add(frame);
                }

                // The music rises when the jingle ends, which may be before the player closes the window.
                isQuiet &= !isSeen || Screens.Sound.IsQuiet || heard.Any(sound => sound.Name == "level-up" && sound.Frame >= opened[^1]);
                isOpen = isSeen;
            }

            void Hear(string name) => heard.Add((name, frame));
            GetTree().ProcessFrame += Look;
            Screens.Sound.Began += Hear;
            using var notices = new NoticeWatch(this);
            var show = playback.Show(events, state, state);
            for (var i = 0; !show.IsCompleted; i++)
            {
                if (i == 10_000)
                {
                    throw new InvalidOperationException("A new level does not end.");
                }

                if (playback.IsWaitingForPlayer || (isHurried && isOpen))
                {
                    playback.Hurry();
                }

                await Frames(1);
            }

            await show;
            Check(silent is null || VolumeOf(silent) == 0, $"{silent} is heard");
            GetTree().ProcessFrame -= Look;
            Screens.Sound.Began -= Hear;
            Engine.TimeScale = scale;
            Check(isHurried || isQuiet, "the music is not low before the sound of a new level");
            var sounds = heard.Where(sound => sound.Name == "level-up").ToArray();
            var gains = heard.Where(sound => sound.Name == "stat-gain").ToArray();
            var told = isHurried ? 0 : levels;
            Check(opened.Count == levels && sounds.Length == told && gains.Length == told, $"{sounds.Length} new levels were heard, not {told}");
            Check(heard.Count(sound => sound.Name == "loss") == lasts.Length, "a notice after a new level is not heard");
            foreach (var (open, sound, gain) in opened.Zip(sounds, gains))
            {
                CheckFrames("A new level, until its sound,", sound.Frame - open, LowerMusicFrames);
                CheckFrames("A new level, from its sound to its first stat,", gain.Frame - sound.Frame, 107);
            }

            Check(notices.Seen.Count == lasts.Length, $"{notices.Seen.Count} notices were seen, not {lasts.Length}");
            foreach (var (seen, expected) in notices.Seen.Zip(lasts))
            {
                CheckFrames(seen.Text, seen.Frames, expected);
            }

            CheckThatNothingIsLeft();
            await CheckThatTheMusicReturns(isWaiting: false, events[0] is PhaseStarted ? "verdane" : "prologue");
        }
    }

    /// <summary>
    /// A staff that breaks as it heals is told after the experience and the new level, as measured in the original, and no button
    /// hurries it.
    /// </summary>
    private async Task CheckBrokenStaff()
    {
        await OpenGame();
        var state = WithEthlyn(_map.Battle.State);
        var ethlyn = state.Unit(2);
        var worn = ethlyn with { Inventory = ethlyn.Inventory.SetItem(0, ethlyn.Inventory[0] with { UsesLeft = 1 }) };
        var seats = CastleSeatData.Load(Path.Combine(DataFolder, "castle-seats.json")).FirstGeneration;
        await Heal(0, FightLossFrames, "exp-start loss", null);
        await Heal(0, FightLossFrames, "exp-start loss", PhysicalKey(Key.Enter));
        await Heal(ExperienceWindow.PerLevel - 1, FightLossFrames - LowerMusicFrames, "exp-start level-up loss", null);
        // Inside the castle it is the same.
        await Heal(0, FightLossFrames, "exp-start loss", null, isInside: true);
        await Heal(ExperienceWindow.PerLevel - 1, FightLossFrames - LowerMusicFrames, "exp-start level-up loss", null, isInside: true);

        async Task Heal(int experience, int lasts, string sounds, InputEvent? press, bool isInside = false)
        {
            await OpenGame();
            var healer = worn with { Experience = experience };
            var keyboard = new Keyboard(this);
            if (isInside)
            {
                Restart(state.With(Home(state.Unit(1))).With(Home(healer)));
                await keyboard.Choose(HomeGate);
                await keyboard.ChooseSeat(CastleSeatData.SeatOf(seats, ethlyn.Character.GenerationId!.Value));
                await keyboard.ChooseCommand("Staff");
            }
            else
            {
                Restart(state.With(healer));
                await keyboard.Choose(new Vector2I(61, 12));
                await keyboard.Choose(new Vector2I(61, 13));
                await UntilReady();
                await keyboard.ChooseOption("Staff");
            }

            await keyboard.ChooseOption("Heal");
            var scale = Engine.TimeScale;
            Engine.TimeScale = 1;
            using var notices = new NoticeWatch(this);
            var heard = Listen();
            await keyboard.Accept();
            for (var i = 0; _map.Battle.Step == BattleStep.Busy; i++)
            {
                if (i == 10_000)
                {
                    throw new InvalidOperationException("The healing does not end.");
                }

                if (_map.Battle.Playback.IsWaitingForPlayer)
                {
                    _map.Battle.Playback.Hurry();
                }

                if (notices.IsOpen && press is not null)
                {
                    await Send(press, true);
                    await Send(press, false);
                }

                await Frames(1);
            }

            Engine.TimeScale = scale;
            // The HP of who is inside a castle are told with a message.
            string[] told = isInside ? ["Noish recovered 28 HP", "Heal broke"] : ["Heal broke"];
            Check(notices.Seen.Select(notice => notice.Text).SequenceEqual(told), string.Join("|", notices.Seen.Select(notice => notice.Text)));
            CheckFrames("Heal broke", notices.Seen[^1].Frames, lasts);
            CheckFrames("Heal broke, until its sound,", notices.Seen[^1].SoundAt, lasts == FightLossFrames ? LowerMusicFrames : 0);
            CheckSounds(heard.Where(name => name is "exp-start" or "level-up" or "loss"), sounds);
            Check(_map.Battle.State.Unit(2).Inventory[0].UsesLeft == 0 && _map.Battle.Step == (isInside ? BattleStep.Castle : BattleStep.Moving));
        }
    }

    /// <summary>As in the original, a button takes 60 frames off the notice of a castle, only once, and does not cut its sound.</summary>
    private async Task CheckCastleNotice()
    {
        var hasWaited = false;
        await Watch(CastleFrames, _ => Task.CompletedTask);
        foreach (var device in new Device[] { new Mouse(this), new Keyboard(this), new Gamepad(this) })
        {
            await Watch(CastleFrames - HurriedFrames, async _ =>
            {
                await device.Hurry();
                await device.Hurry();
            });
        }

        foreach (var button in NoticeButtons)
        {
            await Watch(CastleFrames - HurriedFrames, async _ =>
            {
                await Push(button);
                await Push(button);
            });
        }

        await Watch(341, async notices =>
        {
            while (notices.IsOpen && notices.Seen[^1].Frames < 340)
            {
                await Frames(1);
            }

            await Push(JoyButton.Start);
        });

        // The event that comes next is not skipped by who hurries the notice.
        await OpenGame();
        var state = _map.Battle.State;
        var scale = Engine.TimeScale;
        Engine.TimeScale = 1;
        ChapterEventStarted started = new();
        ChapterEventEnded ended = new();
        var item = state.Unit(0).Inventory[0].Item;
        var show = _map.Battle.Playback.Show(
            [started, new ItemObtained(0, item), new SceneShown(new Pause(5)), ended, started, new SceneShown(new Pause(120)), ended], state, state);
        while (!_map.Battle.Playback.IsInHurriableNotice)
        {
            await Frames(1);
        }

        await Push(JoyButton.Start);
        while (!Scene.IsInEvent)
        {
            await Frames(1);
        }

        await Frames(60);
        Check(Scene.IsInEvent && !Scene.IsSkipping, "hurrying a notice skips the event that follows");
        await show;
        Engine.TimeScale = scale;

        // The enemy's, and the one that ends the chapter, are of this game and close at once.
        foreach (var events in new BattleEvent[][]
        {
            [new CastleTaken(null, 1, 1)],
            [new CastleTaken(0, 1, 0), new BattleEnded(BattleOutcome.Won)],
        })
        {
            await OpenGame();
            using var notices = new NoticeWatch(this);
            Engine.TimeScale = 1;
            show = _map.Battle.Playback.Show(events, state, state);
            await Frames(10);
            Check(!_map.Battle.Playback.IsInHurriableNotice);
            _map.Battle.Playback.Hurry();
            await show;
            Engine.TimeScale = scale;
            Check(notices.Seen[0].Frames is > 5 and < 20, $"the notice of another castle lasted {notices.Seen[0].Frames} frames");
        }

        async Task Watch(int frames, Func<NoticeWatch, Task> press)
        {
            await OpenGame();
            var state = _map.Battle.State;
            Restart(state.WithUnits(state.Units.Where(unit => unit.Army == ChapterData.PlayerArmy))
                .With(state.Unit(0) with { Position = new Tile(33, 26) }).WithCastleOwner(1, 1));
            var keyboard = new Keyboard(this);
            await keyboard.Choose(new Vector2I(33, 26));
            await keyboard.Choose(new Vector2I(33, 25));
            await UntilReady();
            var scale = Engine.TimeScale;
            Engine.TimeScale = 1;
            using var notices = new NoticeWatch(this);
            await keyboard.ChooseOption("Seize");
            for (var i = 0; !notices.IsOpen; i++)
            {
                if (i == 10_000)
                {
                    throw new InvalidOperationException("The castle is not told.");
                }

                Scene.SkipEvent();
                await Frames(1);
            }

            await Frames(10);
            await press(notices);
            Check(
                !notices.IsOpen || (Screens.Sound.Jingles.Playing && Screens.Sound.IsQuiet),
                "hurrying the notice of a castle cuts its sound");
            while (_map.Battle.Step == BattleStep.Busy)
            {
                await Frames(1);
            }

            Engine.TimeScale = scale;
            Check(_map.Battle.Step == BattleStep.Free && MenuText == "", "hurrying the notice of a castle opens something");
            CheckFrames(notices.Seen.Single().Text, notices.Seen[0].Frames, frames);
            await CheckThatTheMusicReturns(isWaiting: frames != CastleFrames && !hasWaited);
            hasWaited |= frames != CastleFrames;
        }
    }

    // Those that hurry a notice in the original, besides A and B.
    private static readonly JoyButton[] NoticeButtons = [JoyButton.X, JoyButton.Y, JoyButton.Start];

    private async Task Push(JoyButton button)
    {
        var press = new InputEventJoypadButton { ButtonIndex = button };
        await Send(press, true);
        await Send(press, false);
    }

    /// <summary>The sound of the last notice goes on, and then the music has its volume again.</summary>
    /// <param name="isWaiting">Whether to wait for that sound, which takes as long as when somebody plays.</param>
    /// <param name="song">That of the phase.</param>
    private async Task CheckThatTheMusicReturns(bool isWaiting, string song = "prologue")
    {
        if (!isWaiting)
        {
            Screens.Sound.StopEffects();
        }

        for (var i = 0; Screens.Sound.IsBusy && i < 10_000; i++)
        {
            OS.DelayMsec(1);
            await Frames(1);
        }

        await Seconds(0.6);
        Check(Screens.Sound.Song == song && !Screens.Sound.IsQuiet && IsVolume(1));
    }

    // The frame in which it opens or closes may count or not.
    private void CheckFrames(string text, int frames, int expected) =>
        Check(Math.Abs(frames - expected) <= 2, $"\"{text}\" lasted {frames} frames, not {expected}");

    /// <summary>Counts how many frames each message is seen and until its sound begins, and tells how many seconds that takes.</summary>
    private sealed class NoticeWatch : IDisposable
    {
        private readonly InputCheck _check;
        private bool _hasBegun;

        public NoticeWatch(InputCheck check)
        {
            _check = check;
            check.GetTree().ProcessFrame += Look;
            check.Screens.Sound.Began += Hear;
        }

        public List<(string Text, int Frames, double Sound, int SoundAt)> Seen { get; } = [];

        public bool IsOpen { get; private set; }

        public void Dispose()
        {
            _check.GetTree().ProcessFrame -= Look;
            _check.Screens.Sound.Began -= Hear;
        }

        private void Hear(string name) => _hasBegun |= name is "obtained" or "loss" or "village-gold" or "castle-taken";

        private void Look()
        {
            var window = _check._map.Interface.GetChildren().OfType<MessageWindow>().LastOrDefault(window => !window.IsQueuedForDeletion());
            IsOpen = window is not null;
            if (window is null)
            {
                return;
            }

            var text = string.Concat(LabelsIn(window).Select(label => label.Text));
            if (Seen.Count == 0 || Seen[^1].Text != text)
            {
                // Until its own sound begins.
                Seen.Add((text, 0, 0, -100));
            }

            var (_, frames, sound, at) = Seen[^1];
            if (_hasBegun)
            {
                (sound, at, _hasBegun) = (_check.Screens.Sound.Jingles.Stream!.GetLength(), frames, false);
            }

            Seen[^1] = (text, frames + 1, sound, at);
        }
    }
}
