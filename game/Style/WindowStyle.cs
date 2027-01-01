using Fe4.Core.Data;
using Fe4.Game.Map;
using Fe4.Game.Menus;
using Fe4.Game.Play;
using Godot;

namespace Fe4.Game.Style;

/// <summary>Each kind of window of the original that the game has.</summary>
public enum WindowLook
{
    /// <summary>Of the menus, and of what goes with them.</summary>
    Menu,

    /// <summary>Of who is under the cursor. It has the color of a side.</summary>
    Unit,

    /// <summary>Of the terrain under the cursor. On a castle, it has the color of a side.</summary>
    Terrain,

    /// <summary>Of what each one says in a conversation.</summary>
    Dialogue,

    /// <summary>Of the experience that a unit gains. It has always the same height.</summary>
    Experience,

    /// <summary>Of what a fight gives or takes away. It has always the same height.</summary>
    FightNotice,

    /// <summary>Of a new level.</summary>
    Level,

    /// <summary>Of the name of a castle, in the color of its side. It has always the same height.</summary>
    CastleName,

    /// <summary>The band that says whose turn it is, in the color of its side. It has always the same height.</summary>
    Phase,

    /// <summary>Without a window: only buttons.</summary>
    Buttons,

    /// <summary>Of what fills the screen, on one of the original's. See <see cref="ScreenBackdrop"/>.</summary>
    Screen,

    /// <summary>The same on one that is too dark for the black letters, which are not for it.</summary>
    DarkScreen,

    /// <summary>The same for the saved games, whose drawing and rows are dark. Its letters are always white.</summary>
    Saves,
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

    /// <summary>The style of what a unit gained.</summary>
    public const string Gain = "GainLabel";

    /// <summary>The style of a <see cref="PixelPanel"/> that can be clicked. Its text has <see cref="ButtonText"/>.</summary>
    public const string Button = "GameButton";

    /// <summary>The same for a button with only an arrow.</summary>
    public const string NarrowButton = "NarrowGameButton";

    /// <summary>The same for the button that goes on.</summary>
    public const string MainButton = "MainGameButton";

    /// <summary>The style of a <see cref="PixelPanel"/> with the name of a button of the player. It is lower, and its text has the same style.</summary>
    public const string KeyCap = "KeyCap";

    public const string ButtonText = "ButtonLabel";
    public const string MainButtonText = "MainButtonLabel";

    /// <summary>The style of a <see cref="PixelPanel"/> with one of the rows of a list.</summary>
    public const string Row = "ListRow";

    /// <summary>The same for the row that is chosen.</summary>
    public const string MarkedRow = "MarkedListRow";

    /// <summary>The style of a <see cref="PixelPanel"/> inside a full screen, with the frame of the menus.</summary>
    public const string Inset = "InsetPanel";

    /// <summary>The style of a panel behind what is over a drawing, which has light places too. Only for a dark screen.</summary>
    public const string Plate = "DarkPlate";

    /// <summary>The style of what is behind one of every two rows of a table.</summary>
    public const string Stripe = "TableStripe";

    /// <summary>The style of the title of the saved games, which is always <see cref="SaveRowLines"/> high.</summary>
    public const string SaveTitle = "SaveTitle";

    /// <summary>The same for one of the saved games.</summary>
    public const string SaveRow = "SaveRow";

    /// <summary>The same for the one that is chosen.</summary>
    public const string MarkedSaveRow = "MarkedSaveRow";

    /// <summary>How high those are, in pixels of the original.</summary>
    public const int SaveRowLines = 32;

    /// <summary>How much is seen of a row with something that cannot be done, or not as with the others.</summary>
    public const float DimmedRow = 0.75f;

    public const int FightText = 20;
    public const int SmallText = 22;
    public const int LargeText = 24;
    public const int TitleText = 26;
    public const int PhaseText = 34;

    // In pixels of the original. The shadow of the menus is at the right and below.
    private const int Padding = 7;
    private const int InsetSide = 8;
    private const int InsetPadding = 4;

    // All that its corners need, so that one with a single line of text keeps them whole.
    private const int InsetCorner = 12;
    private const int Shadow = 2;

    // Of the windows that are always as high as in the original, where the text is only in the middle.
    private const int StripSide = 9;
    private const int StripPadding = 3;
    private const int Corner = 16;

    // The colors of the armies in a fight that the buttons have: the player's, and the light one.
    private const string MainButtonColor = "6";
    private const string ButtonColor = "4";
    private const int ButtonSide = 8;
    private const int NarrowButtonSide = 5;
    private const int ButtonPadding = 3;
    private const int NarrowButtonPadding = 2;
    private const int NamePadding = 1;
    private const int KeyCapSide = 4;

    private const int LabelCorner = 4;
    private static readonly Rect2I LabelInFight = new(12, 1, 64, 14);

    // The band of the menus could not be seen on a dark screen.
    private static readonly Color LightBand = new("#ffffff40");
    private static readonly Color PlateColor = new("#00000090");

    // Of the frames of the saved games, whose middle repeats. The rest is as the extractor found it.
    private const int SaveRowStart = 32;
    private const int SaveRowPart = 32;
    private const int SaveRowEnd = 24;
    private const int SaveRowSide = 12;
    private static readonly Color MarkedSaveRowLight = new(1.6f, 1.6f, 1.5f);

    private const int StripeSide = 12;

    private const int SmallIcon = 8;

    private const int RowPadding = 3;
    private const int RowSide = 10;
    private const int HandDistance = 6;

    /// <summary>Where the text of a row starts, after the hand.</summary>
    public const int RowStart = IconData.Size * PixelGrid.PixelSize + HandDistance;

    private readonly string _folder;
    private readonly WindowData _data;
    private readonly Dictionary<(WindowLook, Allegiance?), Theme> _themes = [];
    private readonly Theme[] _fights;
    private readonly Texture2D[] _emblems;
    private readonly Texture2D _hand;
    private readonly OriginalLetters _original;

    // The menus have either. The rest have always the same, which are those that are read best on their color.
    private readonly LetterPalette _white;
    private readonly LetterPalette _black;

    /// <summary>Throws an <see cref="IOException"/> or <see cref="InvalidDataException"/> if the files are not usable.</summary>
    /// <param name="dataFolder">Where the extractor left its files.</param>
    public WindowStyle(string dataFolder)
    {
        _folder = Path.Combine(dataFolder, "windows");
        var icons = Path.Combine(dataFolder, "icons");
        _data = WindowData.Load(_folder);
        // All of them now, so that a damaged file is known before playing.
        _hand = PictureFile.Load(IconData.PictureFile(icons, "hand"), new Vector2I(IconData.Size, IconData.Size));
        (Next, NextInConversation) = (Arrow("next"), Arrow("next-conversation"));
        (Avoid, Recovery) = (Icon("avoid"), Icon("recovery"));
        (EmptyGauge, FullGauge) = (Load("gauge-empty", new(24, 8)), Load("gauge-full", new(24, 8)));
        (EmptyFallingGauge, FullFallingGauge) = (Load("gauge-empty", new(24, 8), "falling"), Load("gauge-full", new(24, 8), "falling"));
        (TailUp, TailDown) = (Load("dialogue-tail-up", new(16, 16)), Load("dialogue-tail-down", new(16, 16)));
        _emblems = [.. _data.Armies.Select(army => Load("emblem", new(24, 32), $"{army.Emblem}"))];
        var menu = TextOf("menu");
        _white = LetterPalette.Light(new Color(menu.Stroke), new Color(menu.Outline));
        _black = LetterPalette.Dark(new Color(TextOf("unit").Stroke));

        Add(WindowLook.Menu, null, MenuFrame(null), _white);
        Add(WindowLook.Terrain, null, FrameLikeMenu("terrain", null), _white);
        Add(WindowLook.Buttons, null, new StyleBoxEmpty(), _white);
        _original = new OriginalLetters(Path.Combine(dataFolder, "letters"));
        Screens = new ScreenPictures(Path.Combine(dataFolder, "screens"));
        var inset = WithPadding(new FrameBox(Load("menu", new(88, 56)), InsetCorner), InsetPadding, Shadow);
        inset.ContentMarginLeft = inset.ContentMarginRight = InsetSide * PixelGrid.PixelSize;
        foreach (var look in new[] { WindowLook.Screen, WindowLook.DarkScreen })
        {
            Add(look, null, new StyleBoxEmpty(), _white);
            var screen = _themes[(look, null)];
            screen.SetTypeVariation(Inset, nameof(PanelContainer));
            screen.SetStylebox("panel", Inset, inset);
        }

        var dark = _themes[(WindowLook.DarkScreen, null)];
        AddRows(dark, _white with { Band = LightBand });
        dark.SetTypeVariation(Plate, nameof(PanelContainer));
        dark.SetStylebox("panel", Plate, new StyleBoxFlat { BgColor = PlateColor });
        Add(WindowLook.Saves, null, new StyleBoxEmpty(), _white);
        AddSaveRows(_themes[(WindowLook.Saves, null)]);
        Add(WindowLook.Dialogue, null, new FrameBox(Load("dialogue", new(64, 64)), Corner), LetterPalette.Original(TextOf("dialogue")));
        using var parchment = LoadImage("experience", new(80, 56));
        Add(WindowLook.Level, null, WithPadding(new FrameBox(ImageTexture.CreateFromImage(parchment), Corner), Padding, 0), _black);
        // Dark, as in the original, but without its light edge, which blurs them when the window is small.
        Add(WindowLook.Experience, null, Strip(parchment, 24, "experience"), _black);
        Add(WindowLook.FightNotice, null, Strip(parchment, 32, "fight-notice"), _black);
        foreach (var side in Enum.GetValues<Allegiance>())
        {
            Add(WindowLook.Menu, side, MenuFrame(side), _white);
            Add(WindowLook.Terrain, side, FrameLikeMenu("terrain", side), _white);
            Add(WindowLook.Unit, side, WithPadding(new FrameBox(Load("unit", new(40, 40), ColorOf(side)), Corner), Padding, 0), _black);
            Add(WindowLook.CastleName, side, Strip(LoadImage("menu", new(88, 56), ColorOf(side)), 32, "castle-name"), _white);
            // It lets the map be seen through it.
            var band = FrameBox.Strip(Enlarged(LoadImage("phase", new(56, 24), ColorOf(side)), 48), 0, new Color(1, 1, 1, 0.5f));
            Add(WindowLook.Phase, side, band, LetterPalette.Original(TextOf($"phase-{ColorOf(side)}")));
        }

        foreach (var look in new[] { WindowLook.Menu, WindowLook.Buttons, WindowLook.Screen, WindowLook.DarkScreen, WindowLook.Saves })
        {
            var theme = _themes[(look, null)];
            AddLabel(theme, Button, ButtonText, ButtonColor, new(ButtonSide, ButtonPadding));
            AddLabel(theme, NarrowButton, ButtonText, ButtonColor, new(NarrowButtonSide, NarrowButtonPadding));
            AddLabel(theme, KeyCap, ButtonText, ButtonColor, new(KeyCapSide, NamePadding));
            AddLabel(theme, MainButton, MainButtonText, MainButtonColor, new(ButtonSide, ButtonPadding));
            for (var army = 0; army < _data.Armies.Length; army++)
            {
                AddLabel(theme, NameOf(army), NameTextOf(army), $"{_data.Armies[army].Fight}", new(ButtonSide, NamePadding));
            }
        }

        _fights = [.. _data.Armies.Select(army => FightTheme($"{army.Fight}"))];
        UseLetters(LetterColor.White);

        void Add(WindowLook look, Allegiance? side, StyleBox frame, LetterPalette letters)
        {
            var theme = ThemeWith(frame);
            letters.PutIn(theme);
            _themes.Add((look, side), theme);
        }

        FrameBox MenuFrame(Allegiance? side) => FrameLikeMenu("menu", side);

        FrameBox FrameLikeMenu(string name, Allegiance? side) =>
            WithPadding(new FrameBox(Load(name, new(88, 56), ColorOf(side)), Corner), Padding, Shadow);

        FrameBox Strip(Image picture, int height, string shade)
        {
            var frame = FrameBox.Strip(Shaded(Lowered(picture, height), shade), Corner, Colors.White);
            frame.ContentMarginLeft = frame.ContentMarginRight = StripSide * PixelGrid.PixelSize;
            frame.ContentMarginTop = frame.ContentMarginBottom = StripPadding * PixelGrid.PixelSize;
            return frame;
        }

        Texture2D Arrow(string name) => PictureFile.Load(IconData.PictureFile(icons, name), new Vector2I(2 * IconData.Size, IconData.Size));

        Texture2D Icon(string name) => PictureFile.Load(IconData.PictureFile(icons, name), new Vector2I(SmallIcon, SmallIcon));
    }

    /// <summary>The full screens, for a <see cref="ScreenBackdrop"/>.</summary>
    public ScreenPictures Screens { get; }

    /// <summary>What the windows with a light background have now.</summary>
    public LetterColor Letters { get; private set; }

    /// <summary>What asks for a button, in its two pictures, one next to the other: over the map, and in front of a picture.</summary>
    public Texture2D Next { get; }

    public Texture2D NextInConversation { get; }

    /// <summary>From the text at the bottom to who says it.</summary>
    public Texture2D TailUp { get; }

    /// <summary>From the text at the top to who says it.</summary>
    public Texture2D TailDown { get; }

    /// <summary>What goes before the avoid that a terrain gives.</summary>
    public Texture2D Avoid { get; }

    /// <summary>What tells that a terrain can give HP back.</summary>
    public Texture2D Recovery { get; }

    public Texture2D EmptyGauge { get; }

    public Texture2D FullGauge { get; }

    /// <summary>The gauge while the HP go down, which has other colors.</summary>
    public Texture2D EmptyFallingGauge { get; }

    public Texture2D FullFallingGauge { get; }

    /// <param name="side">Whose window it is, only for the looks that have the color of a side.</param>
    public Theme ThemeOf(WindowLook look, Allegiance? side) => _themes[(look, side)];

    /// <summary>The look of the windows of a fight, which have the color of the army.</summary>
    public Theme FightThemeOf(int army) => _fights[army];

    public Texture2D EmblemOf(int army) => _emblems[army];

    /// <summary>The style of a <see cref="PixelPanel"/> with a name in the color of an army. Its text has <see cref="NameTextOf"/>.</summary>
    public static string NameOf(int army) => $"NameOfArmy{army}";

    public static string NameTextOf(int army) => $"NameLabelOfArmy{army}";

    /// <summary>Changes the letters of the windows with a light background, also of those on the screen.</summary>
    public void UseLetters(LetterColor color)
    {
        Letters = color;
        foreach (var look in new[] { WindowLook.Menu, WindowLook.Terrain, WindowLook.Screen, WindowLook.Saves })
        {
            var palette = color == LetterColor.Black && look != WindowLook.Saves ? _black : _white;
            var theme = _themes[(look, null)];
            palette.PutIn(theme);
            AddRows(theme, palette);
            var stripe = new StyleBoxFlat { BgColor = palette.Band };
            stripe.ContentMarginLeft = stripe.ContentMarginRight = StripeSide;
            theme.SetTypeVariation(Stripe, nameof(PanelContainer));
            theme.SetStylebox("panel", Stripe, stripe);
        }
    }

    /// <summary>Changes the letters of everything that the game writes, also of what is on the screen.</summary>
    public void UseFont(TextFont font) => LabelText.Use(font == TextFont.Original ? _original : null);

    /// <summary>Makes the letters of the original of the size that goes with the window of the game.</summary>
    /// <param name="toScreen">How many pixels of the screen each unit of the interface takes.</param>
    public void FitLetters(float toScreen) => _original.Fit(toScreen);

    private void AddRows(Theme theme, LetterPalette palette)
    {
        AddRow(theme, Row, new StyleBoxEmpty());
        AddRow(theme, MarkedRow, new MarkBox(_hand, palette.Band));

        static void AddRow(Theme theme, string name, StyleBox box)
        {
            box.SetContentMarginAll(RowPadding);
            box.ContentMarginLeft = RowStart;
            box.ContentMarginRight = RowSide;
            theme.SetTypeVariation(name, nameof(PanelContainer));
            theme.SetStylebox("panel", name, box);
        }
    }

    private void AddSaveRows(Theme theme)
    {
        // The title is as a row, but shorter.
        var picture = RowPicture("save-row");
        Add(SaveTitle, RowPicture("save-title"), Colors.White);
        Add(SaveRow, picture, Colors.White);
        Add(MarkedSaveRow, picture, MarkedSaveRowLight);

        // What repeats has to be in the picture only once, so that it is cut only at its end.
        ImageTexture RowPicture(string name)
        {
            using var whole = Screens.ImageOf(name);
            using var row = Image.CreateEmpty(SaveRowStart + SaveRowPart + SaveRowEnd, SaveRowLines, false, whole.GetFormat());
            row.BlitRect(whole, new Rect2I(0, 0, SaveRowStart + SaveRowPart, SaveRowLines), Vector2I.Zero);
            row.BlitRect(whole, new Rect2I(whole.GetWidth() - SaveRowEnd, 0, SaveRowEnd, SaveRowLines), new Vector2I(SaveRowStart + SaveRowPart, 0));
            return ImageTexture.CreateFromImage(row);
        }

        void Add(string name, Texture2D texture, Color color)
        {
            var box = FrameBox.Strip(texture, SaveRowStart, SaveRowEnd, color);
            box.SetContentMarginAll(0);
            box.ContentMarginLeft = box.ContentMarginRight = SaveRowSide * PixelGrid.PixelSize;
            theme.SetTypeVariation(name, nameof(PanelContainer));
            theme.SetStylebox("panel", name, box);
        }
    }

    private Theme FightTheme(string color)
    {
        // The label with the name is over the top edge, and it has to stay whole.
        var frame = FrameBox.Strip(Shaded(LoadImage("fight", new(96, 32), color), "fight"), 24, Colors.White);
        frame.ContentMarginLeft = frame.ContentMarginRight = StripSide * PixelGrid.PixelSize;
        frame.ContentMarginTop = 0;
        frame.ContentMarginBottom = StripPadding * PixelGrid.PixelSize;
        var theme = ThemeWith(frame);
        // The original's letters are dark, and on some colors they are hard to read when the window is small.
        _white.PutIn(theme);
        return theme;
    }

    /// <summary>The buttons and the names look like the label at the top of the windows of a fight.</summary>
    private void AddLabel(Theme theme, string name, string text, string color, Vector2I padding)
    {
        using var picture = LoadImage("fight", new(96, 32), color);
        using var label = picture.GetRegion(LabelInFight);
        var end = LabelInFight.Size - Vector2I.One;
        // Its corners are cut, and what is in them is of the window behind.
        foreach (var (x, y) in new[] { (0, 0), (1, 0), (0, 1) })
        {
            foreach (var corner in new Vector2I[] { new(x, y), new(end.X - x, y), new(x, end.Y - y), new(end.X - x, end.Y - y) })
            {
                label.SetPixelv(corner, Colors.Transparent);
            }
        }

        var box = new FrameBox(ImageTexture.CreateFromImage(label), LabelCorner);
        box.ContentMarginLeft = box.ContentMarginRight = padding.X * PixelGrid.PixelSize;
        box.ContentMarginTop = box.ContentMarginBottom = padding.Y * PixelGrid.PixelSize;
        theme.SetTypeVariation(name, nameof(PanelContainer));
        theme.SetStylebox("panel", name, box);
        theme.SetTypeVariation(text, nameof(Label));
        LetterPalette.Original(TextOf($"fight-{color}")).PutIn(theme, text);
    }

    private static FrameBox WithPadding(FrameBox frame, int padding, int shadow)
    {
        frame.ContentMarginLeft = frame.ContentMarginTop = padding * PixelGrid.PixelSize;
        frame.ContentMarginRight = frame.ContentMarginBottom = (padding + shadow) * PixelGrid.PixelSize;
        return frame;
    }

    /// <summary>As the original makes a window so low that its corners meet: those at the bottom go over those at the top.</summary>
    private static Image Lowered(Image picture, int height)
    {
        var size = picture.GetSize();
        var lower = Image.CreateEmpty(size.X, height, false, picture.GetFormat());
        lower.BlitRect(picture, new Rect2I(0, 0, size.X, Corner), Vector2I.Zero);
        lower.BlitRect(picture, new Rect2I(0, size.Y - Corner, size.X, Corner), new Vector2I(0, height - Corner));
        return lower;
    }

    /// <summary>Repeats a pattern downwards.</summary>
    private static ImageTexture Enlarged(Image picture, int height)
    {
        var size = picture.GetSize();
        using var higher = Image.CreateEmpty(size.X, height, false, picture.GetFormat());
        for (var y = 0; y < height; y += size.Y)
        {
            higher.BlitRect(picture, new Rect2I(Vector2I.Zero, size), new Vector2I(0, y));
        }

        return ImageTexture.CreateFromImage(higher);
    }

    /// <summary>Darkens each line as the original does.</summary>
    private ImageTexture Shaded(Image picture, string name)
    {
        var levels = (_data.Shades.FirstOrDefault(shade => shade.Name == name) ?? throw Missing($"the shade {name}")).Levels;
        var size = picture.GetSize();
        if (levels.Length != size.Y)
        {
            throw Missing($"a shade {name} with {size.Y} lines");
        }

        for (var y = 0; y < size.Y; y++)
        {
            var less = (float)levels[y] / WindowShade.Darkest;
            for (var x = 0; x < size.X; x++)
            {
                var color = picture.GetPixel(x, y);
                picture.SetPixel(x, y, new Color(Math.Max(0, color.R - less), Math.Max(0, color.G - less), Math.Max(0, color.B - less), color.A));
            }
        }

        return ImageTexture.CreateFromImage(picture);
    }

    private ImageTexture Load(string name, Vector2I size, string color = WindowData.Plain)
    {
        using var picture = LoadImage(name, size, color);
        return ImageTexture.CreateFromImage(picture);
    }

    private Image LoadImage(string name, Vector2I size, string color = WindowData.Plain) =>
        _data.Pictures.Any(picture => picture.Name == name && picture.Colors.Contains(color))
            ? PictureFile.LoadImage(WindowData.PictureFile(_folder, name, color), size)
            : throw Missing($"the window {name}-{color}");

    private WindowText TextOf(string name) => _data.Texts.FirstOrDefault(text => text.Name == name) ?? throw Missing($"the letters {name}");

    private InvalidDataException Missing(string what) => new($"{_folder} does not have {what}. Run the extractor again, as the README says.");

    private static string ColorOf(Allegiance? side) => side?.ToString().ToLowerInvariant() ?? WindowData.Plain;

    /// <param name="frame">Of the window itself.</param>
    internal static Theme ThemeWith(StyleBox frame)
    {
        var theme = new Theme();
        theme.SetTypeVariation(Window, nameof(PanelContainer));
        theme.SetStylebox("panel", Window, frame);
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
