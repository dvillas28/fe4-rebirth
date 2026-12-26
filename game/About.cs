using Godot;

namespace Fe4.Game;

/// <summary>What the players need to tell us what they think of the game.</summary>
public static class About
{
    /// <summary>Where they write it. It works once the repository has this name and is public (DAN-126 and DAN-127).</summary>
    public const string FeedbackPage = "https://github.com/dvillas28/fe4-rebirth/issues";

    public static string Version => $"v{ProjectSettings.GetSetting("application/config/version").AsString()}";

    /// <summary>Opens an address in the player's browser. The tests use another one.</summary>
    internal static Func<string, Error> OpenPage { get; set; } = OS.ShellOpen;
}
