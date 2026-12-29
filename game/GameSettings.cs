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
    private const string LettersKey = "color";
    private const string SoundSection = "sound";
    private const string MusicKey = "music";
    private const string EffectsKey = "effects";
    private const string DisplaySection = "display";
    private const string FullScreenKey = "full_screen";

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

    public TextSpeed TextSpeed { get; set; } = TextSpeed.Normal;

    public LetterColor Letters { get; set; } = LetterColor.White;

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

        if (Enum.TryParse<LetterColor>(file.GetValue(TextSection, LettersKey, "").AsString(), out var letters) && Enum.IsDefined(letters))
        {
            settings.Letters = letters;
        }

        settings.ShowsOutcome = IsOn(file, Section, OutcomeKey);
        settings.MusicVolume = VolumeIn(file, MusicKey);
        settings.EffectsVolume = VolumeIn(file, EffectsKey);
        settings.IsFullScreen = IsOn(file, DisplaySection, FullScreenKey);
        return settings;
    }

    private static bool IsOn(ConfigFile file, string section, string key)
    {
        // Almost anything else would count as true, even the text "false".
        var value = file.GetValue(section, key, false);
        return value.VariantType == Variant.Type.Bool && value.AsBool();
    }

    private static int VolumeIn(ConfigFile file, string key)
    {
        // Anything that is not a number would count as 0, and the game would be silent.
        var value = file.GetValue(SoundSection, key, FullVolume);
        return value.VariantType == Variant.Type.Int && value.AsInt64() is >= 0 and <= FullVolume and var volume ? (int)volume : FullVolume;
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
        file.SetValue(TextSection, SpeedKey, TextSpeed.ToString());
        file.SetValue(TextSection, LettersKey, Letters.ToString());
        file.SetValue(SoundSection, MusicKey, MusicVolume);
        file.SetValue(SoundSection, EffectsKey, EffectsVolume);
        file.SetValue(DisplaySection, FullScreenKey, IsFullScreen);
        if (file.Save(_file) is var error && error != Error.Ok)
        {
            GD.PushWarning($"The options could not be saved in {ProjectSettings.GlobalizePath(_file)}: {error}. Check that the folder can be written.");
        }
    }
}
