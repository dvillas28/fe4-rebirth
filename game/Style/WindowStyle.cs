using Fe4.Core.Data;
using Fe4.Game.Map;
using Fe4.Game.Menus;
using Godot;

namespace Fe4.Game.Style;

/// <summary>Each kind of window of the original that the game has.</summary>
public enum WindowLook
{
    /// <summary>Of the menus, and of what goes with them.</summary>
    Menu,

    /// <summary>Of who is under the cursor. It has the color of a side.</summary>
    Unit,
}

/// <summary>
/// How the windows of the game look: the borders, the backgrounds and the colors of the original, with the game's own letters. This is
/// the only place that says it. A window asks for one with <see cref="Play.GameWindow.SetLook"/>, and what it has inside
/// gets its colors from there, or names another of the styles below in its <c>ThemeTypeVariation</c>.
/// </summary>
public sealed class WindowStyle
{
    /// <summary>The style of the window itself.</summary>
    public const string Window = "GameWindow";

    /// <summary>The style of a text with less weight than the rest, such as the value of an option.</summary>
    public const string Dim = "DimLabel";

    /// <summary>The style of a text that says why something cannot be done.</summary>
    public const string Problem = "ProblemLabel";

    /// <summary>The style of a <see cref="PixelPanel"/> with one of the rows of a list.</summary>
    public const string Row = "ListRow";

    /// <summary>The same for the row that is chosen.</summary>
    public const string MarkedRow = "MarkedListRow";

    public const int SmallText = 22;
    public const int LargeText = 24;
    public const int TitleText = 26;

    // In pixels of the original. The shadow of the menus is at the right and below.
    private const int Padding = 7;
    private const int Shadow = 2;

    private const int OutlineSize = 6;
    private const int RowPadding = 3;
    private const int RowSide = 10;
    private const int HandDistance = 6;

    // The original has only one color of letters in each window, and no band, so these are the game's own.
    private static readonly Color DimLetters = new("#d6f7f7");
    private static readonly Color ProblemLetters = new("#ffe4a8");
    private static readonly Color Band = new("#21212959");

    private readonly Dictionary<(WindowLook, Allegiance?), Theme> _themes = [];

    /// <summary>Throws an <see cref="IOException"/> or <see cref="InvalidDataException"/> if the files are not usable.</summary>
    /// <param name="dataFolder">Where the extractor left its files.</param>
    public WindowStyle(string dataFolder)
    {
        var folder = Path.Combine(dataFolder, "windows");
        var icons = Path.Combine(dataFolder, "icons");
        var data = WindowData.Load(folder);
        // All of them now, so that a damaged file is known before playing.
        var hand = PictureFile.Load(IconData.PictureFile(icons, "hand"), new Vector2I(IconData.Size, IconData.Size));
        _themes.Add((WindowLook.Menu, null), MenuTheme(FrameOf("menu", null, new Vector2I(88, 56), Shadow), TextOf("menu"), hand));
        foreach (var side in Enum.GetValues<Allegiance>())
        {
            _themes.Add((WindowLook.Unit, side), ThemeWith(FrameOf("unit", side, new Vector2I(40, 40), shadow: 0), TextOf("unit"), hasOutline: false));
        }

        FrameBox FrameOf(string name, Allegiance? side, Vector2I size, int shadow)
        {
            var color = side?.ToString().ToLowerInvariant() ?? WindowData.Plain;
            var picture = data.Pictures.FirstOrDefault(picture => picture.Name == name && picture.Colors.Contains(color))
                ?? throw Missing($"the window {name}-{color}");
            var frame = new FrameBox(PictureFile.Load(WindowData.PictureFile(folder, name, color), size), picture.Margin);
            frame.ContentMarginLeft = frame.ContentMarginTop = Padding * PixelGrid.PixelSize;
            frame.ContentMarginRight = frame.ContentMarginBottom = (Padding + shadow) * PixelGrid.PixelSize;
            return frame;
        }

        WindowText TextOf(string name) => data.Texts.FirstOrDefault(text => text.Name == name) ?? throw Missing($"the letters {name}");

        InvalidDataException Missing(string what) => new($"{folder} does not have {what}. Run the extractor again, as the README says.");
    }

    /// <param name="side">Whose window it is, only for the looks that have the color of a side.</param>
    public Theme ThemeOf(WindowLook look, Allegiance? side) => _themes[(look, side)];

    private static Theme MenuTheme(FrameBox frame, WindowText text, Texture2D hand)
    {
        var theme = ThemeWith(frame, text, hasOutline: true);
        AddLetters(Dim, DimLetters);
        AddLetters(Problem, ProblemLetters);
        AddRow(Row, new StyleBoxEmpty());
        AddRow(MarkedRow, new MarkBox(hand, Band));
        return theme;

        void AddLetters(string name, Color color)
        {
            theme.SetTypeVariation(name, nameof(Label));
            theme.SetColor("font_color", name, color);
        }

        void AddRow(string name, StyleBox box)
        {
            box.SetContentMarginAll(RowPadding);
            box.ContentMarginLeft = IconData.Size * PixelGrid.PixelSize + HandDistance;
            box.ContentMarginRight = RowSide;
            theme.SetTypeVariation(name, nameof(PanelContainer));
            theme.SetStylebox("panel", name, box);
        }
    }

    /// <param name="hasOutline">For light letters, which would be lost on a light background without it.</param>
    private static Theme ThemeWith(FrameBox frame, WindowText text, bool hasOutline)
    {
        var theme = new Theme();
        theme.SetTypeVariation(Window, nameof(PanelContainer));
        theme.SetStylebox("panel", Window, frame);
        theme.SetColor("font_color", nameof(Label), new Color(text.Stroke));
        if (hasOutline)
        {
            theme.SetColor("font_outline_color", nameof(Label), new Color(text.Outline));
            theme.SetConstant("outline_size", nameof(Label), OutlineSize);
        }

        return theme;
    }
}

public static class WindowStyles
{
    /// <summary>The style of the screens that a node is in, or null outside of them, as in the window that asks for the ROMs.</summary>
    internal static WindowStyle? Style(this Node node)
    {
        for (Node? owner = node; owner is not null; owner = owner.GetParent())
        {
            if (owner is GameScreens screens)
            {
                return screens.Style;
            }
        }

        return null;
    }
}
