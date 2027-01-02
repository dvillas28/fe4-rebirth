using Fe4.Core.Data;

namespace Fe4.Game.Play;

/// <summary>The gaps with which the texts of the original adjust its letters, as characters of a line. No other letters have them.</summary>
public static class LetterGaps
{
    public const char OnePixel = '\u200A';
    public const char FourPixels = '\u2005';

    /// <summary>How many pixels each one takes.</summary>
    public static readonly IReadOnlyDictionary<char, int> Widths = new Dictionary<char, int> { [OnePixel] = 1, [FourPixels] = 4 };

    /// <summary>The one that a text asks for, or null if it asks for something else.</summary>
    public static char? Of(DialogueAction action) => action switch
    {
        DialogueAction.SpaceOnePixel => OnePixel,
        DialogueAction.SpaceFourPixels => FourPixels,
        _ => null,
    };

    /// <summary>What the text says, for letters that do not need to be adjusted.</summary>
    public static string Without(string text) => string.Concat(text.Where(letter => !Widths.ContainsKey(letter)));
}
