using System.Globalization;
using Fe4.Game.Play;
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
/// <remarks>As in the original, there are four. Only what loses one is asked again.</remarks>
public partial class SaveScreen : GameWindow
{
    private const int TitleSize = 28;
    private const int RowHeight = 64;

    // Enough for the longest reason why one cannot be loaded.
    private const int MessageLines = 3;

    private static readonly Color ButtonColor = new(0.22f, 0.24f, 0.34f);

    private readonly SavePurpose _purpose;
    private readonly Func<SaveSlot, string?> _choose = _ => null;
    private readonly Action _close = () => { };
    private readonly List<StyleBoxFlat> _rows = [];
    private readonly VBoxContainer _list = new();
    private readonly Label _message = Text(" ", MediumText);
    private readonly HBoxContainer _answers = new();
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
        : base(null)
    {
        (_slots, _purpose, _choose, _close) = (slots, purpose, choose, close);
        CustomMinimumSize = new Vector2(760, 0);
        Lines.AddThemeConstantOverride("separation", 10);
        AddTitle();
        _list.AddThemeConstantOverride("separation", 6);
        Lines.AddChild(_list);
        AddRows();
        AddMessage();
        SetAnchorsPreset(LayoutPreset.Center);
        (GrowHorizontal, GrowVertical) = (GrowDirection.Both, GrowDirection.Both);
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

    /// <summary>What it says of the slot marked.</summary>
    public string Message => _message.Text;

    private SaveSlot Slot => _slots[Selected];

    /// <summary>Returns what tells a saved game apart from another of the same slot.</summary>
    public static string SummaryOf(SaveSlot slot) => $"{Names.OfChapter(slot.Game!.Chapter)} · Turn {slot.Game.Turn}";

    /// <summary>Goes to another slot with y. If it is asking, to the other answer with either.</summary>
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
                Say(problem, ProblemColor);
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
        Select(Selected);
    }

    private bool CanChoose(SaveSlot slot) => _purpose switch
    {
        SavePurpose.Load => slot.Game is not null,
        SavePurpose.Delete => !slot.IsEmpty,
        _ => true,
    };

    private void AddTitle()
    {
        var line = new HBoxContainer();
        var title = Text($"{_purpose} game", TitleSize);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        line.AddChild(title);
        line.AddChild(TallButton("Back", Leave, ButtonColor, out _));
        Lines.AddChild(line);
    }

    private void AddRows()
    {
        var latest = SaveSlots.LatestOf(_slots);
        foreach (var slot in _slots)
        {
            var index = _rows.Count;
            var style = new StyleBoxFlat { BgColor = ButtonColor };
            style.SetCornerRadiusAll(4);
            style.ContentMarginLeft = style.ContentMarginRight = 16;
            var row = new PanelContainer { CustomMinimumSize = new Vector2(0, RowHeight) };
            row.AddThemeStyleboxOverride("panel", style);
            row.AddChild(LineOf(slot, slot == latest));
            row.GuiInput += input => ReadMouse(index, row, input);
            _list.AddChild(row);
            _rows.Add(style);
        }
    }

    private HBoxContainer LineOf(SaveSlot slot, bool isLatest)
    {
        var line = new HBoxContainer { Modulate = CanChoose(slot) ? Colors.White : new Color(1, 1, 1, 0.5f) };
        line.AddThemeConstantOverride("separation", 20);
        var number = Text($"Slot {slot.Number}", MediumText, Dim);
        number.CustomMinimumSize = new Vector2(70, 0);
        line.AddChild(number);
        var game = Text(slot.Game is not null ? SummaryOf(slot) : slot.IsEmpty ? "Empty" : "Cannot be loaded", LargeText);
        game.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        line.AddChild(game);
        if (isLatest)
        {
            line.AddChild(Text("Latest", SmallText, new Color(0.98f, 0.8f, 0.4f)));
        }

        line.AddChild(Text(slot.SavedAt?.ToLocalTime().ToString("d MMM yyyy, HH:mm", CultureInfo.InvariantCulture) ?? "", SmallText, Dim));
        return line;
    }

    private void AddMessage()
    {
        // The question takes the same room as the reasons, so that the slots do not move.
        var box = new VBoxContainer
        {
            CustomMinimumSize = new Vector2(0, MessageLines * LabelText.FontFor("").GetHeight(MediumText) + 8),
        };
        _message.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        box.AddChild(_message);
        _answers.AddThemeConstantOverride("separation", 8);
        box.AddChild(_answers);
        Lines.AddChild(box);
    }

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
            _rows[i].BgColor = i == index ? Highlight : ButtonColor;
        }

        Empty(_answers);
        Say(Slot.Problem ?? " ", ProblemColor);
    }

    private void Ask(bool isYes)
    {
        (IsAsking, IsYes) = (true, isYes);
        var isDeleting = _purpose == SavePurpose.Delete;
        Say($"{(isDeleting ? "Delete" : "Replace")} the game in slot {Slot.Number}? It cannot be undone.", Colors.White);
        Empty(_answers);
        foreach (var (text, answer) in new[] { (isDeleting ? "Delete" : "Replace", true), ("Cancel", false) })
        {
            var button = TallButton(
                text,
                () =>
                {
                    IsYes = answer;
                    Accept();
                },
                answer == isYes ? Highlight : ButtonColor,
                out _);
            button.CustomMinimumSize = new Vector2(160, 0);
            _answers.AddChild(button);
        }
    }

    private void Say(string text, Color color)
    {
        _message.SetGameText(text);
        _message.AddThemeColorOverride("font_color", color);
    }
}
