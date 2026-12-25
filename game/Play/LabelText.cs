using System.Text;
using Godot;

namespace Fe4.Game.Play;

public static class LabelText
{
    /// <summary>Only add the fallback where needed. Godot counts its height even on lines written in English.</summary>
    public static Font FontFor(string text)
    {
        var primary = ThemeDB.FallbackFont;
        return text.EnumerateRunes().Any(rune => !Rune.IsControl(rune) && !primary.HasChar(rune.Value))
            ? GD.Load<FontVariation>("res://Fonts/WithJapanese.tres")
            : primary;
    }

    public static void SetGameText(this Label label, string text)
    {
        var font = FontFor(text);
        if (font != ThemeDB.FallbackFont)
        {
            label.AddThemeFontOverride("font", font);
        }
        else if (label.HasThemeFontOverride("font"))
        {
            label.RemoveThemeFontOverride("font");
        }

        label.Text = text;
    }
}
