using Godot;

namespace Fe4.Game;

public enum ForecastPlace
{
    /// <summary>Two windows on the side of the screen away from the target, as in the original.</summary>
    Side,

    /// <summary>A bar below the map.</summary>
    Bottom,
}

public enum CastleView
{
    /// <summary>A screen of its own with a seat for each character, as in the original.</summary>
    Full,

    /// <summary>A list over the map.</summary>
    Window,
}

/// <summary>How fast the letters of a conversation appear. The speeds are the original's.</summary>
public enum TextSpeed
{
    Slow,
    Normal,
    Fast,
}

/// <summary>What the player chose in the options. Whatever the original does not have starts off.</summary>
public sealed class GameSettings
{
    private const string Section = "forecast";
    private const string PlaceKey = "place";
    private const string OutcomeKey = "outcome";
    private const string CastleSection = "castle";
    private const string ViewKey = "view";
    private const string TextSection = "text";
    private const string SpeedKey = "speed";

    private readonly string _file;

    private GameSettings(string file) => _file = file;

    /// <summary>Where the game keeps them. The tests use another one.</summary>
    public static string DefaultFile { get; set; } = "user://settings.cfg";

    public ForecastPlace ForecastPlace { get; set; } = ForecastPlace.Side;

    /// <summary>Whether the forecast also tells the damage and the HP left.</summary>
    public bool ShowsOutcome { get; set; }

    public CastleView CastleView { get; set; } = CastleView.Full;

    public TextSpeed TextSpeed { get; set; } = TextSpeed.Normal;

    /// <summary>In the original's frames, of which there are 60 in a second.</summary>
    public int TicksPerCharacter => TextSpeed switch
    {
        TextSpeed.Slow => 6,
        TextSpeed.Fast => 1,
        _ => 3,
    };

    /// <summary>A missing or damaged file, or a value that is not known, leaves what it had by default.</summary>
    public static GameSettings Load()
    {
        var settings = new GameSettings(DefaultFile);
        using var file = new ConfigFile();
        if (file.Load(settings._file) != Error.Ok)
        {
            return settings;
        }

        if (Enum.TryParse<ForecastPlace>(file.GetValue(Section, PlaceKey, "").AsString(), out var place) && Enum.IsDefined(place))
        {
            settings.ForecastPlace = place;
        }

        if (Enum.TryParse<CastleView>(file.GetValue(CastleSection, ViewKey, "").AsString(), out var view) && Enum.IsDefined(view))
        {
            settings.CastleView = view;
        }

        if (Enum.TryParse<TextSpeed>(file.GetValue(TextSection, SpeedKey, "").AsString(), out var speed) && Enum.IsDefined(speed))
        {
            settings.TextSpeed = speed;
        }

        settings.ShowsOutcome = file.GetValue(Section, OutcomeKey, false).AsBool();
        return settings;
    }

    public void Save()
    {
        using var file = new ConfigFile();
        file.SetValue(Section, PlaceKey, ForecastPlace.ToString());
        file.SetValue(Section, OutcomeKey, ShowsOutcome);
        file.SetValue(CastleSection, ViewKey, CastleView.ToString());
        file.SetValue(TextSection, SpeedKey, TextSpeed.ToString());
        if (file.Save(_file) is var error && error != Error.Ok)
        {
            GD.PushWarning($"The options could not be saved in {ProjectSettings.GlobalizePath(_file)}: {error}. Check that the folder can be written.");
        }
    }
}
