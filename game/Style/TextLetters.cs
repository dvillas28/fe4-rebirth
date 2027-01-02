using Fe4.Game.Play;
using Godot;

namespace Fe4.Game.Style;

/// <summary>The letters for a text that is drawn line by line, as in the conversations and in the narration.</summary>
/// <param name="Edge">The color around them.</param>
/// <param name="EdgeSize">0 for none.</param>
public readonly record struct TextLetters(Font Font, int Size, Color Color, Color Edge, int EdgeSize)
{
    /// <summary>How far down the letters stand to be in the middle of a line.</summary>
    /// <param name="lineHeight">Of the whole line.</param>
    public float BaselineIn(float lineHeight) => (lineHeight - Font.GetHeight(Size)) / 2 + Font.GetAscent(Size);

    /// <param name="item">What is being drawn.</param>
    /// <param name="place">Where the first letter stands.</param>
    public void Draw(CanvasItem item, string line, Vector2 place)
    {
        line = LabelText.LineFor(Font, line);
        if (line.Length == 0)
        {
            return;
        }

        if (EdgeSize > 0)
        {
            item.DrawStringOutline(Font, place, line, fontSize: Size, size: EdgeSize, modulate: Edge);
        }

        item.DrawString(Font, place, line, fontSize: Size, modulate: Color);
    }
}
