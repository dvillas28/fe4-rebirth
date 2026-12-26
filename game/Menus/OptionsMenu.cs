using Fe4.Game.Play;

namespace Fe4.Game.Menus;

/// <summary>What the player can change, for the title and for the map.</summary>
public static class OptionsMenu
{
    /// <summary>Returns the menu with what is chosen now. Choosing an option changes it and saves it at once.</summary>
    /// <param name="selected">The option marked at first.</param>
    /// <param name="reopen">Shows the menu again with the option at this place marked, because its texts have changed.</param>
    public static ChoiceMenu Create(GameSettings settings, int selected, Action<int> reopen)
    {
        return new ChoiceMenu(
            [
                Option(
                    0,
                    "Forecast",
                    settings.ForecastPlace == ForecastPlace.Side ? "At the side" : "At the bottom",
                    () => settings.ForecastPlace =
                        settings.ForecastPlace == ForecastPlace.Side ? ForecastPlace.Bottom : ForecastPlace.Side),
                Option(
                    1, "Damage and HP left", settings.ShowsOutcome ? "On" : "Off", () => settings.ShowsOutcome = !settings.ShowsOutcome),
                Option(
                    2,
                    "Castle",
                    settings.CastleView == CastleView.Full ? "Full screen" : "Over the map",
                    () => settings.CastleView = settings.CastleView == CastleView.Full ? CastleView.Window : CastleView.Full),
                Option(
                    3,
                    "Text speed",
                    settings.TextSpeed.ToString(),
                    () => settings.TextSpeed = settings.TextSpeed switch
                    {
                        TextSpeed.Slow => TextSpeed.Normal,
                        TextSpeed.Normal => TextSpeed.Fast,
                        _ => TextSpeed.Slow,
                    }),
            ],
            selected)
        { SelectionSound = "menu-switch" };

        Choice Option(int place, string name, string value, Action change) => new(
            name,
            () =>
            {
                change();
                settings.Save();
                reopen(place);
            },
            value);
    }
}
