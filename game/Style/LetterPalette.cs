using Fe4.Core.Data;
using Godot;

namespace Fe4.Game.Style;

/// <summary>The colors of the letters on a window, and of the band behind the chosen row, which have to go together.</summary>
/// <param name="Edge">Around the letters, or null for none.</param>
/// <param name="Gain">Of what goes up.</param>
public sealed record LetterPalette(Color Letters, Color? Edge, Color Dim, Color Problem, Color Gain, Color Band)
{
    private const int EdgeSize = 6;

    // The original has only one color of letters in each window, and no band, so these are the game's own.
    public static LetterPalette Light(Color letters, Color edge) => new(
        letters, edge, new("#d6f7f7"), new("#ffe4a8"), new("#a8ffb0"), new("#21212959"));

    public static LetterPalette Dark(Color letters) =>
        new(letters, null, new("#342c23"), new("#640a05"), new("#063d14"), new("#ffffff66"));

    /// <summary>For the windows that say everything with the same letters: those of the original on their color.</summary>
    public static LetterPalette Original(WindowText text)
    {
        var letters = new Color(text.Stroke);
        return new(letters, new(text.Outline), letters, letters, letters, Colors.Transparent);
    }

    /// <summary>Puts them in a theme. What is on the screen with it changes at once.</summary>
    public void PutIn(Theme theme)
    {
        PutIn(theme, nameof(Label));
        foreach (var (name, color) in new[] { (WindowStyle.Dim, Dim), (WindowStyle.Problem, Problem), (WindowStyle.Gain, Gain) })
        {
            theme.SetTypeVariation(name, nameof(Label));
            theme.SetColor("font_color", name, color);
        }
    }

    /// <summary>Puts only the letters and their edge.</summary>
    /// <param name="name">The kind of label that has them.</param>
    public void PutIn(Theme theme, string name)
    {
        theme.SetColor("font_color", name, Letters);
        theme.SetColor("font_outline_color", name, Edge ?? Colors.Transparent);
        theme.SetConstant("outline_size", name, Edge is null ? 0 : EdgeSize);
    }
}
