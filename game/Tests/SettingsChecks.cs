using Fe4.Game.Play;
using Godot;

namespace Fe4.Game.Tests;

/// <summary>The options that do not belong to the battle, and the file of all of them.</summary>
public partial class InputCheck
{
    private static float VolumeOf(string bus) => AudioServer.GetBusVolumeLinear(AudioServer.GetBusIndex(bus));

    private static string OptionsText(
        string forecast = "At the side",
        string outcome = "Off",
        string castle = "Full screen",
        string speed = "Normal",
        int music = 100,
        int effects = 100,
        string display = "Window",
        string letters = "White",
        string font = "Modern",
        string autoEnd = "Off",
        string danger = "Off",
        string talks = "Off",
        string terrain = "On",
        string controls = "Off",
        string log = "Off",
        string hint = " ") =>
        $"Forecast|‹|{forecast}|›|Damage and HP left|‹|{outcome}|›|Castle|‹|{castle}|›|Auto end turn|‹|{autoEnd}|›|Danger zone|‹|{danger}|›|Talk markers|‹|{talks}|›|Terrain window|‹|{terrain}|›|On-screen controls|‹|{controls}|›|Text speed|‹|{speed}|›|Font|‹|{font}|›|Text color|‹|{letters}|›|Conversation log|‹|{log}|›"
        + $"|Music|‹|{music}%|›|Sound effects|‹|{effects}%|›|Display|‹|{display}|›|{hint}";

    private static Color LetterColorIn(Node window) => LabelsIn(window).First().GetThemeColor("font_color");

    /// <summary>Changes the volumes and the window from an open menu of options, and leaves them as they were.</summary>
    private async Task CheckGeneralOptions(Device device, Func<string, Task> choose, Func<ChoiceMenu> menu)
    {
        Check(TextIn(menu()) == OptionsText() && VolumeOf("Music") == 1 && VolumeOf("Effects") == 1);
        // Around at the end, and from there one step up.
        await choose("Music");
        Check(TextIn(menu()) == OptionsText(music: 0) && VolumeOf("Music") == 0 && VolumeOf("Effects") == 1);
        await device.Change(menu(), isNext: false);
        Check(TextIn(menu()) == OptionsText(music: 0));
        await device.Change(menu(), isNext: true);
        await choose("Music");
        Check(TextIn(menu()) == OptionsText(music: 20) && Math.Abs(VolumeOf("Music") - 0.2f) < 0.001);
        await choose("Sound effects");
        await device.Change(menu(), isNext: true);
        await device.Change(menu(), isNext: true);
        await device.Change(menu(), isNext: true);
        await device.Change(menu(), isNext: false);
        Check(TextIn(menu()) == OptionsText(music: 20, effects: 20) && Math.Abs(VolumeOf("Effects") - 0.2f) < 0.001);
        Check(GameSettings.Load() is { MusicVolume: 20, EffectsVolume: 20, IsFullScreen: false });
        await choose("Display");
        Check(TextIn(menu()) == OptionsText(music: 20, effects: 20, display: "Full screen") && GameSettings.Load().IsFullScreen);
        await device.Change(menu(), isNext: false);
        Check(!GameSettings.Load().IsFullScreen);

        // Left goes to the value before.
        await choose("Text speed");
        await device.Change(menu(), isNext: false);
        await device.Change(menu(), isNext: false);
        Check(GameSettings.Load().TextSpeed == TextSpeed.Slow);
        await device.Change(menu(), isNext: true);

        // What is on the screen changes too, and not only what opens later.
        var letters = LetterColorIn(menu());
        await choose("Text color");
        Check(TextIn(menu()) == OptionsText(music: 20, effects: 20, letters: "Black") && GameSettings.Load().Letters == LetterColor.Black);
        Check(LetterColorIn(menu()) != letters);
        await device.Change(menu(), isNext: false);
        Check(GameSettings.Load().Letters == LetterColor.White && LetterColorIn(menu()) == letters);

        // As when the game opens again.
        foreach (var bus in new[] { "Music", "Effects" })
        {
            AudioServer.SetBusVolumeLinear(AudioServer.GetBusIndex(bus), 1);
        }

        GameSettings.Load().Apply();
        Check(Math.Abs(VolumeOf("Music") - 0.2f) < 0.001 && Math.Abs(VolumeOf("Effects") - 0.2f) < 0.001);
        foreach (var name in new[] { "Music", "Sound effects" })
        {
            await choose(name);
            for (var i = 0; i < 8; i++)
            {
                await device.Change(menu(), isNext: true);
            }
        }

        // There is nothing above.
        Check(TextIn(menu()) == OptionsText() && VolumeOf("Music") == 1 && VolumeOf("Effects") == 1);
    }

    /// <summary>Changing the display from the map leaves the menu where it can be seen, even if the screen has another shape.</summary>
    private async Task CheckOptionsInAnotherSize()
    {
        GetWindow().Size = new Vector2I(900, 900);
        await OpenGame();
        var keyboard = new Keyboard(this);
        _map.Cursor.PlaceAt(new Vector2I(56, 15));
        await Frames(60);
        await keyboard.OpenMapMenu();
        await keyboard.ChooseOption("Options");
        var before = OpenedMenu.GetGlobalRect();
        GetWindow().Size = new Vector2I(1280, 720);
        await Frames(2);
        var screen = ScreenNow;
        Check(!screen.Encloses(before), "The menu was in a place that this size does not have");
        Check(screen.Encloses(OpenedMenu.GetGlobalRect()), $"The options at {OpenedMenu.GetGlobalRect()} in {screen}");
        await keyboard.Back();
        Check(MenuText == MapMenu);
    }

    /// <summary>The game opens with whatever the file of the options has.</summary>
    private async Task CheckDamagedSettings()
    {
        // The engine says what is wrong with a file, but tools/check_game.py would take it for an error of the game.
        Engine.PrintErrorMessages = false;
        try
        {
            foreach (var text in new[]
                {
                    "", "[sound", "music=", "\0\u0001\uffff", "[sound]\nmusic=\"loud\"\neffects=[]\n[display]\nfull_screen=\"?\"\n",
                    "[display]\nfull_screen=\"false\"\n[forecast]\noutcome=\"false\"\n", "[display]\nfull_screen=7\n[forecast]\noutcome=[1]\n",
                    "[sound]\nmusic=-1\neffects=101\n[forecast]\nplace=7\noutcome={}\n[text]\nspeed=null\n",
                    "[sound]\nmusic=nan\neffects=1e99\n", "[text]\ncolor=\"Green\"\n", "[text]\ncolor=\"White, Black\"\nspeed=\"1, 2\"\n", "[turn]\nauto_end=\"true\"\n", "[turn]\nauto_end=1\n", "[map]\ndanger_zone=\"true\"\n", "[map]\ndanger_zone=1\n", "[map]\ntalk_marks=\"true\"\n", "[map]\ntalk_marks=1\n", "[map]\nterrain_window=\"false\"\n", "[map]\nterrain_window=0\n", "[text]\ncolor=1\nspeed=\"0\"\n[castle]\nview=1\n",
                    "[turn]\nauto_end_seconds=-1\n", "[turn]\nauto_end_seconds=4\n", "[turn]\nauto_end_seconds=\"1\"\n", "[turn]\nauto_end_seconds=0.5\n", "[turn]\nauto_end_seconds=false\n",
                    "[text]\nfont=\"Gothic\"\n", "[text]\nfont=1\n",
                    "[text]\nconversation_log=\"true\"\n", "[text]\nconversation_log=1\n",
                })
            {
                await File.WriteAllTextAsync(ProjectSettings.GlobalizePath(SettingsFile), text);
                await OpenTitle();
                Check(VolumeOf("Music") == 1 && VolumeOf("Effects") == 1, $"The volumes with the options {text}");
                Check(
                    GameSettings.Load() is
                    {
                        MusicVolume: 100, EffectsVolume: 100, TextSpeed: TextSpeed.Normal, Letters: LetterColor.White, Font: TextFont.Modern, ForecastPlace: ForecastPlace.Side, CastleView: CastleView.Full,
                        ShowsOutcome: false, EndsTurnAlone: false, EndDelay: 2, ShowsDanger: false, ShowsTalks: false, ShowsTerrain: true, HasConversationLog: false, IsFullScreen: false,
                    },
                    $"The options {text}");
                var keyboard = new Keyboard(this);
                await keyboard.ChooseInTitle("Options");
                await keyboard.ChooseInTitle("Sound effects");
                Check(GameSettings.Load().EffectsVolume == 0, $"Saving over the options {text}");
            }

            // Those of an older version, without the newest option.
            await File.WriteAllTextAsync(
                ProjectSettings.GlobalizePath(SettingsFile), "[forecast]\nplace=\"Bottom\"\noutcome=true\n[text]\nspeed=\"Fast\"\n[turn]\nauto_end=true\n[map]\ndanger_zone=true\n[sound]\nmusic=30\n");
            Check(GameSettings.Load() is
            {
                ForecastPlace: ForecastPlace.Bottom, ShowsOutcome: true, TextSpeed: TextSpeed.Fast, MusicVolume: 30, EndsTurnAlone: true, EndDelay: 2, ShowsDanger: true, ShowsTalks: false,
                ShowsTerrain: true, Font: TextFont.Modern, HasConversationLog: false,
            });
            // What is damaged does not turn off the option next to it.
            await File.WriteAllTextAsync(ProjectSettings.GlobalizePath(SettingsFile), "[turn]\nauto_end=true\nauto_end_seconds=9\n");
            Check(GameSettings.Load() is { EndsTurnAlone: true, EndDelay: 2 });
        }
        finally
        {
            Engine.PrintErrorMessages = true;
            DeleteSettings();
            GameSettings.Load().Apply();
        }
    }
}
