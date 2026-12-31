using System.Collections.Immutable;
using Fe4.Game.Play;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Menus;

/// <summary>Something the player can do, and how to do it with each device.</summary>
/// <param name="Actions">Those of the project's input map that do it, in the order in which their buttons are named.</param>
public sealed record ControlRow(string Name, string Mouse, string Keyboard, string Gamepad, params ImmutableArray<string> Actions);

/// <param name="Notes">What to say above the rows: a title and a text for each one.</param>
public sealed record ControlPage(string Name, ImmutableArray<ControlRow> Rows, params ImmutableArray<(string Title, string Text)> Notes)
{
    /// <summary>What to say above the names of the rows.</summary>
    public string Heading { get; init; } = "";
}

/// <summary>How the game is played with the mouse, the keyboard and a gamepad.</summary>
/// <remarks>docs/guide/playing.md has the same. The tests compare the buttons with the project's input map,
/// but not what is clicked nor what the names of the rows say.</remarks>
public partial class ControlsScreen : GameWindow
{
    public static readonly ImmutableArray<ControlPage> Pages =
    [
        new(
            "Map",
            [
                new("Choose a unit or a tile", "Left click", "Enter, Space or Z", "A", "accept"),
                new("Go back", "Right click", "Esc, Backspace or X", "B", "cancel"),
                new("Open the menu", "Click an empty tile", "M, or an empty tile", "Start, or an empty tile", "open_menu"),
                new("Open your castle", "Click its walls", "Choose its walls", "Choose its walls"),
                new("See everything about a unit", "Right click it", "R", "Y", "unit_sheet"),
                new("Next unit that can act", "—", "E or Tab", "RB", "next_unit", "cycle_units"),
                new("Previous unit that can act", "—", "Q or Shift+Tab", "LB", "previous_unit", "cycle_units"),
                new("Move the cursor", "Point", "Arrows", "D-pad or left stick", "cursor_left", "cursor_right", "cursor_up", "cursor_down"),
                new("Move the cursor faster", "—", "Hold Shift", "Hold X", "cursor_fast"),
                new("Move the camera", "Drag, or go to the edge", "W, A, S and D", "Right stick", "camera_up", "camera_left", "camera_down", "camera_right", "camera_drag"),
                new("Zoom in and out", "Wheel", "+ and -", "RT and LT", "zoom_in", "zoom_out"),
                new("Show or hide the danger zone", "Click the wheel", "F", "Back", "danger_zone"),
                new("Mark an enemy, or unmark it", "Click it with the wheel", "F on it", "Back on it", "danger_zone"),
            ]),
        new(
            "Attacking",
            [
                new("Attack", "Click Attack or the enemy", "Enter, Space or Z", "A", "accept"),
                new("Change the weapon (classic)", "Click ‹ or ›", "Left and right", "D-pad or left stick", "cursor_left", "cursor_right"),
                new("Change the enemy (classic)", "Click another enemy", "Up and down", "D-pad or left stick", "cursor_up", "cursor_down"),
                new("Change the weapon (modern)", "Click ‹ or ›", "Arrows", "D-pad or left stick", "cursor_left", "cursor_right", "cursor_up", "cursor_down"),
                new("Go back", "Right click or Back", "Esc, Backspace or X", "B", "cancel"),
            ],
            ("Classic", "Choose the unit and the tile where it goes. Then choose Attack, the weapon and the enemy. In the forecast, left and right change the weapon, and up and down change the enemy."),
            ("Modern", "Choose the unit and then the enemy. The unit goes to the tile that takes the least movement, with a weapon that reaches from there."),
            ("Both", "You can always use either one. Healing with a staff works in the same two ways."))
        {
            Heading = "In the forecast",
        },
        new(
            "Menus and conversations",
            [
                new("Choose", "Left click", "Enter, Space or Z", "A", "accept"),
                new("Go back", "Right click", "Esc, Backspace or X", "B", "cancel"),
                new("Change an option", "Click ‹ or ›", "Left and right", "D-pad or left stick", "cursor_left", "cursor_right"),
                new("Change the tab or the unit", "Click the tab, < or >", "Q and E", "LB and RB", "previous_unit", "next_unit"),
                new("See a unit in the castle", "Choose Status", "R", "Y", "unit_sheet"),
                new("Go on, or hurry what is shown", "Left click", "Enter, Space or Z", "A", "accept"),
                new("Open or close the conversation log", "Click Log or Back", "H", "Y", "conversation_log"),
                new("Move the conversation log", "Wheel", "Up and down", "D-pad or left stick", "cursor_up", "cursor_down"),
                new("Move it a page", "—", "Q and E", "LB and RB", "previous_unit", "next_unit"),
                new("Skip the conversation", "Click Skip", "M", "Start", "open_menu"),
                new("Skip the whole event", "Click Skip event", "F", "Back", "skip_event"),
            ]),
    ];

    private const int RowHeight = 36;

    // Enough for the page with the most, so that the window stays as it is.
    private const int PageHeight = 504;

    // Those of the action, the mouse, the keyboard and the gamepad. With them the window fits in the narrowest screen.
    private static readonly ImmutableArray<int> ColumnWidths = [340, 292, 288, 254];

    private readonly PixelPanel[] _tabs = new PixelPanel[Pages.Length];
    private readonly VBoxContainer _page = new() { CustomMinimumSize = new Vector2(0, PageHeight) };

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private ControlsScreen()
    {
    }

    /// <param name="close">Goes back to what was there before.</param>
    public ControlsScreen(Action close)
    {
        SetLook(WindowLook.Menu);
        Lines.AddThemeConstantOverride("separation", 10);
        var top = new HBoxContainer();
        var title = Text("Controls", WindowStyle.TitleText);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        top.AddChild(title);
        var back = StyledButton("Back", close);
        back.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        top.AddChild(back);
        Lines.AddChild(top);
        var tabs = new HBoxContainer();
        tabs.AddThemeConstantOverride("separation", 8);
        for (var i = 0; i < Pages.Length; i++)
        {
            var index = i;
            var tab = StyledButton(Pages[i].Name, () => Show(index));
            // Otherwise the longest name would have a wider tab.
            tab.CustomMinimumSize = new Vector2(240, 0);
            tabs.AddChild(tab);
            _tabs[i] = tab;
        }

        Lines.AddChild(tabs);
        _page.AddThemeConstantOverride("separation", 0);
        Lines.AddChild(_page);
        Lines.AddChild(Styled("The gamepad's buttons are named as on an Xbox controller.", WindowStyle.SmallText, WindowStyle.Dim));
        Show(0);
        SetAnchorsPreset(LayoutPreset.Center);
        (GrowHorizontal, GrowVertical) = (GrowDirection.Both, GrowDirection.Both);
    }

    /// <summary>The place of the page shown.</summary>
    public int Page { get; private set; }

    /// <summary>Goes to the next page, or to the one before with -1, and around at the ends.</summary>
    public void Jump(int step) => Show(Mathf.PosMod(Page + step, Pages.Length));

    private void Show(int page)
    {
        if (page != Page)
        {
            this.Sound("menu-switch");
        }

        Page = page;
        for (var i = 0; i < _tabs.Length; i++)
        {
            _tabs[i].ThemeTypeVariation = i == page ? WindowStyle.MainButton : WindowStyle.Button;
            _tabs[i].GetChild<Label>(0).ThemeTypeVariation = i == page ? WindowStyle.MainButtonText : WindowStyle.ButtonText;
        }

        Empty(_page);
        foreach (var (title, text) in Pages[page].Notes)
        {
            AddNote(title, text);
        }

        AddRow([Pages[page].Heading, "Mouse", "Keyboard", "Gamepad"], isStriped: false, WindowStyle.Dim);
        for (var i = 0; i < Pages[page].Rows.Length; i++)
        {
            var row = Pages[page].Rows[i];
            AddRow([row.Name, row.Mouse, row.Keyboard, row.Gamepad], isStriped: i % 2 == 0);
        }
    }

    private void AddNote(string title, string text)
    {
        var line = new HBoxContainer();
        line.AddThemeConstantOverride("separation", 0);
        var name = Styled(title, WindowStyle.SmallText, WindowStyle.Dim);
        name.CustomMinimumSize = new Vector2(120, 0);
        name.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        line.AddChild(name);
        var label = Text(text, WindowStyle.SmallText);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        line.AddChild(label);
        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 12);
        margin.AddThemeConstantOverride("margin_right", 12);
        margin.AddThemeConstantOverride("margin_bottom", 10);
        margin.AddChild(line);
        _page.AddChild(margin);
    }

    /// <param name="style">Of all its texts, or null for the one of each column.</param>
    private void AddRow(ReadOnlySpan<string> texts, bool isStriped, string? style = null)
    {
        var row = new PanelContainer { CustomMinimumSize = new Vector2(0, RowHeight), ThemeTypeVariation = WindowStyle.Stripe };
        if (!isStriped)
        {
            // It takes the same room, but nothing is seen.
            row.SelfModulate = Colors.Transparent;
        }

        var line = new HBoxContainer();
        line.AddThemeConstantOverride("separation", 0);
        for (var i = 0; i < texts.Length; i++)
        {
            var label = Styled(texts[i], WindowStyle.SmallText, style ?? (i == 0 ? "" : WindowStyle.Dim));
            label.CustomMinimumSize = new Vector2(ColumnWidths[i], 0);
            line.AddChild(label);
        }

        row.AddChild(line);
        _page.AddChild(row);
    }
}
