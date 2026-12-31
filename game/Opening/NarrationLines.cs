using Fe4.Core.Data;
using Fe4.Game.Play;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Opening;

/// <summary>
/// The two lines of the narrator, with the letters of the conversations. They go over what <see cref="NarrationPainter"/> paints, at the
/// resolution of the screen, and go up behind the edge of the text.
/// </summary>
public partial class NarrationLines : Control
{
    // In pixels of the original. With those of the usual size, the letters are as large as in the conversations.
    private const int LargestLetters = 10;

    // What surrounds the letters. The lines start a little before them, so that it is not cut.
    private const int EdgeSize = 2;

    private readonly NarrationTimeline _timeline = null!;
    private readonly WorldMapBox _box = null!;
    private readonly LetterPalette _colors = null!;

    // Everything that each line gets to say.
    private readonly string[] _texts = [];

    // How many units of the interface each pixel of the original takes, and how many of the screen's.
    private float _unit;
    private int _scale;
    private int _size;

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private NarrationLines()
    {
    }

    /// <param name="width">That of the picture of the box.</param>
    /// <param name="font">With all the letters of the narration.</param>
    public NarrationLines(NarrationTimeline narration, WorldMapBox box, int width, Font font)
    {
        (_timeline, _box, Font, _colors) = (narration, box, font, LetterPalette.Original(box.Text));
        // The same margin at both sides.
        Room = width - 2 * (box.TextX - box.X);
        _texts = [.. narration.Lines.Distinct()];
        ClipContents = true;
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = LabelText.FilterFor(font);
    }

    internal Font Font { get; } = null!;

    /// <summary>How long a line can be, in pixels of the original.</summary>
    internal int Room { get; }

    /// <summary>How much the letters of the original are scaled, because the box can have pixels of another size.</summary>
    internal float Stretch => _unit / OriginalFont.PixelOf(Font);

    /// <summary>The letters as they are now, which get dark with the rest of the screen.</summary>
    internal TextLetters Letters
    {
        get
        {
            var light = (float)_timeline.Brightness / WorldMapData.Brightest;
            return new(Font, _size, Lit(_colors.Letters), Lit(_colors.Edge ?? Colors.Black), Mathf.RoundToInt(EdgeSize * _unit));

            Color Lit(Color color) => new(color.R * light, color.G * light, color.B * light);
        }
    }

    /// <param name="grid">That of the picture behind.</param>
    /// <param name="screen">Where the original's screen starts in it, in its pixels.</param>
    public void Place(PixelGrid grid, Vector2 screen)
    {
        var unit = grid.ToItem.Scale.X;
        if (unit != _unit || grid.Scale != _scale)
        {
            (_unit, _scale) = (unit, grid.Scale);
            _size = LargestThatFits();
        }

        Position = grid.ToItem * (screen + new Vector2(_box.TextX - EdgeSize, _box.TextY));
        Size = new Vector2(Room + 2 * EdgeSize, NarrationText.LineCount * _box.LineHeight) * unit;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_timeline.Text is not { } text)
        {
            return;
        }

        var letters = Letters;
        if (LabelText.IsOriginal(Font))
        {
            DrawOriginal(letters, text);
            return;
        }

        for (var i = 0; i < NarrationText.LineCount; i++)
        {
            var y = (i * _box.LineHeight - text.Scrolled) * _unit + letters.BaselineIn(_box.LineHeight * _unit);
            // On a whole pixel of the screen, so that they are sharp.
            letters.Draw(this, text.Lines[i], new Vector2(EdgeSize * _unit, Mathf.Round(y * _scale / _unit) * _unit / _scale));
        }
    }

    /// <summary>On the pixels of the box and in the lines of the original, where its letters always fit.</summary>
    private void DrawOriginal(TextLetters letters, NarrationText text)
    {
        var pixel = OriginalFont.PixelOf(Font);
        DrawSetTransform(Vector2.Zero, 0, Vector2.One * Stretch);
        for (var i = 0; i < NarrationText.LineCount; i++)
        {
            letters.Draw(this, text.Lines[i], new Vector2(EdgeSize, i * _box.LineHeight - text.Scrolled + OriginalFont.BaselineOf(Font)) * pixel);
        }

        DrawSetTransform(Vector2.Zero);
    }

    /// <summary>The same for all the texts, so that it does not change from one to the next. The original's letters are narrower.</summary>
    private int LargestThatFits()
    {
        // What is lost by dividing must not take one away.
        var size = (int)(LargestLetters * _unit + 0.01f);
        while (size > 1 && _texts.Any(text => Font.GetStringSize(LabelText.LineFor(Font, text), fontSize: size).X > Room * _unit))
        {
            size--;
        }

        return size;
    }
}
