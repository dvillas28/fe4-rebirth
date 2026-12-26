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

    private bool IsVolume(double level) => Mathf.IsEqualApprox(Screens.Sound.Music.VolumeLinear, level, 0.01);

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

        audio.Count(0.5);
        Check(audio.IsBusy);
        await Seconds(0.6);
        Check(!audio.IsBusy);

        audio.Walk("walk", "ride");
        Check(audio.IsWalking);
        audio.Walk("walk");
        Check(audio.IsWalking);
        audio.Walk();
        Check(!audio.IsWalking);

        // The user's volume is that of the buses, and nothing here changes it.
        Check(Enumerable.Range(0, AudioServer.BusCount).All(bus => AudioServer.GetBusVolumeDb(bus) == 0));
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
            Screens.Sound.StopEffects();
        }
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
        await keyboard.Choose(Sigurd);
        sounds.Clear();
        // Nobody can stop on another unit.
        await keyboard.Choose(new Vector2I(59, 12));
        Check(sounds[^1] == "invalid" && _map.Battle.Step == BattleStep.Moving);
        await keyboard.Back();
        Check(sounds[^1] == "cancel" && _map.Battle.Step == BattleStep.Free);
    }
}
