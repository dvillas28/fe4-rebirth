using System.Globalization;
using Fe4.Game.Map;
using Fe4.Game.Play;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Menus;

/// <summary>What the player opened the saved games for.</summary>
public enum SavePurpose
{
    Load,
    Save,
    Delete,
}

/// <summary>The saved games, to load one, to choose where to save or to delete one.</summary>
/// <remarks>
/// As in the original, there are four, each one in its frame, over a drawing that takes the whole screen. Only what loses one is
/// asked again.
/// </remarks>
public partial class SaveScreen : GameWindow, IHinted
{
    private const int Width = 760;
    private const int TitleWidth = 336;
    private const int AnswerWidth = 180;
    private const int Edge = 8;

    // Between the frames, in pixels of the original. In the lowest screens they go a little over one another, because they end in black.
    private const int MostSeparation = 4;
    private const int LeastSeparation = -2;

    // Enough for almost every reason. Those with a long path can be moved to read the rest.
    private const int MessageLines = 3;

    // Where the controls are also on the screen, the lowest ones have no room for the last one.
    private const int LeastMessageLines = 2;
    private int _messageLines = MessageLines;

    private readonly SavePurpose _purpose;
    private readonly Func<SaveSlot, string?> _choose = _ => null;
    private readonly Action _close = () => { };
    private readonly PixelPanel _title = null!;
    private readonly List<PixelPanel> _rows = [];
    private readonly VBoxContainer _list = new();
    private readonly SaveSword _sword = null!;
    private readonly Label _message = Text(" ", WindowStyle.SmallText);
    private readonly ScrollContainer _messagePlace = null!;
    private readonly VBoxContainer _messageBox = new();
    private readonly HBoxContainer _answers = new() { Alignment = BoxContainer.AlignmentMode.Center };
    private IReadOnlyList<SaveSlot> _slots = [];
    private ulong _askedInFrame;

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private SaveScreen()
    {
    }

    /// <param name="slots">All of them, as they are now.</param>
    /// <param name="current">
    /// The slot to start on, or null for the last one saved. As in the original, saving starts where the game being played was
    /// last saved or loaded, loading on the last one saved, and deleting on the first.
    /// </param>
    /// <param name="choose">Does it with the slot. Returns what went wrong, or null if nothing did.</param>
    /// <param name="close">Leaves without choosing.</param>
    public SaveScreen(IReadOnlyList<SaveSlot> slots, SavePurpose purpose, int? current, Func<SaveSlot, string?> choose, Action close)
    {
        (_slots, _purpose, _choose, _close) = (slots, purpose, choose, close);
        SetLook(WindowLook.Saves);
        FillRoom();
        Lines.CustomMinimumSize = new Vector2(Width, 0);
        Lines.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        Lines.Alignment = BoxContainer.AlignmentMode.Center;
        _title = AddTitle();
        Lines.AddChild(_list);
        AddRows();
        _messagePlace = Scrolling(_message);
        AddMessage();
        _sword = new SaveSword(() => IsAsking ? null : _rows.ElementAtOrDefault(Selected));
        AddChild(_sword);
        Select((current ?? SaveSlots.LatestOf(slots)?.Number ?? slots.FirstOrDefault(slot => !slot.IsEmpty)?.Number ?? 1) - 1);
    }

    /// <summary>Where the game keeps the saved games. The tests use another one.</summary>
    public static string Folder { get; set; } = "user://saves";

    public static SaveSlots Slots => new(ProjectSettings.GlobalizePath(Folder));

    /// <summary>The place of the slot marked, from 0.</summary>
    public int Selected { get; private set; }

    /// <summary>Whether it asks if the player is sure.</summary>
    public bool IsAsking { get; private set; }

    /// <summary>The answer marked.</summary>
    public bool IsYes { get; private set; }

    public IReadOnlyList<ControlHint> Hints =>
    [
        new(ControlsScreen.ChooseInMenu, "Choose", IsAsking || CanChoose(Slot) || (_purpose != SavePurpose.Load && !Slot.IsEmpty)),
        new(ControlsScreen.GoBack, "Back"),
    ];

    /// <summary>What it says of the slot marked.</summary>
    public string Message => _message.Text;

    private SaveSlot Slot => _slots[Selected];

    /// <summary>Returns what tells a saved game apart from another of the same slot.</summary>
    public static string SummaryOf(SaveSlot slot) => $"{Names.OfChapter(slot.Game!.Chapter)} · Turn {slot.Game.Turn}";

    public override void _EnterTree()
    {
        base._EnterTree();
        GetViewport().SizeChanged += Fit;
        if (this.Style()?.Screens is { } pictures)
        {
            var backdrop = new ScreenBackdrop(pictures, pictures["save"], _ => ScreenLayout.Drawing);
            AddChild(backdrop);
            MoveChild(backdrop, 0);
        }

        Fit();
    }

    public override void _ExitTree()
    {
        GetViewport().SizeChanged -= Fit;
        base._ExitTree();
    }

    /// <summary>
    /// Goes to another slot with y, and up and down with x in a message that does not fit. If it is asking, to the other answer with
    /// either.
    /// </summary>
    public void Move(int x, int y)
    {
        if (IsAsking)
        {
            // A direction pressed at the same time as what opened the question was for the slots, and must not mark what loses a game.
            if (Engine.GetProcessFrames() != _askedInFrame)
            {
                Ask(!IsYes);
            }
        }
        else if (y != 0)
        {
            Select(Mathf.PosMod(Selected + y, _slots.Count));
        }
        else
        {
            _messagePlace.ScrollVertical += x * (int)LineHeight;
        }
    }

    public void Accept()
    {
        if (IsAsking && !IsYes)
        {
            GoBack();
        }
        else if (!IsAsking && _purpose != SavePurpose.Load && !Slot.IsEmpty)
        {
            // It starts on the answer that loses nothing.
            this.Sound("accept");
            _askedInFrame = Engine.GetProcessFrames();
            Ask(false);
        }
        else if (CanChoose(Slot))
        {
            var audio = this.Audio();
            if (_purpose == SavePurpose.Load)
            {
                audio?.Interface("accept");
            }

            var problem = _choose(Slot);
            if (problem is not null)
            {
                Select(Selected);
                Say(problem, WindowStyle.Problem);
            }
            else if (_purpose != SavePurpose.Load)
            {
                audio?.Interface("save-write");
            }
        }
    }

    private void Leave()
    {
        this.Sound("cancel");
        _close();
    }

    public void GoBack()
    {
        this.Sound("cancel");
        if (IsAsking)
        {
            Select(Selected);
        }
        else
        {
            _close();
        }
    }

    /// <summary>Shows what the slots have now. The same one stays marked, and nothing is being asked.</summary>
    public void Refresh(IReadOnlyList<SaveSlot> slots)
    {
        _slots = slots;
        _rows.Clear();
        Empty(_list);
        AddRows();
        Fit();
        Select(Selected);
    }

    private bool CanChoose(SaveSlot slot) => _purpose switch
    {
        SavePurpose.Load => slot.Game is not null,
        SavePurpose.Delete => !slot.IsEmpty,
        _ => true,
    };

    /// <summary>Gives the frames their height, whose pixels do not take the same with every size of the game's window.</summary>
    private void Fit()
    {
        var pixel = PixelGrid.UnitOf(this);
        var height = Mathf.Ceil(WindowStyle.SaveRowLines * pixel);
        _title.CustomMinimumSize = new Vector2(TitleWidth, height);
        foreach (var row in _rows)
        {
            row.CustomMinimumSize = new Vector2(0, height);
        }

        _messageLines = MessageLines;
        if (RoomBetween() < LeastSeparation * pixel * (_rows.Count + 1))
        {
            _messageLines = LeastMessageLines;
        }

        _messageBox.CustomMinimumSize = new Vector2(0, MessageHeight);
        FitMessage();
        var room = RoomBetween();
        var separation = Mathf.FloorToInt(Math.Clamp(room / (_rows.Count + 1), LeastSeparation * pixel, MostSeparation * pixel));
        Lines.AddThemeConstantOverride("separation", separation);
        _list.AddThemeConstantOverride("separation", separation);
        _sword.QueueRedraw();

        float RoomBetween() => this.Room().Y - 2 * Edge - MessageHeight - (_rows.Count + 1) * height;
    }

    private PixelPanel AddTitle()
    {
        var line = new HBoxContainer();
        line.AddThemeConstantOverride("separation", 0);
        // As wide as the place of the button, so that the title is in the middle.
        line.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        var frame = Frame(WindowStyle.SaveTitle);
        var title = Text($"{_purpose} game", WindowStyle.TitleText);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        frame.AddChild(title);
        line.AddChild(frame);
        var back = StyledButton("Back", Leave);
        back.SizeFlagsHorizontal = SizeFlags.ShrinkEnd | SizeFlags.Expand;
        line.AddChild(back);
        Lines.AddChild(line);
        return frame;
    }

    private static PixelPanel Frame(string style) => new() { ThemeTypeVariation = style, TextureFilter = TextureFilterEnum.Nearest };

    private void AddRows()
    {
        var latest = SaveSlots.LatestOf(_slots);
        foreach (var slot in _slots)
        {
            var index = _rows.Count;
            var row = Frame(WindowStyle.SaveRow);
            row.AddChild(LineOf(slot, slot == latest));
            row.GuiInput += input => ReadMouse(index, row, input);
            _list.AddChild(row);
            _rows.Add(row);
        }
    }

    private HBoxContainer LineOf(SaveSlot slot, bool isLatest)
    {
        var line = new HBoxContainer
        {
            Modulate = CanChoose(slot) ? Colors.White : new Color(1, 1, 1, WindowStyle.DimmedRow),
            TextureFilter = TextureFilterEnum.Linear,
        };
        line.AddThemeConstantOverride("separation", 20);
        var number = Styled($"Slot {slot.Number}", WindowStyle.SmallText, WindowStyle.Dim);
        number.CustomMinimumSize = new Vector2(70, 0);
        line.AddChild(number);
        var game = Text(slot.Game is not null ? SummaryOf(slot) : slot.IsEmpty ? "Empty" : "Cannot be loaded", WindowStyle.LargeText);
        game.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        line.AddChild(game);
        if (isLatest)
        {
            line.AddChild(Styled("Latest", WindowStyle.SmallText, WindowStyle.Problem));
        }

        line.AddChild(Styled(
            slot.SavedAt?.ToLocalTime().ToString("d MMM yyyy, HH:mm", CultureInfo.InvariantCulture) ?? "", WindowStyle.SmallText, WindowStyle.Dim));
        return line;
    }

    private float MessageHeight => _messageLines * LineHeight + 8;

    // Without the English ROM, what it says has the game's own letters, but not the blank that there is when it says nothing. The slots do
    // not move from one to the other.
    private static float LineHeight =>
        Math.Max(LabelText.FontFor("").GetHeight(WindowStyle.SmallText), LabelText.FontFor("a").GetHeight(WindowStyle.SmallText));

    private void AddMessage()
    {
        // The question takes the same room as the reasons, so that the slots do not move.
        _message.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _message.HorizontalAlignment = HorizontalAlignment.Center;
        // As tall as what it says, while it fits.
        _message.MinimumSizeChanged += FitMessage;
        _message.Resized += FitMessage;
        _messageBox.AddChild(_messagePlace);
        _answers.AddThemeConstantOverride("separation", 8);
        _messageBox.AddChild(_answers);
        Lines.AddChild(_messageBox);
    }

    private void FitMessage() =>
        _messagePlace.CustomMinimumSize = new Vector2(0, Math.Min(MessageHeight, _message.GetCombinedMinimumSize().Y));

    private void ReadMouse(int index, PanelContainer row, InputEvent input)
    {
        if (input is InputEventMouseMotion && index != Selected && !IsAsking)
        {
            Select(index);
        }
        else if (IsClick(input))
        {
            row.AcceptEvent();
            Select(index);
            Accept();
        }
    }

    private void Select(int index)
    {
        if (index != Selected)
        {
            this.Sound("menu-cursor");
        }

        (Selected, IsAsking) = (index, false);
        for (var i = 0; i < _rows.Count; i++)
        {
            _rows[i].ThemeTypeVariation = i == index ? WindowStyle.MarkedSaveRow : WindowStyle.SaveRow;
        }

        _sword.QueueRedraw();
        Empty(_answers);
        Say(Slot.Problem ?? " ", WindowStyle.Problem);
    }

    private void Ask(bool isYes)
    {
        (IsAsking, IsYes) = (true, isYes);
        _sword.QueueRedraw();
        var isDeleting = _purpose == SavePurpose.Delete;
        Say($"{(isDeleting ? "Delete" : "Replace")} the game in slot {Slot.Number}? It cannot be undone.");
        Empty(_answers);
        foreach (var (text, answer) in new[] { (isDeleting ? "Delete" : "Replace", true), ("Cancel", false) })
        {
            var button = Frame(answer == isYes ? WindowStyle.MarkedRow : WindowStyle.Row);
            button.CustomMinimumSize = new Vector2(AnswerWidth, 0);
            var label = Text(text, WindowStyle.LargeText);
            button.AddChild(label);
            button.GuiInput += input =>
            {
                if (IsClick(input))
                {
                    button.AcceptEvent();
                    IsYes = answer;
                    Accept();
                }
            };
            _answers.AddChild(button);
        }
    }

    /// <param name="style">One of those of <see cref="WindowStyle"/>, or null for the one of the rest.</param>
    private void Say(string text, string? style = null)
    {
        _message.SetGameText(text);
        _message.ThemeTypeVariation = style ?? "";
        _messagePlace.ScrollVertical = 0;
    }
}
