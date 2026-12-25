using Fe4.Core.Data;
using Fe4.Core.Rules;
using Fe4.Game.Map;
using Godot;

namespace Fe4.Game.Play;

/// <summary>Someone inside the castle.</summary>
/// <param name="Seat">From 0, row by row.</param>
/// <param name="Problem">Why it cannot be asked to do anything, or null if it can.</param>
/// <param name="Commands">What can be asked of it. Empty if nothing can.</param>
public sealed record CastleGuest(string Name, string Hp, int Seat, MapUnit Picture, string? Problem, IReadOnlyList<Choice> Commands);

/// <summary>The inside of the home castle, over the whole screen: a seat for each character, and below, what it can do.</summary>
/// <remarks>As in the original, the player first chooses the seat and then the command. The mouse can do both at once.</remarks>
public partial class CastleScreen : GameWindow
{
    private const int NameSize = 24;
    private const int HpSize = 22;
    private const int PictureScale = 3;
    private const int RowSeparation = 6;

    // The aisle in the middle, where the original has the carpet.
    private const int AisleWidth = 36;

    // Wider screens leave the rest at the sides.
    private const int MaxWidth = 1240;

    private static readonly Color Floor = new(0.11f, 0.12f, 0.17f);
    private static readonly Color Taken = new(0.19f, 0.21f, 0.3f);
    private static readonly Color Empty = new(0.14f, 0.15f, 0.21f);
    private static readonly Color CommandColor = new(0.22f, 0.24f, 0.34f);

    private readonly List<StyleBoxFlat> _seats = [];
    private readonly Dictionary<int, CastleGuest> _guests = [];
    private readonly HBoxContainer _commands = new();
    private readonly Label _message = Text(" ", HpSize);
    private readonly Func<int> _frame = () => 0;
    private readonly Action _close = () => { };
    private readonly List<StyleBoxFlat> _buttons = [];
    private int _command;

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private CastleScreen()
    {
    }

    /// <param name="selected">The seat marked at first.</param>
    /// <param name="frame">Tells which standing frame the units show.</param>
    /// <param name="close">Goes back to the map.</param>
    public CastleScreen(IEnumerable<CastleGuest> guests, int selected, Func<int> frame, Action close)
        : base(null)
    {
        (_frame, _close) = (frame, close);
        foreach (var guest in guests)
        {
            _guests.Add(guest.Seat, guest);
        }

        AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = Floor });
        SetAnchorsPreset(LayoutPreset.FullRect);
        Lines.CustomMinimumSize = new Vector2(MaxWidth, 0);
        Lines.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        Lines.Alignment = BoxContainer.AlignmentMode.Center;
        Lines.AddThemeConstantOverride("separation", 8);
        AddTitle();
        AddSeats();
        _commands.AddThemeConstantOverride("separation", 10);
        _commands.CustomMinimumSize = new Vector2(0, 48);
        Lines.AddChild(_commands);
        SelectSeat(selected);
    }

    /// <summary>The seat marked.</summary>
    public int Seat { get; private set; }

    /// <summary>Whether a command is being chosen, and not a seat.</summary>
    public bool IsChoosingCommand { get; private set; }

    /// <summary>The command marked, or null if a seat is being chosen.</summary>
    public string? SelectedCommand => IsChoosingCommand ? Guest!.Commands[_command].Text : null;

    /// <summary>What it says of whoever is marked, or of why something cannot be done.</summary>
    public string Message => _message.Text;

    private CastleGuest? Guest => _guests.GetValueOrDefault(Seat);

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
        if (Guest is not { Commands.Count: > 0 } guest)
        {
            return;
        }

        if (!IsChoosingCommand)
        {
            IsChoosingCommand = true;
            SelectCommand(Math.Max(0, guest.Commands.ToList().FindIndex(command => command.IsEnabled)));
        }
        else if (guest.Commands[_command].IsEnabled)
        {
            guest.Commands[_command].Choose();
        }
    }

    public void GoBack()
    {
        if (IsChoosingCommand)
        {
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

    private void AddTitle()
    {
        var line = new HBoxContainer();
        var title = Text("Home castle", 30);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        line.AddChild(title);
        _message.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _message.HorizontalAlignment = HorizontalAlignment.Center;
        _message.VerticalAlignment = VerticalAlignment.Center;
        _message.SizeFlagsStretchRatio = 3;
        line.AddChild(_message);
        var back = Command("Back", _close, out _);
        back.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        line.AddChild(back);
        Lines.AddChild(line);
    }

    private void AddSeats()
    {
        var rows = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        rows.AddThemeConstantOverride("separation", RowSeparation);
        for (var row = 0; row < CastleSeatData.Rows; row++)
        {
            var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            line.AddThemeConstantOverride("separation", 8);
            for (var column = 0; column < CastleSeatData.Columns; column++)
            {
                if (column == CastleSeatData.Columns / 2)
                {
                    line.AddChild(new Control { CustomMinimumSize = new Vector2(AisleWidth, 0), MouseFilter = MouseFilterEnum.Ignore });
                }

                line.AddChild(SeatAt(row * CastleSeatData.Columns + column));
            }

            rows.AddChild(line);
        }

        Lines.AddChild(rows);
    }

    private PanelContainer SeatAt(int index)
    {
        var guest = _guests.GetValueOrDefault(index);
        var style = new StyleBoxFlat { BgColor = guest is null ? Empty : Taken, BorderColor = Colors.White };
        style.SetCornerRadiusAll(6);
        style.ContentMarginLeft = style.ContentMarginRight = 10;
        _seats.Add(style);
        var seat = new PanelContainer { CustomMinimumSize = new Vector2(0, 80), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        seat.AddThemeStyleboxOverride("panel", style);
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

        var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        line.AddThemeConstantOverride("separation", 12);
        line.AddChild(PlaceFor(guest.Picture));
        var texts = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        texts.AddThemeConstantOverride("separation", 0);
        texts.AddChild(Text(guest.Name, NameSize, guest.Problem is null ? null : Dim));
        texts.AddChild(Text(guest.Hp, HpSize, Dim));
        line.AddChild(texts);
        seat.AddChild(line);
        return seat;
    }

    /// <summary>The unit stands on a tile at the bottom, because the tall ones also take the tile above.</summary>
    private static Control PlaceFor(MapUnit picture)
    {
        const int size = MapFrame.TileSize * PictureScale;
        var place = new Control { CustomMinimumSize = new Vector2(size + 16, 0), MouseFilter = MouseFilterEnum.Ignore };
        var tile = new Node2D
        {
            Position = new Vector2(8, 26),
            Scale = new Vector2(PictureScale, PictureScale),
            TextureFilter = TextureFilterEnum.Nearest,
        };
        picture.PlaceAt(Vector2I.Zero);
        tile.AddChild(picture);
        place.AddChild(tile);
        return place;
    }

    private void SelectSeat(int seat)
    {
        (Seat, IsChoosingCommand) = (seat, false);
        for (var i = 0; i < _seats.Count; i++)
        {
            _seats[i].SetBorderWidthAll(i == seat ? 3 : 0);
            _seats[i].BgColor = !_guests.ContainsKey(i) ? Empty : i == seat ? Highlight : Taken;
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
            var button = Command(
                commands[i].Text,
                () =>
                {
                    IsChoosingCommand = true;
                    SelectCommand(index);
                    Accept();
                },
                out var style);
            button.CustomMinimumSize = new Vector2(200, 0);
            button.Modulate = commands[i].IsEnabled ? Colors.White : new Color(1, 1, 1, 0.5f);
            _commands.AddChild(button);
            _buttons.Add(style);
        }
    }

    private void SelectCommand(int command)
    {
        _command = command;
        for (var i = 0; i < _buttons.Count; i++)
        {
            _buttons[i].BgColor = i == command ? Highlight : CommandColor;
        }

        Say(Guest!.Commands[command].Problem);
    }

    private void Say(string? problem)
    {
        _message.Text = problem ?? " ";
        _message.AddThemeColorOverride("font_color", ProblemColor);
    }

    /// <summary>A button as tall as a finger needs.</summary>
    private static PanelContainer Command(string text, Action pressed, out StyleBoxFlat style)
    {
        var button = Button(text, pressed, CommandColor);
        button.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        style = (StyleBoxFlat)button.GetThemeStylebox("panel");
        style.ContentMarginTop = style.ContentMarginBottom = 8;
        button.GetChild<Label>(0).AddThemeFontSizeOverride("font_size", HpSize);
        return button;
    }
}
