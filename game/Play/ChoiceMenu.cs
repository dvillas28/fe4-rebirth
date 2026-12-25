using Godot;

namespace Fe4.Game.Play;

/// <param name="Detail">Smaller, at the end of the line.</param>
/// <param name="IsEnabled">If not, it is shown but cannot be chosen.</param>
public sealed record Choice(string Text, Action Choose, string? Detail = null, bool IsEnabled = true);

/// <summary>A list to choose from, with the buttons or the mouse.</summary>
public partial class ChoiceMenu : GameWindow
{
    private readonly List<(PanelContainer Row, StyleBoxFlat Style)> _rows = [];
    private readonly IReadOnlyList<Choice> _choices;

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private ChoiceMenu() => _choices = [];

    /// <param name="choices">At least one enabled.</param>
    /// <param name="selected">The one marked at first. If it is not enabled, the next one that is.</param>
    public ChoiceMenu(IReadOnlyList<Choice> choices, int selected = 0)
        : base(null)
    {
        _choices = choices;
        CustomMinimumSize = new Vector2(180, 0);
        Lines.AddThemeConstantOverride("separation", 0);
        for (var i = 0; i < choices.Count; i++)
        {
            AddRow(i);
        }

        Selected = selected - 1;
        Move(1);
    }

    /// <summary>Tells that another one is marked.</summary>
    public event Action? Changed;

    public int Selected { get; private set; }

    public string SelectedText => _choices[Selected].Text;

    public void Choose() => _choices[Selected].Choose();

    /// <summary>Marks the next enabled choice, down with 1 and up with -1, and around at the ends.</summary>
    public void Move(int step)
    {
        for (var i = 1; i <= _choices.Count; i++)
        {
            var next = Mathf.PosMod(Selected + i * step, _choices.Count);
            if (_choices[next].IsEnabled)
            {
                Select(next);
                return;
            }
        }
    }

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
        line.Modulate = choice.IsEnabled ? Colors.White : new Color(1, 1, 1, 0.4f);
        row.AddChild(line);
        row.GuiInput += input => ReadMouse(index, row, input);
        Lines.AddChild(row);
        _rows.Add((row, style));
    }

    private void ReadMouse(int index, PanelContainer row, InputEvent input)
    {
        if (!_choices[index].IsEnabled)
        {
            return;
        }

        if (input is InputEventMouseMotion && index != Selected)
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

    private void Select(int index)
    {
        Selected = index;
        for (var i = 0; i < _rows.Count; i++)
        {
            _rows[i].Style.BgColor = i == index ? Highlight : Colors.Transparent;
        }

        Changed?.Invoke();
    }
}
