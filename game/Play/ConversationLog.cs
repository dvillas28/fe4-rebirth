using Fe4.Game.Map;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Play;

/// <summary>What was said in an event, from the first to the last, over a darker screen. The game waits until the player closes it.</summary>
public partial class ConversationLog : Control
{
    private readonly LogWindow _window = null!;
    private readonly Action _close = () => { };

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private ConversationLog()
    {
    }

    /// <param name="conversations">What was said in each one.</param>
    /// <param name="nameOf">Returns what to call who has a portrait, or null if it has no name.</param>
    /// <param name="folder">With the pictures of the faces.</param>
    /// <param name="close">Takes this away.</param>
    public ConversationLog(
        IReadOnlyList<IReadOnlyList<DialogueTurn>> conversations, Func<int, string?> nameOf, string folder, Action close)
    {
        _close = close;
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsPreset(LayoutPreset.FullRect);
        // Nothing behind gets the mouse.
        MouseFilter = MouseFilterEnum.Stop;
        var shade = new ColorRect { Color = new Color(0, 0, 0, 0.5f), MouseFilter = MouseFilterEnum.Ignore };
        shade.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(shade);
        _window = new LogWindow(conversations, nameOf, folder, close);
        AddChild(_window);
    }

    internal LogWindow Window => _window;

    public override void _EnterTree() => GetTree().Paused = true;

    // Also if the whole battle goes away.
    public override void _ExitTree() => GetTree().Paused = false;

    public override void _Input(InputEvent @event)
    {
        if (@event.IsActionPressed("conversation_log") || @event.IsActionPressed("cancel"))
        {
            // Before, because then this is no longer in the tree.
            GetViewport().SetInputAsHandled();
            _close();
        }
    }
}

/// <summary>The window of <see cref="ConversationLog"/>. It opens at the end, which is what was said last.</summary>
public partial class LogWindow : GameWindow
{
    // How far it is from the edges of the lowest screen.
    private const int Edge = 40;
    private const int Line = 40;

    // Enough for the longest line that fits in a conversation, next to the face.
    private const int Width = 1024;

    // In units of the interface in each second, and how long to hold the button to get there.
    private const float Speed = 900;
    private const double TimeToHold = 0.25;

    private readonly ScrollContainer _scroll = null!;
    private readonly List<(Label Label, string Text)> _texts = [];
    private bool _isAtEnd = true;
    private double _held;
    private float _rest;

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private LogWindow()
    {
    }

    /// <param name="close">See <see cref="ConversationLog"/>.</param>
    public LogWindow(
        IReadOnlyList<IReadOnlyList<DialogueTurn>> conversations, Func<int, string?> nameOf, string folder, Action close)
    {
        SetLook(WindowLook.Menu);
        Lines.AddThemeConstantOverride("separation", 12);
        var top = new HBoxContainer();
        var title = Text("Conversation log", WindowStyle.TitleText);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        top.AddChild(title);
        var back = StyledButton("Back", close);
        back.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        top.AddChild(back);
        Lines.AddChild(top);
        var list = new VBoxContainer { MouseFilter = MouseFilterEnum.Pass };
        list.AddThemeConstantOverride("separation", 14);
        foreach (var conversation in conversations.Where(turns => turns.Any(turn => turn.Lines.Any())))
        {
            if (list.GetChildCount() > 0)
            {
                list.AddChild(new HSeparator { MouseFilter = MouseFilterEnum.Pass });
            }

            foreach (var turn in conversation.Where(turn => turn.Lines.Any()))
            {
                list.AddChild(RowOf(turn, turn.Portrait is { } portrait ? nameOf(portrait) : null, folder));
            }
        }

        if (list.GetChildCount() == 0)
        {
            list.AddChild(Styled("Nobody has said anything yet.", WindowStyle.LargeText, WindowStyle.Dim));
        }

        _scroll = Scrolling(list);
        _scroll.SizeFlagsVertical = SizeFlags.ExpandFill;
        Lines.AddChild(_scroll);
        // Its rows get their size later, and may change it with the game's window.
        _scroll.GetVScrollBar().Changed += () =>
        {
            if (_isAtEnd)
            {
                _scroll.ScrollVertical = int.MaxValue;
            }
        };
        _scroll.GetVScrollBar().ValueChanged += _ => _isAtEnd = _scroll.ScrollVertical >= LastPlace;
    }

    internal ScrollContainer List => _scroll;

    /// <summary>How far down the list gets.</summary>
    internal int LastPlace => (int)(_scroll.GetVScrollBar().MaxValue - _scroll.GetVScrollBar().Page);

    public override void _Ready()
    {
        // Not before. A label only takes its font at once in the tree. With another one, Godot looks for each Japanese letter in the fonts
        // of the system, which takes more than a second.
        foreach (var (label, text) in _texts)
        {
            label.SetGameText(text);
        }

        SetAnchorsAndOffsetsPreset(LayoutPreset.Center);
        (GrowHorizontal, GrowVertical) = (GrowDirection.Both, GrowDirection.Both);
        Fit();
        GetViewport().SizeChanged += Fit;
    }

    public override void _ExitTree()
    {
        GetViewport().SizeChanged -= Fit;
        base._ExitTree();
    }

    public override void _Process(double delta)
    {
        if (Input.IsActionJustPressed("previous_unit") || Input.IsActionJustPressed("next_unit"))
        {
            // A line of the page before stays.
            var page = (int)_scroll.Size.Y - Line;
            _scroll.ScrollVertical += Input.IsActionJustPressed("next_unit") ? page : -page;
        }

        var direction = Input.GetAxis("cursor_up", "cursor_down");
        if (direction == 0)
        {
            (_held, _rest) = (0, 0);
            return;
        }

        if (_held == 0)
        {
            _scroll.ScrollVertical += Mathf.Sign(direction) * Line;
        }
        else if (_held >= TimeToHold)
        {
            _rest += direction * Speed * (float)delta;
            var whole = (int)_rest;
            _rest -= whole;
            _scroll.ScrollVertical += whole;
        }

        _held += delta;
    }

    private void Fit()
    {
        var screen = GetViewportRect().Size;
        CustomMinimumSize = new Vector2(Width, screen.Y - 2 * Edge);
        // In the middle, or as far to the left as the buttons of the event need. They are still there, and a second click on the one that
        // closes this should not fall on one that skips something.
        OffsetLeft = OffsetRight = Math.Min(0, screen.X / 2 - SkipButtons.Room - Width / 2);
    }

    private HBoxContainer RowOf(DialogueTurn turn, string? name, string folder)
    {
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Pass };
        row.AddThemeConstantOverride("separation", 16);
        var who = Styled("", WindowStyle.SmallText, WindowStyle.Problem);
        var text = Text("", DialogueSide.FontSize);
        // The adjustments between letters are only for those of the original.
        var lines = string.Join("\n", turn.Lines);
        _texts.AddRange([(who, name ?? ""), (text, LabelText.LineFor(LabelText.FontFor(lines, DialogueSide.FontSize), lines))]);
        var words = new VBoxContainer { MouseFilter = MouseFilterEnum.Pass };
        words.AddThemeConstantOverride("separation", 0);
        words.AddChild(who);
        words.AddChild(text);
        row.AddChild(new LogFace(turn.Portrait, folder, isMirrored: turn.IsLeft));
        row.AddChild(words);
        return row;
    }
}

/// <summary>The face of who said something. It looks to the same side as in the conversation.</summary>
public partial class LogFace : PixelOrnament
{
    // The picture, and what is seen of it.
    private static readonly Vector2I Sheet = new(80, 64);
    private static readonly Vector2I Seen = new(48, 48);

    // As the pixels of the faces in the conversations are 3 units, those of the list are 2.
    private const int UnitsPerPixel = 2;

    private readonly string? _path;
    private readonly bool _isMirrored;

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private LogFace()
    {
    }

    /// <param name="portrait">Null for nobody, which only takes the room.</param>
    public LogFace(int? portrait, string folder, bool isMirrored)
        : base(Seen)
    {
        SizeFlagsVertical = SizeFlags.ShrinkBegin;
        _path = portrait is null ? null : Path.Combine(folder, $"{portrait}.png");
        _isMirrored = isMirrored;
    }

    protected override int? PixelScale => Math.Max(1, Mathf.RoundToInt(UnitsPerPixel / PixelGrid.UnitOf(this, 1)));

    protected override IEnumerable<ImageTexture> Load(ScreenPictures pictures)
    {
        if (_path is null)
        {
            return [];
        }

        using var picture = PictureFile.LoadImage(_path, Sheet);
        using var face = picture.GetRegion(new Rect2I(Vector2I.Zero, Seen));
        if (_isMirrored)
        {
            face.FlipX();
        }

        return [ImageTexture.CreateFromImage(face)];
    }

    protected override void DrawOn(PixelGrid grid) => grid.Draw(this, Textures[0], new Rect2(Vector2.Zero, Seen));
}
