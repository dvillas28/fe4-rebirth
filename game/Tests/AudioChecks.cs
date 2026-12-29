using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;
using Fe4.Game.Play;
using Godot;

namespace Fe4.Game.Tests;

/// <summary>What is heard, and when it stops.</summary>
public partial class InputCheck
{
    /// <summary>Returns a list that grows with the name of each sound that begins.</summary>
    private List<string> Listen()
    {
        var sounds = new List<string>();
        Screens.Sound.Began += sounds.Add;
        return sounds;
    }

    private void CheckSounds(IEnumerable<string> heard, string expected)
    {
        var text = string.Join(" ", heard);
        Check(text == expected, $"it sounded \"{text}\", not \"{expected}\"");
    }

    /// <summary>
    /// Leaves sounds playing just after the mixer has mixed, which is the worst moment to close: if the game does not wait for it,
    /// Godot says that they leaked, and tools/check_game.py fails.
    /// </summary>
    private async Task SoundUntilTheEnd()
    {
        await OpenGame();
        Screens.Sound.Play("skill");
        Screens.Sound.Interface("menu-open");
        await Seconds(0.2);
        while (AudioServer.GetTimeSinceLastMix() > 0.003)
        {
            OS.DelayUsec(200);
        }
    }

    private bool IsVolume(double level) => Mathf.IsEqualApprox(Screens.Sound.Music.VolumeLinear, level, 0.01);

    /// <summary>Returns the song and its volume in each frame while something is done.</summary>
    private async Task<List<(string? Song, float Level)>> ListenToMusic(Func<Task> act)
    {
        var heard = new List<(string? Song, float Level)>();
        void Listen() => heard.Add((Screens.Sound.Song, Screens.Sound.Music.VolumeLinear));
        GetTree().ProcessFrame += Listen;
        await act();
        GetTree().ProcessFrame -= Listen;
        return heard;
    }

    /// <summary>Changes the music, lowers it and takes it away.</summary>
    private async Task CheckMusic()
    {
        await OpenGame();
        var audio = Screens.Sound;
        Check(audio.Song == "prologue" && IsVolume(1));

        // The jingle lowers it until it ends, or until it is cut short.
        audio.Jingle("obtained");
        Check(audio.IsQuiet && IsVolume(1));
        await Seconds(0.6);
        Check(IsVolume(0.2));
        audio.StopEffects();
        Check(!audio.IsBusy && !audio.IsQuiet);
        await Seconds(0.6);
        Check(IsVolume(1) && audio is { Song: "prologue", Music.Playing: true });

        // The sound driver does not follow the clock of these checks, so it is told that the jingle has ended.
        audio.Jingle("obtained");
        await Seconds(0.6);
        audio.Jingles.EmitSignal(AudioStreamPlayer.SignalName.Finished);
        await Seconds(0.6);
        Check(!audio.IsQuiet && IsVolume(1));

        // A song that begins under a jingle waits for it too.
        audio.Jingle("loss");
        audio.Theme("verdane");
        Check(audio.IsQuiet && IsVolume(0.2));
        audio.StopEffects();
        await Seconds(0.6);
        Check(audio.Song == "verdane" && IsVolume(1));
        audio.Resume();

        audio.Lower();
        await Seconds(0.6);
        Check(IsVolume(0.48));
        audio.Raise();
        await Seconds(0.6);
        Check(IsVolume(1));

        // Another song has all the volume from the beginning, and nothing left from before changes it.
        audio.Lower();
        await Frames(2);
        audio.Theme("talk");
        Check(audio.Song == "talk" && !audio.IsQuiet && IsVolume(1));
        await Seconds(0.6);
        Check(IsVolume(1));

        audio.Fade();
        Check(audio.Song is null && audio.Music.Playing);
        audio.Jingle("loss");
        await Seconds(0.6);
        Check(!audio.Music.Playing);
        audio.StopEffects();
        await Seconds(0.6);
        Check(!audio.Music.Playing && !audio.IsQuiet);

        audio.FadeTo("death");
        await Seconds(0.6);
        Check(audio.Song == "death" && audio.Music.Playing && IsVolume(1));
        audio.Resume();
        Check(audio.Song == "prologue");

        // Without enemies, an event keeps its music until it goes back to that of the phase.
        audio.Theme("talk");
        audio.Victory(isInEvent: true);
        await Seconds(1.2);
        Check(audio.Song == "talk");
        audio.Resume();
        Check(audio.Song == "victory");
        audio.Phase(_map.Battle.State, 0);
        Check(audio.Song == "prologue");
        audio.Victory(isInEvent: false);
        await Seconds(1.2);
        Check(audio.Song == "victory");

        audio.Interface("menu-open");
        var menu = (AudioStreamWav)audio.Menus.Stream;
        Check(menu.Data.AsSpan()[^2048..].IndexOfAnyExcept((byte)0) < 0, "the mixer needs silence after the last menu sample");

        audio.Letter();
        Check(audio.Letters.Playing);
        audio.StopEffects();
        Check(!audio.Letters.Playing);

        var scale = Engine.TimeScale;
        Engine.TimeScale = 1;
        // Start on a fresh frame so the first tween update also runs at normal speed.
        await Frames(2);
        audio.Count(0.5);
        Check(audio.IsBusy && audio.Counter.VolumeLinear == 1);
        await Frames(29);
        Check(audio.Counter.Playing && audio.Counter.VolumeLinear is > 0 and < 1);
        await Frames(3);
        Check(!audio.IsBusy && !audio.Counter.Playing && audio.Counter.VolumeLinear < 0.001);
        audio.Count(0.5);
        Check(audio.Counter.VolumeLinear == 1);
        await Frames(29);
        Check(audio.Counter.VolumeLinear < 1);
        audio.Tick();
        Check(audio.Counter.VolumeLinear == 1);
        audio.StopEffects();
        Check(!audio.Counter.Playing);

        audio.Walk("walk", "ride");
        Check(audio.IsWalking);
        audio.Walk("walk");
        Check(audio.IsWalking);
        audio.Walk();
        Check(!audio.IsWalking);

        IEnumerable<AudioStreamPlayer> PlayingSteps() => audio.GetChildren().OfType<AudioStreamPlayer>().Where(player =>
            player.Playing && player.Bus == "Effects" && player.Stream is AudioStreamWav { LoopMode: AudioStreamWav.LoopModeEnum.Forward });

        await Seconds(0.12);
        foreach (var gait in new[] { "walk", "march", "ride", "gallop", "flight" })
        {
            audio.Walk(gait);
            var step = PlayingSteps().Single();
            var loop = (AudioStreamWav)step.Stream;
            var pcm = loop.Data;
            Check(pcm.Length == (loop.LoopEnd + 1) * 4 && pcm.AsSpan(^4).SequenceEqual(pcm.AsSpan(loop.LoopBegin * 4, 4)),
                "missing wrap sample for " + gait);
            audio.Walk();
            Check(step.Playing && !audio.IsWalking);
            await Frames(2);
            Check(step.Playing && step.VolumeLinear < 1);
            audio.Walk(gait);
            await Seconds(0.12);
            Check(!step.Playing && step.VolumeLinear < 0.001 && audio.IsWalking, "a previous release stopped the next " + gait);
            audio.Walk();
            await Seconds(0.12);
        }

        audio.Walk("march");
        var march = PlayingSteps().Single();
        audio.Walk("march", "ride");
        var ride = PlayingSteps().Single(player => player != march);
        audio.Walk("ride");
        await Frames(2);
        Check(march.Playing && march.VolumeLinear < 1 && ride.Playing && ride.VolumeLinear == 1);
        await Seconds(0.12);
        Check(!march.Playing && march.VolumeLinear < 0.001 && ride.Playing);
        audio.StopEffects();
        Check(ride.Playing && !audio.IsWalking);
        await Frames(2);
        Check(ride.Playing && ride.VolumeLinear < 1);
        await Seconds(0.12);
        Check(!ride.Playing && ride.VolumeLinear < 0.001);
        Engine.TimeScale = scale;

        // The user's volume is that of the buses, and nothing here changes it.
        Check(Enumerable.Range(0, AudioServer.BusCount).All(bus => AudioServer.GetBusVolumeDb(bus) == 0));
    }

    /// <summary>The music is lower inside the castle, its town has a song, and the map has that of the phase again.</summary>
    private async Task CheckCastleMusic()
    {
        var keyboard = new Keyboard(this);
        foreach (var isWindow in new[] { false, true })
        {
            await OpenGame();
            var audio = Screens.Sound;
            if (isWindow)
            {
                await keyboard.OpenMapMenu();
                await keyboard.ChooseOption("Options");
                await keyboard.ChooseOption("Castle");
                await keyboard.Back();
                await keyboard.Back();
            }

            var state = _map.Battle.State;
            Restart(state.With(Home(state.Unit(1))).With(Home(state.Unit(ArdenId))));
            await keyboard.Choose(HomeGate);
            await HasMusic("prologue", 0.2);
            await OpenTown();
            await HasMusic("town-grannvale", 1);
            await keyboard.LeaveTown();
            await HasMusic("town-grannvale", 0.2);
            await OpenTown();
            await HasMusic("town-grannvale", 1);
            await keyboard.LeaveTown();
            await LeaveCastle();
            await HasMusic("prologue", 1);

            // Without going to the town, nothing starts again.
            var position = audio.Music.GetPlaybackPosition();
            await keyboard.Choose(HomeGate);
            await LeaveCastle();
            await HasMusic("prologue", 1);
            Check(audio.Music.GetPlaybackPosition() >= position);

            // Whoever goes out is on the map, until it changes its mind.
            await keyboard.Choose(HomeGate);
            await OpenTown();
            await keyboard.LeaveTown();
            await Command("Sortie");
            await HasMusic("prologue", 1);
            await keyboard.Back();
            await HasMusic("prologue", 0.2);
            await Command("Guard");
            await HasMusic("prologue", 1);
            await keyboard.Back();
            await HasMusic("prologue", 0.2);
            await LeaveCastle();

            // A jingle that ends inside does not raise it.
            await keyboard.Choose(HomeGate);
            audio.Jingle("obtained");
            audio.StopEffects();
            await HasMusic("prologue", 0.2);
            await LeaveCastle();

            async Task OpenTown()
            {
                await Command("Town");
                Check(_map.Battle.Step == BattleStep.Town);
            }

            async Task Command(string name)
            {
                if (isWindow)
                {
                    // Its commands may be open already.
                    if (!MenuText.Contains("|Town|"))
                    {
                        await keyboard.ChooseOption("Noish");
                    }

                    await keyboard.ChooseOption(name);
                }
                else
                {
                    await keyboard.ChooseSeat(5);
                    await keyboard.ChooseCommand(name);
                }
            }

            async Task LeaveCastle()
            {
                while (_map.Battle.Step != BattleStep.Free)
                {
                    await keyboard.Back();
                }
            }
        }

        DeleteSettings();

        // Whoever visits a town with its last step goes straight to its menu when it leaves.
        await OpenGame();
        var before = _map.Battle.State;
        var visitor = before.Unit(1) with { Position = new Tile(33, 26) };
        Restart(before.WithCastleOwner(1, 0).WithUnits(
            before.Units.Where(unit => unit.Army == 0).Select(
                unit => unit.Id == 1 ? visitor with { Class = visitor.Class with { Movement = 1 } } : unit)));
        await keyboard.Choose(new Vector2I(33, 26));
        await keyboard.Choose(new Vector2I(33, 25));
        await UntilReady();
        await keyboard.ChooseOption("Enter");
        await UntilReady();
        await HasMusic("town-grannvale", 1);
        await keyboard.LeaveTown();
        Check(_map.Battle.Step == BattleStep.Menu);
        await HasMusic("prologue", 1);

        // Ending the turn from inside takes away the song of the town. That of the enemies begins with all its volume, and that of
        // the player is not heard before.
        await OpenGame();
        Restart(_map.Battle.State.With(Home(_map.Battle.State.Unit(1))));
        await keyboard.Choose(HomeGate);
        await keyboard.ChooseSeat(5);
        await keyboard.ChooseCommand("Town");
        await keyboard.LeaveTown();
        await HasMusic("town-grannvale", 0.2);
        await Tap(PhysicalKey(Key.M));
        var turn = await ListenToMusic(async () =>
        {
            await keyboard.ChooseOption("End turn");
            await UntilReady();
        });
        var songs = turn.Select(heard => heard.Song).OfType<string>().ToArray();
        Check(songs.SkipWhile(song => song == "town-grannvale").First() == "verdane", $"After the town: {string.Join(" ", songs.Distinct())}");
        // While a song goes away it has no name, but the player's would begin with more volume.
        Check(turn.TakeWhile(heard => heard.Song != "verdane").All(heard => heard.Level < 0.21f), "The music rises before the next phase");
        Check(turn.Where(heard => heard.Song == "verdane").All(heard => heard.Level > 0.99f), "The music of the enemies is low");
        await HasMusic("prologue", 1);

        // A song that waits for the one before to fade finds the volume of where the player is.
        Screens.Sound.Victory(isInEvent: false);
        Screens.Sound.Courtyard();
        await Seconds(1.2);
        await HasMusic("victory", 0.2);
        Screens.Sound.Town(0x88);
        await HasMusic("town-verdane", 1);
        Screens.Sound.LeaveCastle();
        await HasMusic("victory", 1);

        async Task HasMusic(string song, double level, [System.Runtime.CompilerServices.CallerLineNumber] int line = 0)
        {
            await Seconds(0.6);
            Check(
                Screens.Sound.Song == song && IsVolume(level) && Screens.Sound.Music.Playing,
                $"Line {line}: the music is {Screens.Sound.Song} at {Screens.Sound.Music.VolumeLinear}, not {song} at {level}");
        }
    }

    /// <summary>What each strike sounds like, and what follows a fight.</summary>
    private async Task CheckFightSounds()
    {
        await OpenGame();
        var state = _map.Battle.State;
        var items = GameData.Load(DataFolder).Items;
        var foe = state.UnitAt(new Tile(51, 14))!;
        var sword = items.First(item => item.Weapon?.Type == WeaponType.Sword);
        var axe = items.First(item => item.Weapon?.Type == WeaponType.Axe);
        var lance = items.First(item => item.Weapon?.Type == WeaponType.Lance);
        var fire = items.Single(item => item.Id == 62);
        var valflame = items.Single(item => item.Id == 65);
        foreach (var (weapon, distance, result, lost, expected) in new (ItemData?, int, StrikeResult, int, string)[]
            {
                (sword, 1, StrikeResult.Hit, 5, "hit"),
                (axe, 1, StrikeResult.Hit, 5, "hit"),
                (lance, 1, StrikeResult.Hit, 5, "ranged"),
                (sword, 2, StrikeResult.Hit, 5, "ranged"),
                (sword, 1, StrikeResult.Critical, 5, "critical hit"),
                (sword, 1, StrikeResult.Critical, 0, "no-damage"),
                (sword, 1, StrikeResult.Hit, 0, "no-damage"),
                (sword, 1, StrikeResult.Critical, foe.Hp, "critical fatal"),
                (sword, 1, StrikeResult.Missed, 0, ""),
                (sword, 1, StrikeResult.Blocked, 0, ""),
                (fire, 2, StrikeResult.Hit, 5, "fire-launch fire-impact hit"),
                (fire, 2, StrikeResult.Hit, 0, "fire-launch fire-impact"),
                (fire, 2, StrikeResult.Missed, 0, "fire-launch fire-impact"),
                (valflame, 2, StrikeResult.Critical, foe.Hp, "valflame-orb valflame-impact critical fatal"),
            })
        {
            await Show(
                expected,
                new FightStarted(new BattleForecast(distance, FighterWith(0, weapon), FighterWith(foe.Id, null))),
                new Struck(0, foe.Id, result, lost));
        }

        // Whoever begins the fight tells which jingle it is.
        await Show(
            "loss",
            new FightStarted(new BattleForecast(1, FighterWith(0, sword), FighterWith(foe.Id, null))),
            new GoldStolen(foe.Id, 0, 100));
        // The HP tick once in seven frames, and go up slower at the beginning of a turn, which has the sound of a staff.
        foreach (var (source, amount, effect, ticks) in new[]
            {
                (HealingSource.Church, 3, "recover ", 1),
                (HealingSource.Church, 20, "recover ", 9),
                (HealingSource.GuardedCastle, 7, "heal ", 3),
                (HealingSource.Renewal, 5, "heal ", 2),
                (HealingSource.Recover, 10, "heal ", 4),
                (HealingSource.Strike, 10, "", 2),
                (HealingSource.Strike, 1, "", 1),
            })
        {
            await Show(effect + string.Join(" ", Enumerable.Repeat("exp-tick", ticks)), new UnitHealed(0, 10, 10 + amount, source, 0));
        }

        await Show("", new UnitHealed(0, 10, 20, HealingSource.Cured, 0));

        // The player's castle is told after the event that follows, the enemy's makes no sound, and neither does the last one.
        ChapterEventStarted started = new();
        ChapterEventEnded ended = new();
        await Show("edain-event castle-taken", new CastleTaken(0, 1, 0), started, new SceneShown(new PlaySound(0x6A)), ended);
        var previousScale = Engine.TimeScale;
        Engine.TimeScale = 1;
        var notice = await ListenToMusic(() => Show("castle-taken", new CastleTaken(0, 1, 0)));
        Engine.TimeScale = previousScale;
        Check(notice.Count is >= 365 and <= 368, $"castle notice lasted {notice.Count} frames");
        Check(notice.Skip(60).Take(240).All(frame => Mathf.IsEqualApprox(frame.Level, 0.2, 0.01)));
        var skipped = _map.Battle.Playback.Show([new CastleTaken(0, 1, 0)], state, state);
        await Frames(40);
        Check(!skipped.IsCompleted && Screens.Sound.IsQuiet);
        _map.Battle.Playback.Hurry();
        await Frames(2);
        Check(!skipped.IsCompleted && Screens.Sound.IsQuiet && Screens.Sound.Jingles.Playing);
        await skipped;
        Screens.Sound.StopEffects();
        await Seconds(0.6);
        await Show("", new CastleTaken(null, 1, 1));
        await Show("edain-event", new CastleTaken(null, 1, 1), started, new SceneShown(new PlaySound(0x6A)), ended);

        // The original has a voice for those of the player who fall in their own attack.
        await Show(
            "cry-2",
            new FightStarted(new BattleForecast(1, FighterWith(0, sword), FighterWith(foe.Id, null))),
            new UnitDefeated(0, foe.Id, Defeat.Died));

        // The music only changes in the player's phase.
        await OpenGame();
        state = _map.Battle.State;
        var alone = state.WithUnits(state.Units.Where(unit => unit.Army == 0));
        await ShowUntil("cry-1", alone, [new PhaseStarted(1, IsAnnounced: false), new UnitDefeated(foe.Id, 0, Defeat.Died)]);
        await Seconds(1.2);
        Check(Screens.Sound.Song == "prologue");
        await OpenGame();
        await ShowUntil("cry-1", alone, [new UnitDefeated(foe.Id, 0, Defeat.Died)]);
        await Seconds(1.2);
        Check(Screens.Sound.Song == "victory");

        FighterForecast FighterWith(int id, ItemData? weapon) => new(id, 0, weapon, 0, 0, 0, 0, 0, 0, 0, 0, 0, false);

        Task Show(string expected, params BattleEvent[] events) => ShowUntil(expected, state, events);

        async Task ShowUntil(string expected, BattleState after, BattleEvent[] events)
        {
            var sounds = Listen();
            await _map.Battle.Playback.Show(events, _map.Battle.State, after);
            CheckSounds(sounds, expected);
            // However many ticks there are, they do not cut short what heals.
            Check(sounds.Where(name => name is "heal" or "recover").All(Screens.Sound.IsHeard));
            Screens.Sound.StopEffects();
        }
    }

    /// <summary>Whoever presses the button once more during an event still hears those who walk.</summary>
    private async Task CheckStepsAfterAccepting()
    {
        await OpenGameToWatch();
        for (var i = 0; Scene.WalkerCount == 0 || !Screens.Sound.IsWalking || Scene.Conversation is not null; i++)
        {
            if (i == 5000)
            {
                throw new InvalidOperationException("Nobody walks in the first event.");
            }

            if (Scene.Conversation is { IsWaiting: true })
            {
                Scene.Accept();
            }

            await Frames(1);
        }

        await Tap(PhysicalKey(Key.Enter));
        Check(Scene.IsInEvent && Screens.Sound.IsWalking);
        Scene.SkipEvent();
        await UntilReady();
        Check(!Screens.Sound.IsWalking);
    }

    /// <summary>What the menus of the map sound like.</summary>
    private async Task CheckMenuSounds()
    {
        await OpenGame();
        var keyboard = new Keyboard(this);
        await keyboard.OpenMapMenu();
        var sounds = Listen();
        await Tap(PhysicalKey(Key.Down));
        CheckSounds(sounds, "menu-cursor");
        await keyboard.Back();
        CheckSounds(sounds, "menu-cursor cancel");
        // The options open the menu of the map again, and what is heard is that they were left.
        await keyboard.OpenMapMenu();
        await keyboard.ChooseOption("Options");
        await keyboard.Back();
        Check(MenuText.StartsWith(MapMenu) && sounds[^1] == "cancel");
        await keyboard.Back();
        await keyboard.Choose(Sigurd);
        sounds.Clear();
        // Nobody can stop on another unit.
        await keyboard.Choose(new Vector2I(59, 12));
        Check(sounds[^1] == "invalid" && _map.Battle.Step == BattleStep.Moving);
        await keyboard.Back();
        Check(sounds[^1] == "cancel" && _map.Battle.Step == BattleStep.Free);
    }
}
