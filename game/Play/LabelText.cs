using Godot;

namespace Fe4.Game.Play;

public static class LabelText
{
    /// <summary>Only add the fallback where needed. Godot counts its height even on lines written in English.</summary>
    public static void SetGameText(this Label label, string text)
    {
        var primary = ThemeDB.FallbackFont;
        if (text.EnumerateRunes().Any(rune => !primary.HasChar(rune.Value)))
        {
            label.AddThemeFontOverride("font", GD.Load<FontVariation>("res://Fonts/WithJapanese.tres"));
        }
        else if (label.HasThemeFontOverride("font"))
        {
            label.RemoveThemeFontOverride("font");
        }

        label.Text = text;
    }
}
