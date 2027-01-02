using System.Collections.Immutable;
using Fe4.Game.Map;
using Fe4.Game.Play;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Menus;

/// <summary>Something the player can do, and how to do it with each device.</summary>
/// <param name="Actions">Those of the project's input map that do it, in the order in which their buttons are named.</param>
public sealed record ControlRow(string Name, string Mouse, string Keyboard, string Gamepad, params ImmutableArray<string> Actions)
{
    /// <summary>One button of each device, for where there is only room for that. Null if the row has none.</summary>
    public ShortNames Short { get; init; } = new(null, null, null);
}

public sealed record ShortNames(string? Mouse, string? Keyboard, string? Gamepad)
{
    /// <summary>Null if that device has none.</summary>
    public string? For(InputDevice device) => device switch
    {
        InputDevice.Mouse => Mouse,
        InputDevice.Keyboard => Keyboard,
        InputDevice.Gamepad => Gamepad,
        _ => null,
    };
}

/// <param name="Notes">What to say above the rows: a title and a text for each one.</param>
public sealed record ControlPage(string Name, ImmutableArray<ControlRow> Rows, params ImmutableArray<(string Title, string Text)> Notes)
{
    /// <summary>What to say above the names of the rows.</summary>
    public string Heading { get; init; } = "";
}

/// <summary>How the game is played with the mouse, the keyboard and a gamepad.</summary>
/// <remarks>docs/guide/playing.md has the same. The tests compare the buttons with the project's input map,
/// but not what is clicked nor what the names of the rows say.</remarks>
public partial class ControlsScreen : GameWindow, IHinted
{
    // Those that are also named elsewhere.
    public static readonly ControlRow ChooseOnMap = new("Choose a unit or a tile", "Left click", "Enter, Space or Z", "A", "accept")
    {
        Short = new("Left click", "Enter", "A"),
    };

    public static readonly ControlRow GoBack = new("Go back", "Right click", "Esc, Backspace or X", "B", "cancel")
    {
        Short = new("Right click", "Esc", "B"),
    };

    public static readonly ControlRow OpenMenu = new("Open the menu", "Click an empty tile", "M, or an empty tile", "Start, or an empty tile", "open_menu")
    {
        Short = new(null, "M", "Start"),
    };

    public static readonly ControlRow SeeUnit = new("See everything about a unit", "Right click it", "R", "Y", "unit_sheet")
    {
        Short = new("Right click", "R", "Y"),
    };

    public static readonly ControlRow NextUnit = new("Next unit that can act", "—", "E or Tab", "RB", "next_unit", "cycle_units")
    {
        Short = new(null, "E", "RB"),
    };

    public static readonly ControlRow PreviousUnit = new("Previous unit that can act", "—", "Q or Shift+Tab", "LB", "previous_unit", "cycle_units")
    {
        Short = new(null, "Q", "LB"),
    };

    public static readonly ControlRow SwitchDanger = new("Show or hide the danger zone", "Click the wheel", "F", "Back", "danger_zone")
    {
        Short = new("Wheel click", "F", "Back"),
    };

    public static readonly ControlRow MarkEnemy = new("Mark an enemy, or unmark it", "Click it with the wheel", "F on it", "Back on it", "danger_zone")
    {
        Short = new("Wheel click", "F", "Back"),
    };

    public static readonly ControlRow Attack = new("Attack", "Click Attack or the enemy", "Enter, Space or Z", "A", "accept")
    {
        Short = new("Click the enemy", "Enter", "A"),
    };

    public static readonly ControlRow ChangeWeaponInClassic = new("Change the weapon (classic)", "Click ‹ or ›", "Left and right", "D-pad or left stick", "cursor_left", "cursor_right")
    {
        Short = new("Click ‹ or ›", "Left, right", "Left, right"),
    };

    public static readonly ControlRow ChangeEnemyInClassic = new("Change the enemy (classic)", "Click another enemy", "Up and down", "D-pad or left stick", "cursor_up", "cursor_down")
    {
        Short = new("Click another", "Up, down", "Up, down"),
    };

    public static readonly ControlRow ChangeWeaponInModern = new("Change the weapon (modern)", "Click ‹ or ›", "Arrows", "D-pad or left stick", "cursor_left", "cursor_right", "cursor_up", "cursor_down")
    {
        Short = new("Click ‹ or ›", "Arrows", "D-pad"),
    };

    public static readonly ControlRow ChooseInMenu = new("Choose", "Left click", "Enter, Space or Z", "A", "accept")
    {
        // Anywhere else, a click goes back.
        Short = new("Click it", "Enter", "A"),
    };

    public static readonly ControlRow ChangeOption = new("Change an option", "Click ‹ or ›", "Left and right", "D-pad or left stick", "cursor_left", "cursor_right")
    {
        Short = new("Click ‹ or ›", "Left, right", "Left, right"),
    };

    /// <summary>The same, for an option that may be at one of its ends.</summary>
    /// <param name="end">See <see cref="Choice.End"/>.</param>
    public static ControlRow ChangeOptionBy(int end) => end switch
    {
        < 0 => ChangeOption with { Short = new("Click ›", "Right", "Right") },
        > 0 => ChangeOption with { Short = new("Click ‹", "Left", "Left") },
        _ => ChangeOption,
    };

    public static readonly ControlRow FirstRow = new("First row", "—", "F", "Back", "danger_zone")
    {
        Short = new(null, "F", "Back"),
    };

    public static readonly ControlRow LastRow = new("Last row", "—", "M", "Start", "open_menu")
    {
        Short = OpenMenu.Short,
    };

    public static readonly ControlRow JumpRows = new("Move one screen up or down", "—", "Q and E", "LB and RB", "previous_unit", "next_unit")
    {
        Short = new(null, "Q, E", "LB, RB"),
    };

    public static readonly ControlRow ChangeTab = new("Change the tab or the unit", "Click the tab, < or >", "Q and E", "LB and RB", "previous_unit", "next_unit")
    {
        Short = new(null, "Q, E", "LB, RB"),
    };

    public static readonly ControlRow SeeUnitInCastle = new("See a unit in the castle", "Choose Status", "R", "Y", "unit_sheet")
    {
        Short = new(null, "R", "Y"),
    };

    public static readonly ControlRow Hurry = new("Go on, or hurry what is shown", "Left click", "Enter, Space or Z", "A", "accept")
    {
        Short = new("Left click", "Enter", "A"),
    };

    public static readonly ImmutableArray<ControlPage> Pages =
    [
        new(
            "Map",
            [
                ChooseOnMap,
                GoBack,
                OpenMenu,
                new("Open your castle", "Click its walls", "Choose its walls", "Choose its walls"),
                SeeUnit,
                NextUnit,
                PreviousUnit,
                new("Move the cursor", "Point", "Arrows", "D-pad or left stick", "cursor_left", "cursor_right", "cursor_up", "cursor_down"),
                new("Move the cursor faster", "—", "Hold Shift", "Hold X", "cursor_fast"),
                new("Move the camera", "Drag, or go to the edge", "W, A, S and D", "Right stick", "camera_up", "camera_left", "camera_down", "camera_right", "camera_drag"),
                new("Zoom in and out", "Wheel", "+ and -", "RT and LT", "zoom_in", "zoom_out"),
                SwitchDanger,
                MarkEnemy,
            ]),
        new(
            "Attacking",
            [
                Attack,
                ChangeWeaponInClassic,
                ChangeEnemyInClassic,
                ChangeWeaponInModern,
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
                ChooseInMenu,
                GoBack,
                ChangeOption,
                ChangeTab,
                SeeUnitInCastle,
                Hurry,
                new("Open or close the log", "Click Log or Back", "H", "Y", "conversation_log"),
                new("Move the log", "Wheel", "Up and down", "D-pad or left stick", "cursor_up", "cursor_down"),
                new("Move the log a page", "—", "Q and E", "LB and RB", "previous_unit", "next_unit"),
                new("Skip the conversation", "Click Skip", "M", "Start", "open_menu"),
                new("Skip the whole event", "Click Skip event", "F", "Back", "skip_event"),
            ]),
        new(
            "Units",
            [
                new("Go to the unit or castle", "Click the row", "Enter, Space or Z", "A", "accept"),
                SeeUnit,
                new("Change the page", "Click < or >", "Left and right", "D-pad or left stick", "cursor_left", "cursor_right"),
                FirstRow,
                LastRow,
                JumpRows,
                new("Sort by a column", "Click its heading", "Enter, Space or Z", "A", "accept"),
                new("Sort backwards", "Click it again", "R", "Y", "unit_sheet"),
                GoBack,
            ],
            ("Rows", "Use up and down or the wheel. Closing a unit's sheet returns to the same row."),
            ("Sorting", "Go up from the first row to choose a column. Sort by name for the order units joined.")),
    ];

    private const int RowHeight = 36;

    // The same with the controls also at the bottom of the screen. The letters still have room.
    private const int LowRowHeight = 33;
    private const int Separation = 10;
    private const int LowSeparation = 6;

    // Of the page with the most, so that the window stays as it is.
    private const int MostRows = 14;

    // Those of the action, the mouse, the keyboard and the gamepad. With them the window fits in the narrowest screen.
    private static readonly ImmutableArray<int> ColumnWidths = [340, 292, 288, 254];

    private readonly PixelPanel[] _tabs = new PixelPanel[Pages.Length];
    private readonly VBoxContainer _page = new() { CustomMinimumSize = new Vector2(0, MostRows * RowHeight) };
    private int _rowHeight = RowHeight;

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private ControlsScreen()
    {
    }

    /// <param name="close">Goes back to what was there before.</param>
    public ControlsScreen(Action close)
    {
        SetLook(WindowLook.Menu);
        IsInMiddle = true;
        Lines.AddThemeConstantOverride("separation", Separation);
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

    public IReadOnlyList<ControlHint> Hints => [new(GoBack, "Back"), new(ChangeTab, "Other page")];

    public override void _EnterTree()
    {
        base._EnterTree();
        GetViewport().SizeChanged += Fit;
        Fit();
    }

    public override void _ExitTree()
    {
        GetViewport().SizeChanged -= Fit;
        base._ExitTree();
    }

    private void Fit()
    {
        var height = this.Room().Y < GetViewportRect().Size.Y ? LowRowHeight : RowHeight;
        if (height == _rowHeight)
        {
            return;
        }

        _rowHeight = height;
        Lines.AddThemeConstantOverride("separation", height == LowRowHeight ? LowSeparation : Separation);
        _page.CustomMinimumSize = new Vector2(0, MostRows * _rowHeight);
        foreach (var row in _page.GetChildren().OfType<PanelContainer>())
        {
            row.CustomMinimumSize = new Vector2(0, _rowHeight);
        }

        // Later, because what is inside does not have its new height yet, and Godot only makes the window higher by itself.
        Callable.From(PlaceInMiddle).CallDeferred();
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
        var row = new PanelContainer { CustomMinimumSize = new Vector2(0, _rowHeight), ThemeTypeVariation = WindowStyle.Stripe };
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
