using Godot;

namespace Fe4.Game.Style;

/// <summary>
/// The style of the window that asks for the ROMs. There is nothing of the original yet, so the project draws its own frame and
/// backgrounds, in the line of those of <see cref="WindowStyle"/>. They are made of the formulas below, and not of the original's
/// pictures.
/// </summary>
public static class SetupStyle
{
    /// <summary>The style of what has the message, which can be longer than its place.</summary>
    public const string Message = "SetupMessage";

    /// <summary>The same while the keys scroll it.</summary>
    public const string FocusedMessage = "FocusedSetupMessage";

    // In the pixels of a drawing, which look as large as the original's.
    private const int Border = 8;
    private const int Pattern = 24;
    private const int Cut = 5;
    private const int BackdropPattern = 32;

    private const int Padding = 28;
    private const int FieldBorder = 3;
    private const int FieldPadding = 10;

    private static readonly Color Ink = new("#1d1712");
    private static readonly Color Gold = new("#dca92c");
    private static readonly Color Shine = new("#f7de86");
    internal static readonly Color Paper = new("#b7b29f");
    internal static readonly Color Grain = new("#aca58e");
    private static readonly Color Field = new("#e2dcc6");
    private static readonly Color Night = new("#16242b");
    private static readonly Color Weave = new("#1c3037");
    private static readonly Color Blue = new("#3b56a8");
    private static readonly Color BrightBlue = new("#5270c8");

    /// <summary>What is behind the window, over the whole screen.</summary>
    public static StyleBox Backdrop() => new FrameBox(Draw(BackdropPattern, BackdropAt), 0);

    public static Theme Create(LetterColor letters)
    {
        var frame = new FrameBox(Draw(2 * Border + Pattern, FrameAt), Border);
        frame.SetContentMarginAll(Padding);
        var theme = WindowStyle.ThemeWith(frame);
        (letters == LetterColor.Black ? LetterPalette.Dark(Ink) : LetterPalette.Light(Colors.White, Ink)).PutIn(theme);
        AddField(theme);
        AddButtons(theme);
        AddProgress(theme);
        // Around a message that is longer than its place, and outside of it, so that it covers no letter.
        var around = Box(Colors.Transparent, Gold);
        around.SetContentMarginAll(0);
        around.SetExpandMarginAll(2 * FieldBorder);
        AddPanel(Message, new StyleBoxEmpty());
        AddPanel(FocusedMessage, around);
        return theme;

        void AddPanel(string name, StyleBox box)
        {
            theme.SetTypeVariation(name, nameof(PanelContainer));
            theme.SetStylebox("panel", name, box);
        }
    }

    private static void AddField(Theme theme)
    {
        const string field = nameof(LineEdit);
        theme.SetStylebox("normal", field, Box(Field, Ink));
        theme.SetStylebox("read_only", field, Box(Field, Ink));
        // It goes over the other one.
        theme.SetStylebox("focus", field, Box(Colors.Transparent, Gold));
        foreach (var name in new[] { "font_color", "font_uneditable_color", "caret_color", "clear_button_color", "clear_button_color_pressed" })
        {
            theme.SetColor(name, field, Ink);
        }

        theme.SetColor("selection_color", field, new Color(BrightBlue, 0.5f));
        theme.SetColor("font_selected_color", field, Ink);
        theme.SetFontSize("font_size", field, WindowStyle.SmallText);
    }

    private static void AddButtons(Theme theme)
    {
        const string button = nameof(Button);
        theme.SetStylebox("normal", button, Box(Blue, Ink));
        theme.SetStylebox("hover", button, Box(BrightBlue, Ink));
        theme.SetStylebox("pressed", button, Box(Blue.Darkened(0.3f), Ink));
        theme.SetStylebox("disabled", button, Box(Blue.Lerp(Paper, 0.6f), Ink));
        theme.SetStylebox("focus", button, Box(Colors.Transparent, Gold));
        foreach (var name in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color", "font_hover_pressed_color" })
        {
            theme.SetColor(name, button, Colors.White);
        }

        theme.SetColor("font_disabled_color", button, Ink);
        theme.SetFontSize("font_size", button, WindowStyle.SmallText);
    }

    private static void AddProgress(Theme theme)
    {
        const string bar = nameof(ProgressBar);
        theme.SetStylebox("background", bar, Box(Field, Ink));
        theme.SetStylebox("fill", bar, Box(Gold, Ink));
        theme.SetColor("font_color", bar, Ink);
        theme.SetFontSize("font_size", bar, WindowStyle.SmallText);
    }

    private static StyleBoxFlat Box(Color background, Color border)
    {
        var box = new StyleBoxFlat { BgColor = background, BorderColor = border, AntiAliasing = false };
        box.SetBorderWidthAll(FieldBorder);
        box.SetContentMarginAll(FieldPadding);
        return box;
    }

    private static ImageTexture Draw(int size, Func<int, int, Color> colorAt)
    {
        using var image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                image.SetPixel(x, y, colorAt(x, y));
            }
        }

        return ImageTexture.CreateFromImage(image);
    }

    /// <summary>A line of gold between two of ink, with all the corners cut, around a paper with a grain.</summary>
    private static Color FrameAt(int x, int y)
    {
        const int last = 2 * Border + Pattern - 1;
        var (left, top) = (Math.Min(x, last - x), Math.Min(y, last - y));
        // How far it is from the edge, which goes across the corners.
        return Math.Min(Math.Min(left, top), left + top - Cut) switch
        {
            < 0 => Colors.Transparent,
            0 => Ink,
            1 => x + y < last ? Shine : Gold,
            2 => Gold,
            3 => Ink,
            _ => IsGrain(x - Border, y - Border) ? Grain : Paper,
        };
    }

    /// <summary>Short strokes that go up to the right, in rows that alternate.</summary>
    private static bool IsGrain(int x, int y)
    {
        var along = Mathf.PosMod(x + y, 12);
        var row = Mathf.PosMod(x - y, Pattern) / 4;
        return Mathf.PosMod(x - y, 4) == 0 && Mathf.PosMod(along + row % 2 * 6, 12) < 6;
    }

    /// <summary>Diamonds with a smaller one inside.</summary>
    private static Color BackdropAt(int x, int y)
    {
        const int half = BackdropPattern / 2;
        var distance = Math.Abs(x - half) + Math.Abs(y - half);
        return distance is half or half - 1 or 5 or 0 ? Weave : Night;
    }
}
