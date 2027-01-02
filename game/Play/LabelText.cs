using System.Text;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Play;

/// <summary>
/// The only place that chooses the letters of a text: the game's own, or those of the original if the player wants them. A label gets
/// its text from <see cref="SetGameText"/>, and what draws its own text asks for <see cref="FontFor"/> and <see cref="FilterFor"/>.
/// </summary>
public static class LabelText
{
    /// <summary>What marks a label that is never smoothed, whatever its letters are.</summary>
    public static readonly StringName KeepsFilter = "keeps_filter";

    /// <summary>Those of the original, or null while the game writes with its own.</summary>
    public static OriginalLetters? Original { get; private set; }

    /// <summary>
    /// The font of the original if it has all the letters of the text, and otherwise the game's own for the whole text, so that no
    /// letter is missing and no text has two kinds of letters.
    /// </summary>
    /// <param name="size">The one of the text. The letters of the original only have two, so they do not get to it exactly.</param>
    public static Font FontFor(string text, int size = WindowStyle.SmallText)
    {
        if (Original is null)
        {
            return OwnFontFor(text);
        }

        if (Original.FontFor(text, size) is { } font)
        {
            return font;
        }

        Lacking?.Invoke(text);
        return OwnFontFor(text);
    }

    /// <summary>For the checks: tells each text that has the game's own letters because the original lacks some.</summary>
    internal static event Action<string>? Lacking;

    /// <summary>How long a text can be with any number in it, because not all the digits of the original are as wide.</summary>
    /// <param name="text">With an 8 in the place of each digit.</param>
    public static float WidestOf(string text, int size = WindowStyle.SmallText) =>
        "0123456789".Select(digit => text.Replace('8', digit)).Max(each => FontFor(each, size).GetStringSize(each, fontSize: size).X);

    /// <summary>How the letters of a font have to be drawn: the pixels of the original, without smoothing them.</summary>
    public static CanvasItem.TextureFilterEnum FilterFor(Font font) =>
        IsOriginal(font) ? CanvasItem.TextureFilterEnum.Nearest : CanvasItem.TextureFilterEnum.Linear;

    /// <summary>A line of the original as a font has to write it: only its own letters are adjusted with <see cref="LetterGaps"/>.</summary>
    public static string LineFor(Font font, string line) => IsOriginal(font) ? line : LetterGaps.Without(line);

    public static bool IsOriginal(Font font) => font is FontFile { FixedSize: > 0 };

    public static void SetGameText(this Label label, string text)
    {
        var font = FontFor(text, label.GetThemeFontSize("font_size"));
        if (font != ThemeDB.FallbackFont)
        {
            label.AddThemeFontOverride("font", font);
        }
        else if (label.HasThemeFontOverride("font"))
        {
            label.RemoveThemeFontOverride("font");
        }

        if (!label.HasMeta(KeepsFilter))
        {
            label.TextureFilter = FilterFor(font);
        }

        label.Text = text;
    }

    /// <summary>Changes the letters of the game, also of the labels on the screen.</summary>
    /// <param name="original">Null for the game's own.</param>
    public static void Use(OriginalLetters? original)
    {
        if (Original != original)
        {
            Original = original;
            foreach (var label in ((SceneTree)Engine.GetMainLoop()).Root.FindChildren("*", nameof(Label), recursive: true, owned: false).Cast<Label>())
            {
                label.SetGameText(label.Text);
            }
        }
    }

    /// <summary>Only add the fallback where needed. Godot counts its height even on lines written in English.</summary>
    private static Font OwnFontFor(string text)
    {
        var primary = ThemeDB.FallbackFont;
        return LetterGaps.Without(text).EnumerateRunes().Any(rune => !Rune.IsControl(rune) && !primary.HasChar(rune.Value))
            ? GD.Load<FontVariation>("res://Fonts/WithJapanese.tres")
            : primary;
    }
}
