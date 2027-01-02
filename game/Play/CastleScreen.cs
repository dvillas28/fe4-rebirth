using Fe4.Core.Data;
using Fe4.Core.Rules;
using Fe4.Game.Map;
using Fe4.Game.Menus;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Play;

/// <summary>Someone inside the castle.</summary>
/// <param name="Seat">From 0, row by row.</param>
/// <param name="Problem">Why it cannot be given orders, or null if it can.</param>
/// <param name="Commands">What can be done with it. At least one.</param>
/// <param name="OpenSheet">Shows all that is known of it.</param>
public sealed record CastleGuest(
    string Name, string Hp, int Seat, MapUnit Picture, string? Problem, IReadOnlyList<Choice> Commands, Action OpenSheet);

/// <summary>The inside of the home castle, over the whole screen: a seat for each character, and below, what it can do.</summary>
/// <remarks>As in the original, the player first chooses the seat and then the command. The mouse can do both at once.</remarks>
public partial class CastleScreen : GameWindow, IHinted
{
    private const int EdgeSeparation = 8;
    private const int SeatHeight = 80;
    private const int MaxSeatWidth = 290;
    private const int CommandWidth = 184;
    private const int MostHpWidth = 128;
    private const string HpTitle = "HP ";

    // Of the original's drawing: the carpet at the first rows, which stays free between the seats, and how many lines have to be seen.
    private const int CarpetWidth = 48;
    private const int LeastLines = 130;

    private readonly List<PixelPanel> _seats = [];
    private readonly List<Control> _aisles = [];
    private readonly List<PixelPanel> _bars = [];
    private readonly Dictionary<int, CastleGuest> _guests = [];
    private readonly HBoxContainer _commands = new();
    // With what they say when there is room for it.
    private readonly List<(Label Label, string Hp)> _hp = [];
    private readonly Label _message = Styled(" ", WindowStyle.SmallText, WindowStyle.Problem);
    private readonly Func<int> _frame = () => 0;
    private readonly Action _close = () => { };
    private readonly List<PixelPanel> _buttons = [];
    private ScreenBackdrop _backdrop = null!;
    private int _command;

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private CastleScreen()
    {
    }

    /// <param name="selected">The seat marked at first.</param>
    /// <param name="frame">Tells which standing frame the units show.</param>
    /// <param name="close">Goes back to the map.</param>
    public CastleScreen(IEnumerable<CastleGuest> guests, int selected, Func<int> frame, Action close)
    {
        (_frame, _close) = (frame, close);
        foreach (var guest in guests)
        {
            _guests.Add(guest.Seat, guest);
        }

        SetLook(WindowLook.DarkScreen);
        FillRoom();
        Lines.AddThemeConstantOverride("separation", 0);
        AddTitle();
        AddSeats();
        _commands.AddThemeConstantOverride("separation", 4);
        Lines.AddChild(Bar(_commands));
        SelectSeat(selected);
    }

    /// <summary>The seat marked.</summary>
    public int Seat { get; private set; }

    /// <summary>Where the command marked is on the screen.</summary>
    public Rect2 CommandArea => _commands.GetChild<Control>(_command).GetGlobalRect();

    /// <summary>Whether a command is being chosen, and not a seat.</summary>
    public bool IsChoosingCommand { get; private set; }

    /// <summary>The command marked, or null if a seat is being chosen.</summary>
    public string? SelectedCommand => IsChoosingCommand ? Guest!.Commands[_command].Text : null;

    public IReadOnlyList<ControlHint> Hints =>
    [
        new(ControlsScreen.ChooseInMenu, "Choose", Guest is { } guest && (!IsChoosingCommand || guest.Commands[_command].IsEnabled)),
        new(ControlsScreen.GoBack, "Back"),
        // See BattleControl.OpenMapMenuOrSkip.
        new(ControlsScreen.OpenMenu, "Menu", !IsChoosingCommand),
        new(ControlsScreen.ChangeTab, "Other unit", _guests.Keys.Any(seat => seat != Seat)),
        new(ControlsScreen.SeeUnitInCastle, "See unit", Guest is not null),
    ];

    /// <summary>What it says of whoever is marked, or of why something cannot be done.</summary>
    public string Message => _message.Text;

    /// <summary>Where each seat is on the screen.</summary>
    internal IReadOnlyList<Rect2> SeatPlaces => [.. _seats.Select(seat => seat.GetGlobalRect())];

    /// <summary>Where the carpet of the drawing goes, between the seats, in each row.</summary>
    internal IReadOnlyList<Rect2> Aisles => [.. _aisles.Select(aisle => aisle.GetGlobalRect())];

    /// <summary>The frames at the top and at the bottom.</summary>
    internal IReadOnlyList<Rect2> BarPlaces => [.. _bars.Select(bar => bar.GetGlobalRect())];

    private CastleGuest? Guest => _guests.GetValueOrDefault(Seat);

    public override void _EnterTree()
    {
        base._EnterTree();
        var style = this.Style() ?? throw new InvalidOperationException("The castle needs the pictures of GameScreens.");
        // These are light, so they can have the black letters.
        _bars.ForEach(bar => bar.Theme = style.ThemeOf(WindowLook.Screen, null));
        var pictures = style.Screens;
        _backdrop = new ScreenBackdrop(pictures, pictures["courtyard"], _ => ScreenLayout.Drawing) { LeastLines = LeastLines };
        AddChild(_backdrop);
        MoveChild(_backdrop, 0);
    }

    public override void _Ready()
    {
        GetViewport().SizeChanged += Fit;
        Fit();
    }

    public override void _ExitTree()
    {
        GetViewport().SizeChanged -= Fit;
        base._ExitTree();
    }

    public override void _Process(double delta)
    {
        foreach (var guest in _guests.Values)
        {
            guest.Picture.ShowFrame(_frame());
        }
    }

    /// <summary>Goes one seat over, also to empty ones, or to the next command.</summary>
    public void Move(int x, int y)
    {
        if (IsChoosingCommand)
        {
            this.Sound("menu-switch");
            SelectCommand(Mathf.PosMod(_command + (x != 0 ? x : y), _buttons.Count));
            return;
        }

        var column = Math.Clamp(Seat % CastleSeatData.Columns + x, 0, CastleSeatData.Columns - 1);
        var row = Math.Clamp(Seat / CastleSeatData.Columns + y, 0, CastleSeatData.Rows - 1);
        SelectSeat(row * CastleSeatData.Columns + column);
    }

    /// <summary>Goes to the next seat with someone, or to the one before with -1, and around at the ends.</summary>
    public void Jump(int step)
    {
        for (var i = 1; i <= CastleSeatData.SeatCount; i++)
        {
            var seat = Mathf.PosMod(Seat + i * step, CastleSeatData.SeatCount);
            if (_guests.ContainsKey(seat))
            {
                SelectSeat(seat);
                return;
            }
        }
    }

    public void Accept()
    {
        if (Guest is not { } guest)
        {
            return;
        }

        if (!IsChoosingCommand)
        {
            this.Sound(guest.Problem is null ? "confirm" : "invalid");
            IsChoosingCommand = true;
            SelectCommand(Math.Max(0, guest.Commands.ToList().FindIndex(command => command.IsEnabled)));
        }
        else if (guest.Commands[_command].IsEnabled)
        {
            this.Sound("accept");
            guest.Commands[_command].Choose();
        }
        else
        {
            this.Sound("invalid");
        }
    }

    /// <summary>Of who sits there, if anybody does.</summary>
    public void OpenSheet() => Guest?.OpenSheet();

    public void GoBack()
    {
        if (IsChoosingCommand)
        {
            this.Sound("cancel");
            SelectSeat(Seat);
        }
        else
        {
            _close();
        }
    }

    public override void _GuiInput(InputEvent @event)
    {
        // Out of everything, as with the windows over the map.
        if (IsClick(@event))
        {
            AcceptEvent();
            GoBack();
        }
    }

    /// <summary>Leaves the carpet of the drawing between the seats, and all of them on the screen.</summary>
    private void Fit()
    {
        foreach (var aisle in _aisles)
        {
            aisle.CustomMinimumSize = new Vector2(CarpetWidth * _backdrop.PixelUnit, 0);
        }

        var side = (GetViewportRect().Size.X - _aisles[0].CustomMinimumSize.X) / 2 - EdgeSeparation;
        var width = Math.Min(MaxSeatWidth, side / (CastleSeatData.Columns / 2));
        foreach (var seat in _seats)
        {
            seat.CustomMinimumSize = new Vector2(width, SeatHeight);
        }

        // The Japanese numbers of the original are wider, but they are still understood by themselves.
        var hasRoom = LabelText.WidestOf($"{HpTitle}88/88") <= MostHpWidth;
        foreach (var (label, hp) in _hp)
        {
            label.SetGameText(hasRoom ? hp : hp.Replace(HpTitle, ""));
        }
    }

    /// <summary>A frame from one side of the screen to the other.</summary>
    private MarginContainer Bar(Control content)
    {
        var frame = new PixelPanel { ThemeTypeVariation = WindowStyle.Inset, TextureFilter = TextureFilterEnum.Nearest, MouseFilter = MouseFilterEnum.Pass };
        content.TextureFilter = TextureFilterEnum.Linear;
        content.CustomMinimumSize = new Vector2(0, 40);
        frame.AddChild(content);
        _bars.Add(frame);
        var place = new MarginContainer { MouseFilter = MouseFilterEnum.Pass };
        foreach (var side in new[] { "left", "right", "top", "bottom" })
        {
            place.AddThemeConstantOverride($"margin_{side}", EdgeSeparation);
        }

        place.AddChild(frame);
        return place;
    }

    private void AddTitle()
    {
        var line = new HBoxContainer();
        var title = Text("Home castle", WindowStyle.TitleText);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        line.AddChild(title);
        _message.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _message.HorizontalAlignment = HorizontalAlignment.Center;
        _message.SizeFlagsStretchRatio = 3;
        line.AddChild(_message);
        var end = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.End, MouseFilter = MouseFilterEnum.Ignore };
        var back = StyledButton("Back", _close);
        back.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        end.AddChild(back);
        line.AddChild(end);
        Lines.AddChild(Bar(line));
    }

    private void AddSeats()
    {
        var rows = new VBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.Center,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        rows.AddThemeConstantOverride("separation", 0);
        for (var row = 0; row < CastleSeatData.Rows; row++)
        {
            var line = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore };
            line.AddThemeConstantOverride("separation", 0);
            for (var column = 0; column < CastleSeatData.Columns; column++)
            {
                if (column == CastleSeatData.Columns / 2)
                {
                    var aisle = new Control { MouseFilter = MouseFilterEnum.Ignore };
                    _aisles.Add(aisle);
                    line.AddChild(aisle);
                }

                line.AddChild(SeatAt(row * CastleSeatData.Columns + column));
            }

            rows.AddChild(line);
        }

        Lines.AddChild(rows);
    }

    private Control SeatAt(int index)
    {
        var guest = _guests.GetValueOrDefault(index);
        var seat = new PixelPanel { ThemeTypeVariation = WindowStyle.Row, TextureFilter = TextureFilterEnum.Nearest };
        _seats.Add(seat);
        seat.GuiInput += input =>
        {
            if (IsClick(input))
            {
                seat.AcceptEvent();
                SelectSeat(index);
                Accept();
            }
        };
        if (guest is null)
        {
            return seat;
        }

        var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, TextureFilter = TextureFilterEnum.Linear };
        line.AddThemeConstantOverride("separation", 4);
        line.AddChild(PlaceFor(guest.Picture));
        var texts = new VBoxContainer
        {
            MouseFilter = MouseFilterEnum.Ignore,
            Alignment = BoxContainer.AlignmentMode.Center,
            Modulate = guest.Problem is null ? Colors.White : new Color(1, 1, 1, WindowStyle.DimmedRow),
        };
        texts.AddThemeConstantOverride("separation", 0);
        texts.AddChild(Text(guest.Name, WindowStyle.LargeText));
        var hp = Styled(guest.Hp, WindowStyle.SmallText, WindowStyle.Dim);
        _hp.Add((hp, guest.Hp));
        texts.AddChild(hp);
        line.AddChild(texts);
        seat.AddChild(line);
        var plate = new PanelContainer { ThemeTypeVariation = WindowStyle.Plate, MouseFilter = MouseFilterEnum.Ignore };
        plate.AddChild(seat);
        return plate;
    }

    private void SelectSeat(int seat)
    {
        if (seat != Seat)
        {
            this.Sound("menu-switch");
        }

        (Seat, IsChoosingCommand) = (seat, false);
        for (var i = 0; i < _seats.Count; i++)
        {
            _seats[i].ThemeTypeVariation = i == seat ? WindowStyle.MarkedRow : WindowStyle.Row;
        }

        ShowCommands();
        Say(Guest?.Problem);
    }

    private void ShowCommands()
    {
        foreach (var old in _commands.GetChildren())
        {
            _commands.RemoveChild(old);
            old.QueueFree();
        }

        _buttons.Clear();
        var commands = Guest?.Commands ?? [];
        for (var i = 0; i < commands.Count; i++)
        {
            var index = i;
            var button = new PixelPanel
            {
                CustomMinimumSize = new Vector2(CommandWidth, 0),
                ThemeTypeVariation = WindowStyle.Row,
                TextureFilter = TextureFilterEnum.Nearest,
            };
            var text = Text(commands[i].Text, WindowStyle.LargeText);
            text.Modulate = commands[i].IsEnabled ? Colors.White : new Color(1, 1, 1, WindowStyle.DimmedRow);
            button.AddChild(text);
            button.GuiInput += input =>
            {
                if (IsClick(input))
                {
                    button.AcceptEvent();
                    IsChoosingCommand = true;
                    SelectCommand(index);
                    Accept();
                }
            };
            _commands.AddChild(button);
            _buttons.Add(button);
        }
    }

    private void SelectCommand(int command)
    {
        _command = command;
        for (var i = 0; i < _buttons.Count; i++)
        {
            _buttons[i].ThemeTypeVariation = i == command ? WindowStyle.MarkedRow : WindowStyle.Row;
        }

        Say(Guest!.Commands[command].Problem ?? Guest.Problem);
    }

    private void Say(string? problem) => _message.SetGameText(problem ?? " ");
}
