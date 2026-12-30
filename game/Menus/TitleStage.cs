using Fe4.Core.Data;
using Fe4.Game.Map;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Menus;

/// <summary>
/// The title of the original, with the emblem of the project instead of its letters, its sword and its own emblem. It is put together as the
/// original does after its intro, but over black, and then waits for a button. The emblem goes up to leave room for the menu.
/// </summary>
/// <remarks>
/// Its time counts from the start of the intro, as that of the original. The scenes of the intro (DAN-186 and DAN-187) go before
/// <see cref="Begin"/>, which starts where the last one of them ends.
/// </remarks>
public partial class TitleStage : Control
{
    /// <summary>How much the notice of the project takes at the bottom of the screen.</summary>
    public const int NoticeHeight = 38;

    /// <summary>How much the menu takes over the notice, at least. The main menu fits here.</summary>
    public const int MenuHeight = 372;

    private const float TicksPerSecond = 60;

    // A song is heard this much after its cue, because the original loads it first. It was measured in the driver of its sound.
    private const int SongLoading = 56;

    // The emblem has no subtitle to wait for, so it comes in later than the letters, and it is in its place when the background comes in.
    private const int EmblemDelay = 80;

    private const int RiseTicks = 24;

    // In pixels of the original, from its top left corner. In the second size, each pixel that the emblem has painted takes one of them.
    private const int EmblemSize = 146;
    private const int EmblemSizeInMenu = 97;
    private static readonly Vector2 EmblemCenter = new(128, 108);

    // What it looks for in each of the two ways to open.
    private static readonly TitleEvent[] NeededAfterIntro =
    [
        TitleEvent.LastSong, TitleEvent.Letters, TitleEvent.Flash, TitleEvent.Fall, TitleEvent.Background, TitleEvent.Marks, TitleEvent.AcceptsStart,
        TitleEvent.Shadow,
    ];

    private static readonly TitleEvent[] NeededAtOnce = [TitleEvent.Shadow];

    // In units of the interface.
    private const int Edge = 8;
    private const int PromptDistance = 14;

    private static readonly Vector2I ScreenSize = new(ScreenData.Width, ScreenData.Height);
    private static readonly Vector2I CopyrightSize = new(104, 8);

    private readonly Label _prompt = new() { Text = "Press any button", HorizontalAlignment = HorizontalAlignment.Center, Visible = false };
    private readonly TitleEmblem _emblem = new();

    // Only C# has them. See _ExitTree.
    private ImageTexture? _background;
    private ImageTexture? _copyright;

    private TitleData? _data;
    private TitlePart _copyrightPart = null!;
    private double _time;
    private double? _rise;
    private bool _isAtOnce;

    // Until its first frame is seen, because opening the game may take some time.
    private bool _isWaiting;

    public TitleStage()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Nearest;
        AddChild(_emblem);
        _prompt.AddThemeFontSizeOverride("font_size", WindowStyle.TitleText);
        _prompt.TextureFilter = TextureFilterEnum.Linear;
        AddChild(_prompt);
    }

    /// <summary>Whether it is all in its place, or almost, and a button opens the menu. Before that, it takes it there.</summary>
    public bool IsWhole => _data is not null && (_isAtOnce || Ticks >= At(TitleEvent.AcceptsStart));

    /// <summary>Whether the emblem goes to where it leaves room for the menu, or is already there.</summary>
    public bool IsRising => _rise is not null;

    /// <summary>How much the menu that is open takes over the notice. The emblem gets smaller if it needs more than <see cref="MenuHeight"/>.</summary>
    public float MenuRoom
    {
        get;
        set
        {
            if (value != field)
            {
                field = value;
                Arrange();
            }
        }
    } = MenuHeight;

    /// <summary>Whether the emblem is where the menu can be seen.</summary>
    public bool IsRisen => Risen >= 1;

    /// <summary>Whether the emblem is seen. It can make room for a window.</summary>
    public bool ShowsEmblem
    {
        get => _emblem.Visible;
        set => _emblem.Visible = value;
    }

    /// <summary>In frames of the original: from the start of its intro, or from when the title opens if it does at once.</summary>
    internal int Ticks => (int)(_time + 0.001);

    /// <summary>How many columns are seen of each half of the background.</summary>
    internal int Columns => _isAtOnce ? ScreenData.Width / 2
        : Math.Clamp((Ticks - At(TitleEvent.Background) - 1) * _data!.Entrance.BackgroundStep, 0, ScreenData.Width / 2);

    internal TitleEmblem Emblem => _emblem;

    internal Label Prompt => _prompt;

    /// <summary>Where the copyright is, in units of the interface, or nothing if it is not seen.</summary>
    internal Rect2? Copyright => _data is null || _isAtOnce || _rise is not null || Ticks < At(TitleEvent.Marks) ? null : CopyrightPlace();

    private float Risen => _rise is { } start ? Math.Clamp((float)(_time - start) / RiseTicks, 0, 1) : 0;

    /// <summary>Throws an <see cref="IOException"/> or <see cref="InvalidDataException"/> if the files are not usable.</summary>
    /// <param name="folder">Where the extractor left the title.</param>
    public void Load(string folder)
    {
        var data = TitleData.Load(folder);
        if (NeededAfterIntro.Except(data.AfterIntro.Select(cue => cue.What)).Concat(NeededAtOnce.Except(data.AtOnce.Select(cue => cue.What))).ToArray() is [var missing, ..])
        {
            throw new InvalidDataException($"{folder} does not say when the title has {missing}. Run the extractor again, as the README says.");
        }

        _background = PictureFile.Load(TitleData.PictureFile(folder, data.Background.Picture), ScreenSize);
        _copyrightPart = (data.English ?? data.Japanese).Copyright;
        _copyright = PictureFile.Load(TitleData.PictureFile(folder, _copyrightPart.Picture), CopyrightSize);
        _data = data;
    }

    /// <summary>Puts the title together from the beginning, over black.</summary>
    public void Begin()
    {
        (_isAtOnce, _rise, _time) = (false, null, At(TitleEvent.Letters) + EmblemDelay);
        _isWaiting = true;
        Arrange();
    }

    /// <summary>Opens with everything in its place and room for the menu, from black.</summary>
    public void OpenAtOnce()
    {
        (_isAtOnce, _isWaiting, _rise, _time) = (true, false, -RiseTicks, 0);
        this.Audio()?.Title();
        Arrange();
    }

    /// <summary>Goes to when it is whole, whose song is what would be heard then.</summary>
    public void Skip()
    {
        if (!IsWhole)
        {
            (_isWaiting, _time) = (false, At(TitleEvent.AcceptsStart));
            this.Audio()?.Title();
            this.Sound("accept");
            Arrange();
        }
    }

    /// <summary>Leaves room for the menu.</summary>
    /// <param name="isInstant">Whether it does not take any time. For the tests.</param>
    public void Rise(bool isInstant = false)
    {
        Skip();
        _rise ??= _time;
        if (isInstant)
        {
            _rise = _time - RiseTicks;
        }

        Arrange();
    }

    public override void _EnterTree()
    {
        // What it writes is over dark drawings, whatever the color of the letters.
        Theme = this.Style()?.ThemeOf(WindowLook.Saves, null);
        GetViewport().SizeChanged += Arrange;
        Resized += Arrange;
    }

    public override void _ExitTree()
    {
        GetViewport().SizeChanged -= Arrange;
        Resized -= Arrange;
        // As in HealGlow, so that the collector of C# does not free them in another thread.
        _background?.Dispose();
        _copyright?.Dispose();
        (_background, _copyright, _data) = (null, null, null);
    }

    public override void _Process(double delta)
    {
        if (_data is null)
        {
            return;
        }

        if (_isWaiting)
        {
            _isWaiting = false;
            this.Audio()?.TitleIntro((_time - At(TitleEvent.LastSong) - SongLoading) / TicksPerSecond);
            return;
        }

        var (before, risen, columns, copyright) = (Ticks, Risen, Columns, Copyright);
        _time += delta * TicksPerSecond;
        if (Ticks == before)
        {
            return;
        }

        if (!_isAtOnce && At(TitleEvent.Flash) + EmblemDelay is var flash && before < flash && Ticks >= flash)
        {
            this.Sound("title-name");
        }

        if (columns != Columns || copyright != Copyright)
        {
            QueueRedraw();
        }

        if (before <= LastTick || risen != Risen)
        {
            ArrangeEmblem();
        }
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), Colors.Black);
        if (_data is null)
        {
            return;
        }

        // Its halves come in from the sides of the drawing until they meet. What is around it stays black, which is almost how it ends.
        var grid = Grid();
        var origin = OriginOf(grid);
        var half = ScreenData.Width / 2;
        if (Columns > 0)
        {
            grid.Draw(this, _background!, new Rect2(half - Columns, 0, Columns, ScreenData.Height), origin);
            grid.Draw(this, _background!, new Rect2(half, 0, Columns, ScreenData.Height), origin + new Vector2(ScreenData.Width - Columns, 0));
        }

        if (Copyright is { } place)
        {
            grid.Draw(this, _copyright!, new Rect2(Vector2.Zero, CopyrightSize), (grid.ToItem.AffineInverse() * place.Position).Round());
        }
    }

    private int LastTick => Math.Max(_isAtOnce ? _data!.FadeIn.Length : 0, ShadowStart + _data!.ShadowSteps.Length);

    private int ShadowStart => At(TitleEvent.Shadow);

    private int At(TitleEvent what) => (_isAtOnce ? _data!.AtOnce : _data!.AfterIntro).First(cue => cue.What == what).At;

    private PixelGrid Grid() => PixelGrid.Of(this, new Rect2(Vector2.Zero, Size));

    /// <summary>The top left corner of the original's screen, which goes in the middle.</summary>
    private static Vector2 OriginOf(PixelGrid grid) => ((grid.Size - ScreenSize) / 2).Floor();

    /// <summary>Its own place, or higher if the notice would be over it.</summary>
    private Rect2 CopyrightPlace()
    {
        var grid = Grid();
        var origin = OriginOf(grid);
        var lowest = MathF.Floor((grid.ToItem.AffineInverse() * new Vector2(0, Size.Y - NoticeHeight)).Y - CopyrightSize.Y);
        return grid.ToItem * new Rect2(origin.X + _copyrightPart.X, Math.Min(origin.Y + _copyrightPart.Y, lowest), CopyrightSize.X, CopyrightSize.Y);
    }

    private void Arrange()
    {
        if (_data is null || !IsInsideTree())
        {
            return;
        }

        var bottom = CopyrightPlace().Position.Y - PromptDistance;
        var height = _prompt.GetMinimumSize().Y;
        (_prompt.Position, _prompt.Size) = (new Vector2(0, bottom - height), new Vector2(Size.X, height));
        ArrangeEmblem();
        QueueRedraw();
    }

    private void ArrangeEmblem()
    {
        _prompt.Visible = IsWhole && !_isAtOnce && _rise is null;
        // As in the original, what is over the background is not seen until it opens, when all of it appears at the same time.
        var light = _isAtOnce ? _data!.FadeIn[Math.Min(Ticks, _data.FadeIn.Length - 1)] / (float)TitleData.Brightest : 1;
        Modulate = new Color(light, light, light);

        var grid = Grid();
        var unit = grid.ToItem.Scale.X;
        var lowest = _prompt.Position.Y - Edge;
        var side = Math.Min(EmblemSize * unit, lowest - Edge);
        var center = grid.ToItem * (OriginOf(grid) + EmblemCenter);
        center.Y = Math.Min(center.Y, lowest - side / 2);
        var room = Size.Y - NoticeHeight - MenuRoom - 2 * Edge;
        var inMenu = Math.Min(EmblemSizeInMenu * unit, room);
        side = Mathf.Lerp(side, inMenu, Risen);
        center = center.Lerp(new Vector2(center.X, Edge + room / 2), Risen);
        var (brightness, white, fallen) = _isAtOnce ? (1, 0, 0) : Entrance(Ticks - EmblemDelay);
        // It comes from as far as the top of the screen lets it, so a low window does not cut it.
        var drop = Math.Min(-fallen * unit, Math.Max(0, center.Y - side / 2 - Edge));
        var shadow = Ticks - ShadowStart;
        _emblem.Show(
            new Rect2(center - new Vector2(side, side) / 2 + new Vector2(0, -drop), new Vector2(side, side)),
            unit,
            brightness,
            white,
            shadow < 0 ? null : _data!.ShadowSteps[Math.Min(shadow, _data.ShadowSteps.Length - 1)]);
    }

    /// <summary>How the letters come in: how much light they have, how white they are, and how far above their place.</summary>
    private (float Light, float White, int Fallen) Entrance(int ticks)
    {
        var times = _data!.Entrance;
        var (flash, fall) = (ticks - At(TitleEvent.Flash), ticks - At(TitleEvent.Fall));
        return (
            flash >= 0 ? 1 : Steps(ticks - At(TitleEvent.Letters), times.LettersTicks),
            flash >= 0 ? 1 - Steps(flash, times.FlashTicks) : 0,
            (fall < 0 ? 0 : Math.Min(fall / times.FallTicks + 1, times.FallHeight)) - times.FallHeight);

        // The channels of the console go up or down one by one.
        static float Steps(int time, int each) => Math.Clamp(time / each / (float)WindowShade.Darkest, 0, 1);
    }
}
