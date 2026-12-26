using Godot;

namespace Fe4.Game.Play;

/// <param name="Detail">Smaller, at the end of the line.</param>
/// <param name="Problem">Why it cannot be chosen, or null if it can.</param>
/// <param name="Note">Why there is less to do with it than with the others, or null if there is not.</param>
/// <param name="OpenSheet">Shows the sheet of the unit it is about, if it is about one.</param>
public sealed record Choice(
    string Text, Action Choose, string? Detail = null, string? Problem = null, string? Note = null, Action? OpenSheet = null)
{
    public bool IsEnabled => Problem is null;

    /// <summary>What to say of it below the list.</summary>
    public string? Reason => Problem ?? Note;
}

/// <summary>A list to choose from, with the buttons or the mouse.</summary>
public partial class ChoiceMenu : GameWindow
{
    // As many as fit in the lowest screen, with room for the reason.
    private const int VisibleRows = 14;

    private readonly List<(PanelContainer Row, StyleBoxFlat Style)> _rows = [];
    private readonly IReadOnlyList<Choice> _choices;
    private readonly Label? _problem;
    private readonly VBoxContainer _list = new();
    private readonly ScrollContainer? _scroll;

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private ChoiceMenu() => _choices = [];

    /// <param name="choices">At least one. Below them it tells the reason of the marked one, if any has one.</param>
    /// <param name="selected">The one marked at first.</param>
    /// <param name="question">What to say above them, or null for nothing.</param>
    public ChoiceMenu(IReadOnlyList<Choice> choices, int selected = 0, string? question = null)
        : base(null)
    {
        _choices = choices;
        CustomMinimumSize = new Vector2(180, 0);
        Lines.AddThemeConstantOverride("separation", 0);
        _list.AddThemeConstantOverride("separation", 0);
        if (question is not null)
        {
            Lines.AddChild(Text(question, color: ProblemColor));
        }

        for (var i = 0; i < choices.Count; i++)
        {
            AddRow(i);
        }

        if (choices.Count > VisibleRows)
        {
            _scroll = Scrolling(_list);
            _scroll.CustomMinimumSize = new Vector2(0, VisibleRows * _rows[0].Row.GetCombinedMinimumSize().Y);
            Lines.AddChild(_scroll);
        }
        else
        {
            Lines.AddChild(_list);
        }

        if (choices.Any(choice => choice.Reason is not null))
        {
            _problem = Text(" ", color: ProblemColor);
            // A fallback font can change both dimensions. Reserve enough space for every reason.
            var size = Vector2.Zero;
            foreach (var choice in choices)
            {
                if (choice.Reason is { } reason)
                {
                    size = size.Max(LabelText.FontFor(reason).GetStringSize(reason, fontSize: SmallText));
                }
            }

            _problem.CustomMinimumSize = size;
            Lines.AddChild(_problem);
        }

        Select(selected);
    }

    /// <summary>Tells that another one is marked.</summary>
    public event Action? Changed;

    internal string CursorSound { get; set; } = "menu-cursor";

    internal string SelectionSound { get; init; } = "accept";

    public int Selected { get; private set; }

    public string SelectedText => _choices[Selected].Text;

    /// <summary>Whether another menu came out of this one. The mouse then marks nothing here, but it can still choose.</summary>
    public bool IsBehind { get; set; }

    /// <summary>Does nothing if it cannot be chosen.</summary>
    public void Choose()
    {
        if (_choices[Selected].IsEnabled)
        {
            this.Sound(SelectionSound);
            _choices[Selected].Choose();
        }
    }

    /// <summary>Does nothing if the marked one is not about a unit.</summary>
    public void OpenSheet() => _choices[Selected].OpenSheet?.Invoke();

    /// <summary>Marks the next choice, down with 1 and up with -1, and around at the ends.</summary>
    public void Move(int step) => Select(Mathf.PosMod(Selected + step, _choices.Count));

    private void AddRow(int index)
    {
        var choice = _choices[index];
        var style = new StyleBoxFlat { BgColor = Colors.Transparent };
        style.SetCornerRadiusAll(4);
        style.ContentMarginLeft = style.ContentMarginRight = 12;
        style.ContentMarginTop = style.ContentMarginBottom = 4;
        var row = new PanelContainer();
        row.AddThemeStyleboxOverride("panel", style);
        var line = Pair(choice.Text, choice.Detail ?? "", Dim);
        line.Modulate = choice.Reason is null ? Colors.White : new Color(1, 1, 1, 0.4f);
        row.AddChild(line);
        row.GuiInput += input => ReadMouse(index, row, input);
        _list.AddChild(row);
        _rows.Add((row, style));
    }

    private void ReadMouse(int index, PanelContainer row, InputEvent input)
    {
        if (input is InputEventMouseMotion && index != Selected && !IsBehind)
        {
            Select(index);
        }
        else if (IsClick(input))
        {
            row.AcceptEvent();
            Select(index);
            Choose();
        }
    }

    /// <summary>Marks a choice by its place in the list.</summary>
    public void Select(int index)
    {
        if (index != Selected)
        {
            this.Sound(CursorSound);
        }

        Selected = index;
        for (var i = 0; i < _rows.Count; i++)
        {
            _rows[i].Style.BgColor = i == index ? Highlight : Colors.Transparent;
        }

        if (_scroll is not null)
        {
            ShowRow(_scroll, () => Selected);
        }

        if (_problem is not null)
        {
            _problem.SetGameText(_choices[index].Reason ?? " ");
        }

        Changed?.Invoke();
    }
}
