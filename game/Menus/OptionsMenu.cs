using Fe4.Game.Play;
using Fe4.Game.Style;

namespace Fe4.Game.Menus;

/// <summary>What the player can change, for the title and for the map.</summary>
public static class OptionsMenu
{
    private const int VolumeStep = 10;

    // All of them, which still fit in the lowest screen because nothing is above them. With the option of the controls, one
    // less, also while these are not there: a key brings them back.
    internal const int Rows = 15;
    internal const int RowsAboveStrip = 14;

    /// <summary>Turning it on shows nothing by itself.</summary>
    internal const string DangerHint = "F, Back or a wheel click shows it or marks an enemy";

    /// <summary>The same: its button only appears in the events.</summary>
    internal const string LogHint = "H, Y or Log shows what was said in an event";

    /// <summary>
    /// Returns the menu with what is chosen now. Choosing an option goes to its next value, and around at the end. Left and right
    /// go to the one before or after. Each change is applied and saved at once.
    /// </summary>
    /// <param name="selected">The option marked at first.</param>
    /// <param name="style">What changes at once with the letters and their color.</param>
    /// <param name="reopen">Shows the menu again with the option at this place marked, because its texts have changed.</param>
    /// <param name="visibleRows">See <see cref="ChoiceMenu"/>.</param>
    /// <param name="scrolled">See <see cref="ChoiceMenu"/>.</param>
    public static ChoiceMenu Create(
        GameSettings settings, WindowStyle? style, int selected, Action<int> reopen, int visibleRows = Rows, int scrolled = 0)
    {
        List<Choice> choices = [];
        // First what changes the battle, then the texts, the sound and the screen.
        Add("Forecast", settings.ForecastPlace == ForecastPlace.Side ? "At the side" : "At the bottom",
            step => settings.ForecastPlace = Next(settings.ForecastPlace, step));
        Add("Damage and HP left", settings.ShowsOutcome ? "On" : "Off", _ => settings.ShowsOutcome = !settings.ShowsOutcome);
        Add("Castle", settings.CastleView == CastleView.Full ? "Full screen" : "Over the map",
            step => settings.CastleView = Next(settings.CastleView, step));
        Add("Auto end turn", settings switch
        {
            { EndsTurnAlone: false } => "Off",
            { EndDelay: 0 } => "At once",
            _ => $"After {settings.EndDelay} s",
        }, step => ChangeEndOfTurn(settings, step));
        Add("Danger zone", settings.ShowsDanger ? "On" : "Off", _ => settings.ShowsDanger = !settings.ShowsDanger, hint: DangerHint);
        Add("Talk markers", settings.ShowsTalks ? "On" : "Off", _ => settings.ShowsTalks = !settings.ShowsTalks);
        Add("Terrain window", settings.ShowsTerrain ? "On" : "Off", _ => settings.ShowsTerrain = !settings.ShowsTerrain);
        Add("On-screen controls", settings.ShowsControls ? "On" : "Off", _ => settings.ShowsControls = !settings.ShowsControls);
        Add("Text speed", settings.TextSpeed.ToString(), step => settings.TextSpeed = Next(settings.TextSpeed, step));
        Add("Font", settings.Font.ToString(), step =>
        {
            settings.Font = Next(settings.Font, step);
            style?.UseFont(settings.Font);
        });
        Add("Text color", settings.Letters.ToString(), step =>
        {
            settings.Letters = Next(settings.Letters, step);
            style?.UseLetters(settings.Letters);
        });
        Add("Conversation log", settings.HasConversationLog ? "On" : "Off", _ => settings.HasConversationLog = !settings.HasConversationLog, hint: LogHint);
        AddVolume("Music", settings.MusicVolume, volume => settings.MusicVolume = volume);
        AddVolume("Sound effects", settings.EffectsVolume, volume => settings.EffectsVolume = volume);
        Add("Display", settings.IsFullScreen ? "Full screen" : "Window", _ =>
        {
            settings.IsFullScreen = !settings.IsFullScreen;
            // Only here: the player may have changed the window in another way.
            settings.ApplyDisplay();
        });
        return new ChoiceMenu(choices, selected, visibleRows: visibleRows, scrolled: scrolled) { SelectionSound = "menu-switch" };

        void AddVolume(string name, int volume, Action<int> change) => Add(
            name,
            $"{volume}%",
            step => change(Math.Clamp(volume + step * VolumeStep, 0, GameSettings.FullVolume)),
            () => change(volume == GameSettings.FullVolume ? 0 : Math.Min(volume + VolumeStep, GameSettings.FullVolume)),
            end: volume == 0 ? -1 : volume == GameSettings.FullVolume ? 1 : 0);

        void Add(string name, string value, Action<int> change, Action? choose = null, string? hint = null, int end = 0)
        {
            var place = choices.Count;
            choices.Add(new Choice(name, () => Do(choose ?? (() => change(1))), value)
            {
                Change = step => Do(() => change(step)),
                Hint = hint,
                End = end,
            });

            void Do(Action action)
            {
                action();
                settings.ApplyVolumes();
                settings.Save();
                reopen(place);
            }
        }
    }

    /// <summary>Goes through never, at once, and after each number of seconds.</summary>
    private static void ChangeEndOfTurn(GameSettings settings, int step)
    {
        const int values = GameSettings.LongestEndDelay + 2;
        var value = ((settings.EndsTurnAlone ? settings.EndDelay + 1 : 0) + step + values) % values;
        settings.EndsTurnAlone = value > 0;
        if (settings.EndsTurnAlone)
        {
            settings.EndDelay = value - 1;
        }
    }

    private static T Next<T>(T value, int step)
        where T : struct, Enum
    {
        var values = Enum.GetValues<T>();
        return values[(Array.IndexOf(values, value) + step + values.Length) % values.Length];
    }
}
