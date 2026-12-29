using Godot;

namespace Fe4.Game.Style;

/// <summary>The colors of the letters on a window, and of the band behind the chosen row, which have to go together.</summary>
/// <param name="Edge">Around the letters, or null for none.</param>
public sealed record LetterPalette(Color Letters, Color? Edge, Color Dim, Color Problem, Color Band)
{
    private const int EdgeSize = 6;

    // The original has only one color of letters in each window, and no band, so these are the game's own.
    public static LetterPalette Light(Color letters, Color edge) =>
        new(letters, edge, new Color("#d6f7f7"), new Color("#ffe4a8"), new Color("#21212959"));

    public static LetterPalette Dark(Color letters) =>
        new(letters, null, new Color("#4a4238"), new Color("#7a120b"), new Color("#ffffff66"));

    /// <summary>Puts them in a theme. What is on the screen with it changes at once.</summary>
    public void PutIn(Theme theme)
    {
        foreach (var (name, color) in new[] { (nameof(Label), Letters), (WindowStyle.Dim, Dim), (WindowStyle.Problem, Problem) })
        {
            if (name != nameof(Label))
            {
                theme.SetTypeVariation(name, nameof(Label));
            }

            theme.SetColor("font_color", name, color);
        }

        theme.SetColor("font_outline_color", nameof(Label), Edge ?? Colors.Transparent);
        theme.SetConstant("outline_size", nameof(Label), Edge is null ? 0 : EdgeSize);
    }
}
