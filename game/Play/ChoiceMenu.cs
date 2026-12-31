using Fe4.Game.Menus;
using Fe4.Game.Style;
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

    /// <summary>Whether there is less to do with it than with the others, which makes it dimmer.</summary>
    public bool IsLimited => (Problem ?? Note) is not null;

    /// <summary>How to use what it changes, or null if there is nothing to add.</summary>
    public string? Hint { get; init; }

    /// <summary>What left, with -1, and right, with 1, do to the detail. Null if it is not something to change.</summary>
    public Action<int>? Change { get; init; }

    /// <summary>The way in which there is nothing more to change, -1 or 1. 0 if both do something.</summary>
    public int End { get; init; }

    /// <summary>What to say of it below the list.</summary>
    public string? Reason => Problem ?? Note ?? Hint;
}

/// <summary>A list to choose from, with the buttons or the mouse.</summary>
public partial class ChoiceMenu : GameWindow, IHinted
{
    /// <summary>How many rows fit in the lowest screen, with room for the reason.</summary>
    public const int MostRows = 13;

    // Enough for what the options say, so that the arrows do not move when it changes.
    private const int ChangeableWidth = 170;

    private readonly List<PixelPanel> _rows = [];
    private readonly IReadOnlyList<Choice> _choices;
    private readonly Label? _problem;
    private readonly VBoxContainer _list = new();
    private readonly ScrollContainer? _scroll;
    private readonly int _visibleRows;

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private ChoiceMenu() => _choices = [];

    /// <param name="choices">At least one. Below them it tells the reason of the marked one, if any has one.</param>
    /// <param name="selected">The one marked at first.</param>
    /// <param name="question">What to say above them, or null for nothing.</param>
    /// <param name="above">More to show above them, or null for nothing.</param>
    /// <param name="visibleRows">How many are seen at once. The list moves up and down if there are more.</param>
    /// <param name="scrolled">Where the list starts, which is what another one had in <see cref="Scrolled"/>.</param>
    public ChoiceMenu(
        IReadOnlyList<Choice> choices,
        int selected = 0,
        string? question = null,
        Control? above = null,
        int visibleRows = MostRows,
        int scrolled = 0)
    {
        _visibleRows = visibleRows;
        SetLook(WindowLook.Menu);
        _choices = choices;
        CustomMinimumSize = new Vector2(180, 0);
        Lines.AddThemeConstantOverride("separation", 0);
        _list.AddThemeConstantOverride("separation", 0);
        if (question is not null)
        {
            Lines.AddChild(Styled(question, WindowStyle.SmallText, WindowStyle.Problem));
        }

        if (above is not null)
        {
            Lines.AddChild(above);
        }

        for (var i = 0; i < choices.Count; i++)
        {
            AddRow(i);
        }

        if (choices.Count > visibleRows)
        {
            _scroll = Scrolling(_list);
            // Until it has its size, it does not know what is out of sight.
            _scroll.Resized += () =>
            {
                ScrollTo(scrolled);
                // Only the first time that it has a size.
                scrolled = 0;
                ShowRow(_scroll, () => Selected);
            };
            Lines.AddChild(_scroll);
        }
        else
        {
            Lines.AddChild(_list);
        }

        if (choices.Any(choice => choice.Reason is not null))
        {
            _problem = Styled(" ", WindowStyle.SmallText, WindowStyle.Problem);
            // A fallback font can change both dimensions. Reserve enough space for every reason.
            var size = Vector2.Zero;
            foreach (var choice in choices)
            {
                if (choice.Reason is { } reason)
                {
                    size = size.Max(LabelText.FontFor(reason).GetStringSize(reason, fontSize: WindowStyle.SmallText));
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

    /// <summary>Whether the marked one is a unit, and not something to do.</summary>
    public bool IsOfUnits => _choices[Selected].OpenSheet is not null;

    private bool CanChoose => _choices[Selected].IsEnabled;

    private bool CanChange => _choices[Selected] is { IsEnabled: true, Change: not null };

    public IReadOnlyList<ControlHint> Hints =>
    [
        new(ControlsScreen.ChooseInMenu, CanChange ? "Next value" : "Choose", CanChoose),
        new(ControlsScreen.GoBack, "Back"),
        .. _choices.Any(choice => choice.Change is not null) ? [new ControlHint(ControlsScreen.ChangeOptionBy(_choices[Selected].End), "Change value", CanChange)] : Array.Empty<ControlHint>(),
        .. _choices.Count(choice => choice.OpenSheet is not null) > 1 ? [new ControlHint(ControlsScreen.ChangeTab, "Other unit", IsOfUnits)] : Array.Empty<ControlHint>(),
        .. _choices.Any(choice => choice.OpenSheet is not null) ? [new ControlHint(ControlsScreen.SeeUnitInCastle, "See unit", IsOfUnits)] : Array.Empty<ControlHint>(),
    ];

    /// <summary>How far down the list is, or 0 if all of it is seen.</summary>
    public int Scrolled => _scroll?.ScrollVertical ?? 0;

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

    /// <summary>Changes the marked one, back with -1 and on with 1. Does nothing if it is not something to change.</summary>
    public void Change(int step)
    {
        if (_choices[Selected] is { IsEnabled: true, Change: { } change })
        {
            this.Sound(SelectionSound);
            change(step);
        }
    }

    /// <summary>Does nothing if the marked one is not about a unit.</summary>
    public void OpenSheet() => _choices[Selected].OpenSheet?.Invoke();

    /// <summary>Marks the next choice, down with 1 and up with -1, and around at the ends.</summary>
    public void Move(int step) => Select(Mathf.PosMod(Selected + step, _choices.Count));

    public override void _Ready()
    {
        // Only now do the rows have the height of the style.
        if (_scroll is not null)
        {
            _scroll.CustomMinimumSize = new Vector2(0, _visibleRows * _rows.Max(row => row.GetCombinedMinimumSize().Y));
        }
    }

    /// <summary>As with <see cref="GameWindow.ShowRow"/>, the rows have no place until later.</summary>
    private void ScrollTo(int scrolled)
    {
        if (scrolled > 0)
        {
            Callable.From(() =>
            {
                if (IsInstanceValid(this) && IsInsideTree())
                {
                    _scroll!.ScrollVertical = scrolled;
                }
            }).CallDeferred();
        }
    }

    private void AddRow(int index)
    {
        var choice = _choices[index];
        var row = new PixelPanel { ThemeTypeVariation = WindowStyle.Row, TextureFilter = TextureFilterEnum.Nearest };
        var line = Pair(choice.Text, choice.Detail ?? "", size: WindowStyle.LargeText);
        line.TextureFilter = TextureFilterEnum.Linear;
        line.GetChild<Label>(1).ThemeTypeVariation = WindowStyle.Dim;
        if (choice.Change is not null)
        {
            AddArrows(index, line);
        }

        line.Modulate = choice.IsLimited ? new Color(1, 1, 1, WindowStyle.DimmedRow) : Colors.White;
        row.AddChild(line);
        row.GuiInput += input => ReadMouse(index, row, input);
        _list.AddChild(row);
        _rows.Add(row);
    }

    /// <summary>Puts the detail between two arrows for the mouse.</summary>
    private void AddArrows(int index, HBoxContainer line)
    {
        var value = line.GetChild<Label>(1);
        value.CustomMinimumSize = new Vector2(ChangeableWidth, 0);
        value.HorizontalAlignment = HorizontalAlignment.Center;
        line.RemoveChild(value);
        var box = new HBoxContainer { MouseFilter = MouseFilterEnum.Pass };
        box.AddThemeConstantOverride("separation", 0);
        box.AddChild(Arrow("‹", -1));
        box.AddChild(value);
        box.AddChild(Arrow("›", 1));
        line.AddChild(box);

        Label Arrow(string text, int step)
        {
            // The row still has to know that the mouse is over it.
            var arrow = Text(text, WindowStyle.LargeText);
            (arrow.MouseFilter, arrow.CustomMinimumSize) = (MouseFilterEnum.Pass, new Vector2(32, 0));
            arrow.HorizontalAlignment = HorizontalAlignment.Center;
            arrow.GuiInput += input =>
            {
                if (IsClick(input))
                {
                    arrow.AcceptEvent();
                    Select(index);
                    Change(step);
                }
            };
            return arrow;
        }
    }

    private void ReadMouse(int index, PixelPanel row, InputEvent input)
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
            _rows[i].ThemeTypeVariation = i == index ? WindowStyle.MarkedRow : WindowStyle.Row;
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
