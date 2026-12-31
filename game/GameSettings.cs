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

/// <summary>The color of the letters on a light background.</summary>
public enum LetterColor
{
    /// <summary>With a dark edge, as in the original's menus.</summary>
    White,

    Black,
}

/// <summary>With which letters the game writes.</summary>
public enum TextFont
{
    /// <summary>The game's own.</summary>
    Modern,

    Original,
}

/// <summary>What the player chose in the options. Whatever the original does not have starts off.</summary>
public sealed class GameSettings
{
    private const string Section = "forecast";
    private const string PlaceKey = "place";
    private const string OutcomeKey = "outcome";
    private const string CastleSection = "castle";
    private const string ViewKey = "view";
    private const string TurnSection = "turn";
    private const string AutoEndKey = "auto_end";
    private const string EndDelayKey = "auto_end_seconds";
    private const string MapSection = "map";
    private const string DangerKey = "danger_zone";
    private const string TalksKey = "talk_marks";
    private const string TerrainKey = "terrain_window";
    private const string ControlsKey = "on_screen_controls";
    private const string TextSection = "text";
    private const string SpeedKey = "speed";
    private const string LettersKey = "color";
    private const string FontKey = "font";
    private const string LogKey = "conversation_log";
    private const string SoundSection = "sound";
    private const string MusicKey = "music";
    private const string EffectsKey = "effects";
    private const string DisplaySection = "display";
    private const string FullScreenKey = "full_screen";

    /// <summary>The longest that the end of the turn can wait, in seconds.</summary>
    public const int LongestEndDelay = 3;

    private const int DefaultEndDelay = 2;

    /// <summary>The volume of the original, in percent.</summary>
    public const int FullVolume = 100;

    private readonly string _file;

    private GameSettings(string file) => _file = file;

    /// <summary>Where the game keeps them. The tests use another one.</summary>
    public static string DefaultFile { get; set; } = "user://settings.cfg";

    public ForecastPlace ForecastPlace { get; set; } = ForecastPlace.Side;

    /// <summary>Whether the forecast also tells the damage and the HP left.</summary>
    public bool ShowsOutcome { get; set; }

    public CastleView CastleView { get; set; } = CastleView.Full;

    /// <summary>Whether the turn ends by itself once nobody is left to act. The original only ends it from the menu.</summary>
    public bool EndsTurnAlone { get; set; }

    /// <summary>
    /// How many seconds the player has to keep a turn that is about to end by itself, up to <see cref="LongestEndDelay"/>. With 0 it
    /// ends at once, without telling.
    /// </summary>
    public int EndDelay { get; set; } = DefaultEndDelay;

    /// <summary>Whether the map can show every tile that the enemies can attack. The original only shows the range of one unit.</summary>
    public bool ShowsDanger { get; set; }

    /// <summary>Whether the map marks who can talk with whom. The original only tells it unit by unit.</summary>
    public bool ShowsTalks { get; set; }

    /// <summary>Whether the map tells the terrain under the cursor. The original does, and can stop too.</summary>
    public bool ShowsTerrain { get; set; } = true;

    /// <summary>Whether what each button does is always in sight. The original does not tell it.</summary>
    public bool ShowsControls { get; set; }

    public TextSpeed TextSpeed { get; set; } = TextSpeed.Normal;

    public LetterColor Letters { get; set; } = LetterColor.White;

    /// <summary>The history of Jugdral and the card of the chapter always have those of the original.</summary>
    public TextFont Font { get; set; } = TextFont.Modern;

    /// <summary>Whether the player can read again what was said in an event. The original cannot do it.</summary>
    public bool HasConversationLog { get; set; }

    /// <summary>From 0 to <see cref="FullVolume"/>.</summary>
    public int MusicVolume { get; set; } = FullVolume;

    /// <summary>From 0 to <see cref="FullVolume"/>.</summary>
    public int EffectsVolume { get; set; } = FullVolume;

    public bool IsFullScreen { get; set; }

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

        settings.ForecastPlace = ChoiceIn(file, Section, PlaceKey, settings.ForecastPlace);
        settings.CastleView = ChoiceIn(file, CastleSection, ViewKey, settings.CastleView);
        settings.TextSpeed = ChoiceIn(file, TextSection, SpeedKey, settings.TextSpeed);
        settings.Letters = ChoiceIn(file, TextSection, LettersKey, settings.Letters);
        settings.Font = ChoiceIn(file, TextSection, FontKey, settings.Font);
        settings.HasConversationLog = IsOn(file, TextSection, LogKey);
        settings.ShowsOutcome = IsOn(file, Section, OutcomeKey);
        settings.EndsTurnAlone = IsOn(file, TurnSection, AutoEndKey);
        settings.EndDelay = NumberIn(file, TurnSection, EndDelayKey, LongestEndDelay, settings.EndDelay);
        settings.ShowsDanger = IsOn(file, MapSection, DangerKey);
        settings.ShowsTalks = IsOn(file, MapSection, TalksKey);
        settings.ShowsTerrain = IsOn(file, MapSection, TerrainKey, settings.ShowsTerrain);
        settings.ShowsControls = IsOn(file, MapSection, ControlsKey);
        settings.MusicVolume = NumberIn(file, SoundSection, MusicKey, FullVolume, settings.MusicVolume);
        settings.EffectsVolume = NumberIn(file, SoundSection, EffectsKey, FullVolume, settings.EffectsVolume);
        settings.IsFullScreen = IsOn(file, DisplaySection, FullScreenKey);
        return settings;
    }

    private static T ChoiceIn<T>(ConfigFile file, string section, string key, T byDefault)
        where T : struct, Enum
    {
        // Enum.Parse would also take numbers and lists of names.
        var name = file.GetValue(section, key, "").AsString();
        return Enum.GetNames<T>().Contains(name) ? Enum.Parse<T>(name) : byDefault;
    }

    private static bool IsOn(ConfigFile file, string section, string key, bool byDefault = false)
    {
        // Almost anything else would count as true, even the text "false".
        var value = file.GetValue(section, key, byDefault);
        return value.VariantType == Variant.Type.Bool ? value.AsBool() : byDefault;
    }

    /// <summary>Returns a number from 0 to the largest.</summary>
    private static int NumberIn(ConfigFile file, string section, string key, int largest, int byDefault)
    {
        // Anything that is not a number would count as 0: the game would be silent, or a turn would end without telling.
        var value = file.GetValue(section, key, byDefault);
        return value.VariantType == Variant.Type.Int && value.AsInt64() is >= 0 and var number && number <= largest ? (int)number : byDefault;
    }

    /// <summary>Makes heard and seen what does not depend on a screen: the volumes and the size of the window.</summary>
    public void Apply()
    {
        ApplyVolumes();
        ApplyDisplay();
    }

    public void ApplyVolumes()
    {
        AudioServer.SetBusVolumeLinear(AudioServer.GetBusIndex("Music"), MusicVolume / (float)FullVolume);
        AudioServer.SetBusVolumeLinear(AudioServer.GetBusIndex("Effects"), EffectsVolume / (float)FullVolume);
    }

    public void ApplyDisplay()
    {
        var window = ((SceneTree)Engine.GetMainLoop()).Root;
        // A window that is only maximized stays so.
        if ((window.Mode is Window.ModeEnum.Fullscreen or Window.ModeEnum.ExclusiveFullscreen) != IsFullScreen)
        {
            window.Mode = IsFullScreen ? Window.ModeEnum.Fullscreen : Window.ModeEnum.Windowed;
        }
    }

    public void Save()
    {
        using var file = new ConfigFile();
        file.SetValue(Section, PlaceKey, ForecastPlace.ToString());
        file.SetValue(Section, OutcomeKey, ShowsOutcome);
        file.SetValue(CastleSection, ViewKey, CastleView.ToString());
        file.SetValue(TurnSection, AutoEndKey, EndsTurnAlone);
        file.SetValue(TurnSection, EndDelayKey, EndDelay);
        file.SetValue(MapSection, DangerKey, ShowsDanger);
        file.SetValue(MapSection, TalksKey, ShowsTalks);
        file.SetValue(MapSection, TerrainKey, ShowsTerrain);
        file.SetValue(MapSection, ControlsKey, ShowsControls);
        file.SetValue(TextSection, SpeedKey, TextSpeed.ToString());
        file.SetValue(TextSection, LettersKey, Letters.ToString());
        file.SetValue(TextSection, FontKey, Font.ToString());
        file.SetValue(TextSection, LogKey, HasConversationLog);
        file.SetValue(SoundSection, MusicKey, MusicVolume);
        file.SetValue(SoundSection, EffectsKey, EffectsVolume);
        file.SetValue(DisplaySection, FullScreenKey, IsFullScreen);
        if (file.Save(_file) is var error && error != Error.Ok)
        {
            GD.PushWarning($"The options could not be saved in {ProjectSettings.GlobalizePath(_file)}: {error}. Check that the folder can be written.");
        }
    }
}
