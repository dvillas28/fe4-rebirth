using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;
using Fe4.Game.Map;
using Fe4.Game.Menus;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Play;

/// <summary>All that is known of a unit, in one screen.</summary>
/// <remarks>
/// The original splits it in two halves and a page for the holy blood. An item or a skill is always marked, and its details are at
/// the bottom. A wide screen also has the wheel of that page.
/// </remarks>
public partial class UnitSheetScreen : GameWindow, IHinted
{
    private const string EquippedMark = "E";

    // Of the original's screen: where its header ends, and the line between the halves of its body.
    private const int HeaderEnd = 88;
    private const int Divider = 124;

    // The body is longer than the screen, which goes up and down over it. This is how it is at the end, with its bottom edge.
    private const int BodyAtEnd = ScreenData.Height - 280;

    // In pixels of the original. The second one is what the frame takes, without any room after it.
    private const int Edge = 8;
    private const int TightEdge = 7;
    private const int HeaderShadow = 3;

    // In units of the interface, as the rest.
    private const int Padding = 8;

    // For the portrait, with its 48 x 64 pixels. In a small window it can take more. See UnitPortrait.
    private const int PortraitWidth = 48 * PixelGrid.PixelSize;
    private const int PortraitHeight = 64 * PixelGrid.PixelSize;

    private const int LineHeight = 34;
    private const int BoxHeight = 37;
    private const int CloseBoxHeight = 32;
    private const int BoxSeparation = 8;
    private const int CrestSize = 48;
    private const int MostRowHeight = 40;
    private const int ColumnSeparation = 20;

    // In the header, between its lines.
    private const int MainSeparation = 6;
    private const int NumberSeparation = 4;

    // Of each of the three lines of what it says of what is marked, also in Japanese. All of them are always there, so that nothing moves
    // with what has no description.
    private const int DetailHeight = 34;
    private const int TightDetailHeight = 32;

    // With less for the rows of the items and of the stats, their letters would touch.
    private const int LeastRowsHeight = 264;

    // The same when they go closer together, if there is no other way.
    private const int CrowdedRowsHeight = 262;
    private const int CrowdedText = 19;
    private const int CrowdedBoxHeight = 29;

    // With the controls on the screen there is nothing to spare, and a line in Japanese can take a little more than it should.
    private const int HigherLetters = 2;

    // Those of the inventory.
    private const int ItemRows = 8;

    // More than what the columns need at 16:9.
    private const int StatWidth = 220;
    private const int ItemWidth = 372;
    private const int OtherWidth = 560;

    // Of the description of an item: the widest that each value can be, so that they stay in their place from one item to the next.
    private const string WidestWeight = "88";
    private const string WidestUses = "88/88";
    private const string WidestCount = "888";
    private const string WidestRange = "8–88";
    private const int FieldSeparation = 20;
    private const int ValueSeparation = 8;

    // With wider numbers, as the Japanese ones of the original, the values go closer together.
    private const int CloseFieldSeparation = 10;

    private readonly BattleSession _session = null!;
    private readonly MapUnits _units = null!;
    private readonly string _portraits = "";
    private readonly Action _close = () => { };

    // The rows of the items and, after them, those of the skills.
    private readonly List<PixelPanel> _marks = [];
    private readonly List<Control> _stats = [];
    private readonly VBoxContainer _details = new();
    private PixelPanel _detailsBox = null!;
    private readonly MarginContainer _header = new();
    private readonly MarginContainer _body = new();
    private Control _underRelations = null!;
    private Control _underNumbers = null!;
    private HBoxContainer _names = null!;
    private VBoxContainer _main = null!;
    private GridContainer _numbers = null!;
    private ScreenBackdrop? _backdrop;
    private VBoxContainer _items = null!;
    private Control _others = null!;
    private BloodWheel? _wheel;
    private MapUnit _picture = null!;

    // Whether the portrait takes so much of a small window that the rest has to go closer together.
    private bool _isTight;

    // Whether the controls are also on the screen.
    private bool _isLow;

    // Whether not even that is enough, because the controls are on the screen too. Then the rows have smaller letters.
    private bool _isCrowded;
    private UnitSheet _sheet = null!;

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private UnitSheetScreen()
    {
    }

    /// <param name="units">Whoever draws them on the map.</param>
    /// <param name="portraits">The folder with those of the units.</param>
    /// <param name="close">Goes back to what was there before.</param>
    public UnitSheetScreen(BattleSession session, MapUnits units, string portraits, int unitId, Action close)
    {
        (_session, _units, _portraits, _close) = (session, units, portraits, close);
        _sheet = session.SheetOf(unitId);
        SetLook(WindowLook.Screen);
        FillRoom();
        Lines.AddThemeConstantOverride("separation", 0);
        Lines.AddChild(_header);
        Lines.AddChild(_body);
        _body.SizeFlagsVertical = SizeFlags.ExpandFill;
    }

    public int UnitId => _sheet.Unit.Id;

    /// <summary>The item marked, or the skill, which are counted after the items.</summary>
    public int Selected { get; private set; }

    /// <summary>What it says of what is marked.</summary>
    public string Details => string.Join("|", _details.FindChildren("*", "Label", true, false).Select(label => ((Label)label).Text));

    public override void _EnterTree()
    {
        base._EnterTree();
        var pictures = this.Style()?.Screens ?? throw new InvalidOperationException("The sheet of a unit needs the pictures of GameScreens.");
        var screen = pictures["sheet"];
        screen = screen with
        {
            Layers = [.. screen.Layers.Select(layer => layer.Picture == "sheet-body" ? layer with { Y = BodyAtEnd } : layer)],
        };
        _backdrop = new ScreenBackdrop(pictures, screen, Arrange);
        AddChild(_backdrop);
        MoveChild(_backdrop, 0);
    }

    // Before this, what is inside does not have its look, and takes another size.
    public override void _Ready()
    {
        GetViewport().SizeChanged += FitAgain;
        Show(UnitId);
    }

    public override void _ExitTree()
    {
        GetViewport().SizeChanged -= FitAgain;
        base._ExitTree();
    }

    public override void _Process(double delta) => _picture.ShowFrame(_units.Frame);

    /// <summary>
    /// Goes to the next item or skill with y, and around at the ends. With x, from the items to the skills, and from one skill to
    /// another.
    /// </summary>
    public void Move(int x, int y)
    {
        var items = _sheet.Items.Length;
        if (_marks.Count == 0)
        {
            return;
        }

        if (y != 0)
        {
            Select(Mathf.PosMod(Selected + y, _marks.Count));
        }
        else if (Selected >= items)
        {
            Select(Selected + x < items ? 0 : Math.Min(Selected + x, _marks.Count - 1));
        }
        else if (x > 0 && _marks.Count > items)
        {
            Select(items);
        }
    }

    public IReadOnlyList<ControlHint> Hints =>
    [
        new(ControlsScreen.GoBack, "Back"),
        .. UnitSheet.NextTo(_session.State, UnitId, 1) is { } next && next != UnitId
            ? [new ControlHint(ControlsScreen.ChangeTab, "Other unit")]
            : Array.Empty<ControlHint>(),
    ];

    /// <summary>Shows the next unit of the player, or the one before with -1. Does nothing for those of other armies.</summary>
    public void Jump(int step)
    {
        if (UnitSheet.NextTo(_session.State, UnitId, step) is { } next)
        {
            if (next != UnitId)
            {
                this.Sound(step < 0 ? "unit-previous" : "unit-next");
            }

            Selected = 0;
            Show(next);
        }
    }

    private void Show(int unitId)
    {
        _sheet = _session.SheetOf(unitId);
        // It is used again for every unit.
        _details.GetParent()?.RemoveChild(_details);
        Empty(_header);
        Empty(_body);
        _marks.Clear();
        _stats.Clear();
        _header.AddChild(Header());
        var columns = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation", ColumnSeparation);
        columns.AddChild(StatColumn());
        _items = ItemColumn();
        columns.AddChild(_items);
        // In the middle of this space goes the line of the background.
        _others = OtherColumn();
        columns.AddChild(_others);
        _others.ItemRectChanged += () => _backdrop?.QueueRedraw();
        _wheel = new BloodWheel(_sheet.Unit.Character.HolyBlood);
        columns.AddChild(_wheel);
        _detailsBox = new PixelPanel
        {
            ThemeTypeVariation = WindowStyle.Inset,
            TextureFilter = TextureFilterEnum.Nearest,
            MouseFilter = MouseFilterEnum.Pass,
        };
        _details.AddThemeConstantOverride("separation", 0);
        _details.TextureFilter = TextureFilterEnum.Linear;
        _detailsBox.AddChild(_details);
        var lines = new VBoxContainer();
        lines.AddThemeConstantOverride("separation", 0);
        lines.AddChild(columns);
        lines.AddChild(_detailsBox);
        _body.AddChild(lines);
        Fit();
        Select(0);
    }

    private void FitAgain()
    {
        Fit();
        // The place for a star has another size.
        Select(Selected);
    }

    /// <summary>Leaves the texts inside the frames, whose pixels do not take the same with every size of the game's window.</summary>
    private void Fit()
    {
        foreach (var ornament in FindChildren("*", "", true, false).OfType<PixelOrnament>())
        {
            ornament.Fit();
        }

        // What a unit has can take more lines than there are left, but that is only known later. So it does not wait for it.
        (_isLow, _isTight, _isCrowded) = (this.Room().Y < GetViewportRect().Size.Y, false, false);
        if (_isLow || FitRows() < LeastRowsHeight)
        {
            _isTight = true;
            _isCrowded = _isLow && FitRows() < CrowdedRowsHeight;
            FitRows();
        }

        _backdrop!.QueueRedraw();
    }

    /// <summary>Gives the rows the room that the rest leaves, and says how much it is. It does not depend on the unit.</summary>
    private float FitRows()
    {
        var pixel = PixelGrid.UnitOf(this);
        var edge = Mathf.CeilToInt(Edge * pixel);
        var end = _isTight ? Mathf.CeilToInt(TightEdge * pixel) : edge;
        SetMargins(_header, edge + Padding, end, end);
        // Only the portrait goes that close to the frame.
        _underRelations.CustomMinimumSize = new Vector2(0, edge - end);
        _underNumbers.CustomMinimumSize = new Vector2(0, edge - end);
        _underNumbers.Visible = _isLow;
        // The room of the unit next to its class, also when it is not there.
        _names.CustomMinimumSize = new Vector2(0, MapFrame.TileSize * pixel);
        SetMargins(_body, edge + Padding, Mathf.CeilToInt(HeaderShadow * pixel) + (_isLow ? 0 : 2), end);
        var frame = _detailsBox.GetThemeStylebox("panel").GetMinimumSize().Y;
        var details = frame + 2 * DetailHeightNow + LastDetailHeight;
        _detailsBox.CustomMinimumSize = new Vector2(0, details);
        var screen = this.Room();
        var height = screen.Y - _header.GetCombinedMinimumSize().Y - _body.GetThemeConstant("margin_top") - _body.GetThemeConstant("margin_bottom")
            - details - (_isLow ? HigherLetters : 0);
        // With larger letters, what a unit can have takes more lines.
        var isClose = LabelText.Original?.IsLarger == true || _isLow;
        _others.AddThemeConstantOverride("separation", isClose ? 0 : BoxSeparation);
        foreach (var box in _others.FindChildren("*", nameof(HFlowContainer), true, false).SelectMany(flow => flow.GetChildren()).Cast<Control>())
        {
            if (box.CustomMinimumSize.Y < CrestSize)
            {
                box.CustomMinimumSize = box.CustomMinimumSize with { Y = _isCrowded ? CrowdedBoxHeight : isClose ? CloseBoxHeight : BoxHeight };
            }
        }

        // The rows with room for the hand have more above and below their letters.
        foreach (var flow in _others.FindChildren("*", nameof(HFlowContainer), true, false).Cast<HFlowContainer>())
        {
            flow.AddThemeConstantOverride("v_separation", !_isCrowded ? 0 : flow.GetChild(0) is PixelPanel ? -6 : -2);
        }

        // The rest of the header goes closer together too, or it would be on the frame.
        _main.AddThemeConstantOverride("separation", _isLow ? 2 : MainSeparation);
        _numbers.AddThemeConstantOverride("v_separation", _isLow ? 0 : NumberSeparation);

        // The rows can go a little over one another, because at their edges there is nothing.
        var rows = _marks.Take(_sheet.Items.Length).ToArray();
        foreach (var row in rows)
        {
            row.CustomMinimumSize = Vector2.Zero;
        }

        foreach (var label in rows.Concat(_stats).Append(_others).SelectMany(row => row.FindChildren("*", nameof(Label), true, false)).Cast<Label>())
        {
            label.AddThemeFontSizeOverride("font_size", _isCrowded ? CrowdedText : WindowStyle.SmallText);
            label.SetGameText(label.Text);
        }

        var least = rows.Select(row => row.GetCombinedMinimumSize().Y).DefaultIfEmpty(0).Max();
        var distance = Math.Min(MostRowHeight, Mathf.FloorToInt(Math.Min(height / ItemRows, (height - least) / (ItemRows - 1))));
        foreach (var row in rows)
        {
            row.CustomMinimumSize = new Vector2(0, Math.Max(distance, least));
        }

        _items.AddThemeConstantOverride("separation", distance - (int)Math.Max(distance, least));
        foreach (var stat in _stats)
        {
            stat.CustomMinimumSize = new Vector2(0, distance);
        }

        // The letters of the original can be higher than that, but only because of the room above and below them.
        var highest = _stats.Max(stat => stat.GetCombinedMinimumSize().Y);
        _stats[0].GetParent<VBoxContainer>().AddThemeConstantOverride("separation", _isLow ? Math.Min(0, distance - (int)highest) : 0);

        var width = screen.X - 2 * (edge + Padding) - StatWidth - ItemWidth - OtherWidth - 3 * ColumnSeparation;
        _wheel!.Visible = BloodWheel.Side * pixel <= Math.Min(width, height);
        return height;

        static void SetMargins(MarginContainer box, int sides, int top, int bottom)
        {
            box.AddThemeConstantOverride("margin_left", sides);
            box.AddThemeConstantOverride("margin_right", sides);
            box.AddThemeConstantOverride("margin_top", top);
            box.AddThemeConstantOverride("margin_bottom", bottom);
        }
    }

    private int DetailHeightNow => _isTight ? TightDetailHeight : DetailHeight;

    // It can have a star, which is higher than the letters when each pixel takes more.
    private float LastDetailHeight => _isTight ? TightDetailHeight : Math.Max(DetailHeight, Mathf.Ceil(StarRow.Height * PixelGrid.UnitOf(this)));

    /// <summary>The place of what it says of what is marked.</summary>
    internal Control DetailsPlace => _details;

    /// <summary>How the background is.</summary>
    internal ScreenLayout LayoutNow => Arrange(PixelGrid.Of(_backdrop!, new Rect2(Vector2.Zero, _backdrop!.Size)));

    private ScreenLayout Arrange(PixelGrid grid)
    {
        var toPixels = grid.ToItem.AffineInverse() * _backdrop!.GetGlobalTransform().AffineInverse();
        var divider = toPixels * (_others.GlobalPosition - new Vector2(ColumnSeparation / 2f, 0));
        var header = toPixels * _body.GlobalPosition;
        // The first time, the controls may not be in their place yet.
        return new(
            [new(Divider, Math.Clamp(Mathf.RoundToInt(divider.X), 0, (int)grid.Size.X), "sheet-body")],
            [new(HeaderEnd, Math.Clamp(Mathf.RoundToInt(header.Y), 0, (int)grid.Size.Y))],
            // Black letters could not be read on the dark end of the shade.
            this.Style()!.Letters == LetterColor.Black ? 0 : 1);
    }

    private HBoxContainer Header()
    {
        var unit = _sheet.Unit;
        var line = new HBoxContainer { CustomMinimumSize = new Vector2(0, PortraitHeight) };
        line.AddThemeConstantOverride("separation", 24);
        _picture = _units.PictureOf(unit, _session.SideOf(unit));
        var figure = new UnitFigure(_picture) { SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        var portrait = new UnitPortrait(unit.Character.Id, _portraits);
        var place = new CenterContainer { CustomMinimumSize = new Vector2(PortraitWidth, PortraitHeight), MouseFilter = MouseFilterEnum.Ignore };
        place.AddChild(portrait);
        line.AddChild(place);

        var main = _main = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        main.AddThemeConstantOverride("separation", MainSeparation);
        _names = new HBoxContainer();
        _names.AddThemeConstantOverride("separation", 16);
        _names.AddChild(ArmyName(Names.Of(unit), unit.Army));
        // Without a portrait, the unit goes in its place.
        (portrait.HasPicture ? (Control)_names : place).AddChild(figure);
        _names.AddChild(Styled(Names.Of(unit.Class), WindowStyle.LargeText, WindowStyle.Dim));
        main.AddChild(_names);
        var numbers = _sheet.Numbers;
        var table = _numbers = new GridContainer { Columns = 4 };
        table.AddThemeConstantOverride("h_separation", 30);
        table.AddThemeConstantOverride("v_separation", NumberSeparation);
        foreach (var (name, value) in new[]
            {
                ("Level", $"{unit.Level}"),
                ("Experience", _sheet.Experience?.ToString() ?? "—"),
                ("HP", $"{unit.Hp}/{UnitStats.MaxHp(unit)}"),
                ("Status", StatusOf(_sheet)),
                ("Might", _sheet.Weapon is null ? "—" : $"{numbers.Might}"),
                ("Hit", _sheet.Weapon is null ? "—" : $"{numbers.Hit}"),
                ("Range", _sheet.Weapon?.Weapon is { } weapon ? RangeOf(weapon) : "—"),
                ("Avoid", $"{numbers.Avoid}"),
            })
        {
            table.AddChild(Stacked(name, value));
        }

        main.AddChild(table);
        _underNumbers = new Control { MouseFilter = MouseFilterEnum.Ignore };
        main.AddChild(_underNumbers);
        line.AddChild(main);

        var side = new VBoxContainer { CustomMinimumSize = new Vector2(330, 0) };
        side.AddThemeConstantOverride("separation", 0);
        var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        buttons.AddThemeConstantOverride("separation", 8);
        if (_sheet.IsOwn)
        {
            buttons.AddChild(HeaderButton("<", () => Jump(-1)));
            buttons.AddChild(HeaderButton(">", () => Jump(1)));
        }

        buttons.AddChild(HeaderButton("Back", _close));
        side.AddChild(buttons);
        side.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        AddRelations(side);
        _underRelations = new Control { MouseFilter = MouseFilterEnum.Ignore };
        side.AddChild(_underRelations);
        line.AddChild(side);
        return line;

        static Control HeaderButton(string text, Action pressed)
        {
            var button = StyledButton(text, pressed);
            button.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
            button.CustomMinimumSize = new Vector2(56, 0);
            return button;
        }
    }

    private void AddRelations(VBoxContainer column)
    {
        column.AddChild(Line("Gold", $"{_sheet.Unit.Gold}"));
        column.AddChild(_sheet.CommanderId is { } commander
            ? Line("Leader", NameOf(commander))
            : Line("Leadership", _sheet.LeadershipStars == 0 ? Text("None", WindowStyle.SmallText) : new StarRow(_sheet.LeadershipStars)));
        if (_sheet.IsOwn)
        {
            column.AddChild(Line("Lover", NameOf(_sheet.LoverId)));
            column.AddChild(Line("Can talk to", NameOf(_sheet.TalkTargetId)));
        }
        else
        {
            var side = $"{_session.SideOf(_sheet.Unit)}";
            var name = Names.Of(_session.State.Armies[_sheet.Unit.Army]);
            column.AddChild(Line("Army", name is null ? side : $"{name}, {side.ToLowerInvariant()}"));
        }

        string NameOf(int? character) => character is { } id ? Names.Of(_session.CharacterOf(id)) : "None";
    }

    private static string StatusOf(UnitSheet sheet) => sheet.StatusTurnsLeft switch
    {
        null => $"{sheet.Unit.Status}",
        1 => $"{sheet.Unit.Status}, 1 turn",
        var turns => $"{sheet.Unit.Status}, {turns} turns",
    };

    private VBoxContainer StatColumn()
    {
        var column = Column(StatWidth);
        foreach (var (name, value) in _session.StatsOf(_sheet.Unit))
        {
            var line = Line(name, $"{value.Base}");
            _stats.Add(line);
            var bonus = Styled(value.Bonus == 0 ? "" : $"{value.Bonus:+0;-0}", WindowStyle.SmallText, value.Bonus < 0 ? WindowStyle.Problem : WindowStyle.Gain);
            bonus.CustomMinimumSize = new Vector2(44, 0);
            line.AddChild(bonus);
            column.AddChild(line);
        }

        return column;
    }

    private VBoxContainer ItemColumn()
    {
        var column = Column(ItemWidth);
        for (var i = 0; i < _sheet.Items.Length; i++)
        {
            column.AddChild(RowOf(_sheet.Items[i], i));
        }

        if (_sheet.Items.IsEmpty)
        {
            column.AddChild(Styled("Carries nothing", WindowStyle.SmallText, WindowStyle.Dim));
        }

        return column;
    }

    private PixelPanel RowOf(SheetItem item, int index)
    {
        var row = Markable(index);
        var line = new HBoxContainer { Modulate = item.CanUse ? Colors.White : new Color(1, 1, 1, WindowStyle.DimmedRow) };
        line.AddThemeConstantOverride("separation", 8);
        var mark = Styled(item.IsEquipped ? EquippedMark : "", WindowStyle.SmallText, WindowStyle.Dim);
        mark.CustomMinimumSize = new Vector2(16, 0);
        line.AddChild(mark);
        var name = Text(Names.Of(item.Carried.Item), WindowStyle.SmallText);
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        line.AddChild(name);
        line.AddChild(item.IsDrop
            ? Styled("Drops it", WindowStyle.SmallText, WindowStyle.Gain)
            : Styled(UsesOf(item) ?? "", WindowStyle.SmallText, WindowStyle.Dim));
        Put(row, line);
        return row;
    }

    private VBoxContainer OtherColumn()
    {
        var column = Column(OtherWidth);
        column.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var items = _sheet.Items.Length;
        AddBoxes(column, "Skills", _sheet.Skills.Select((skill, i) =>
        {
            var box = Markable(items + i);
            Put(box, Text($"{skill.Skill}", WindowStyle.SmallText));
            return box;
        }), hasMarks: true);
        AddBoxes(column, "Weapons", _sheet.Ranks.Where(rank => rank.Value != WeaponRank.None)
            .Select(rank => Together(Text($"{rank.Key}", WindowStyle.SmallText), RankOf(rank.Value))), hasMarks: false);
        AddBoxes(column, "Holy blood", _sheet.Unit.Character.HolyBlood.Select<HolyBlood, Control>(blood =>
        {
            var name = Text($"{blood.Bloodline}, {(blood.IsMajor ? "major" : "minor")}", WindowStyle.SmallText);
            // As wide as what the hand takes, so that all the names start at the same place. A larger crest goes on to the left.
            var place = new Control { CustomMinimumSize = new Vector2(CrestSize, 0), MouseFilter = MouseFilterEnum.Ignore };
            if (blood.Bloodline != HolyBloodline.Loptous)
            {
                var crest = new BloodCrest(blood.Bloodline) { GrowHorizontal = GrowDirection.Begin, GrowVertical = GrowDirection.Both };
                crest.SetAnchorsPreset(LayoutPreset.CenterRight);
                place.AddChild(crest);
            }

            return Together(place, name);
        }), hasMarks: true, _sheet.Unit.Character.HolyBlood.Count > 0 ? CrestSize : BoxHeight);
        return column;

        static HBoxContainer Together(Control left, Control right)
        {
            var line = new HBoxContainer();
            line.AddThemeConstantOverride("separation", 6);
            line.AddChild(left);
            line.AddChild(right);
            return line;
        }
    }

    /// <param name="hasMarks">Whether each one has room at its left for the hand or a crest. Otherwise all of them leave it together.</param>
    private static void AddBoxes(VBoxContainer column, string title, IEnumerable<Control> boxes, bool hasMarks, int height = BoxHeight)
    {
        var line = new HBoxContainer();
        line.AddThemeConstantOverride("separation", 0);
        var name = Styled(title, WindowStyle.SmallText, WindowStyle.Dim);
        name.CustomMinimumSize = new Vector2(122, height);
        name.VerticalAlignment = VerticalAlignment.Center;
        // A crest can be higher than the rest, and there are never many.
        name.SizeFlagsVertical = height == CrestSize ? SizeFlags.Fill : SizeFlags.ShrinkBegin;
        line.AddChild(name);
        var flow = new HFlowContainer();
        flow.AddThemeConstantOverride("h_separation", 14);
        flow.AddThemeConstantOverride("v_separation", 0);
        foreach (var box in boxes)
        {
            box.CustomMinimumSize = box.CustomMinimumSize with { Y = height };
            flow.AddChild(box);
        }

        if (flow.GetChildCount() == 0)
        {
            var none = Text("None", WindowStyle.SmallText);
            none.CustomMinimumSize = new Vector2(0, height);
            none.VerticalAlignment = VerticalAlignment.Center;
            flow.AddChild(none);
            hasMarks = false;
        }

        var place = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        place.AddThemeConstantOverride("margin_left", hasMarks ? 0 : WindowStyle.RowStart);
        place.AddChild(flow);
        line.AddChild(place);
        column.AddChild(line);
    }

    /// <summary>A star is what major holy blood gives, or what a holy weapon asks for.</summary>
    private static Control RankOf(WeaponRank rank) => rank == WeaponRank.Holy ? new StarRow(1) : Text($"{rank}", WindowStyle.SmallText);

    /// <summary>The same, but a star can be higher than its line.</summary>
    private static Control RankInLine(WeaponRank rank)
    {
        var mark = RankOf(rank);
        if (mark is not StarRow)
        {
            return mark;
        }

        var place = new Control { MouseFilter = MouseFilterEnum.Ignore };
        mark.GrowVertical = GrowDirection.Both;
        mark.SetAnchorsPreset(LayoutPreset.CenterLeft);
        place.AddChild(mark);
        return place;
    }

    /// <summary>Something that has details.</summary>
    private PixelPanel Markable(int index)
    {
        var row = new PixelPanel { ThemeTypeVariation = WindowStyle.Row, TextureFilter = TextureFilterEnum.Nearest };
        _marks.Add(row);
        row.GuiInput += input =>
        {
            if ((input is InputEventMouseMotion && index != Selected) || IsClick(input))
            {
                Select(index);
            }
        };
        return row;
    }

    private static void Put(PixelPanel row, Control content)
    {
        // A text already says it by itself.
        if (content is not Label)
        {
            content.TextureFilter = TextureFilterEnum.Linear;
        }

        row.AddChild(content);
    }

    private void Select(int index)
    {
        if (index != Selected)
        {
            this.Sound(index >= _sheet.Items.Length ? "menu-switch" : "menu-cursor");
        }

        Selected = index;
        for (var i = 0; i < _marks.Count; i++)
        {
            _marks[i].ThemeTypeVariation = i == index ? WindowStyle.MarkedRow : WindowStyle.Row;
        }

        Empty(_details);
        if (index < _sheet.Items.Length)
        {
            ShowDetails(_sheet.Items[index]);
        }
        else if (index < _marks.Count)
        {
            var skill = _sheet.Skills[index - _sheet.Items.Length];
            AddDetails(
                $"{skill.Skill}",
                _session.DescriptionOf(skill.Skill),
                Styled(skill.IsPersonal ? "Personal skill" : $"Skill of its class, {Names.Of(_sheet.Unit.Class)}", WindowStyle.SmallText, WindowStyle.Dim));
        }
    }

    private void AddDetails(string name, string? description, Control last)
    {
        Add(Text(name, WindowStyle.SmallText), DetailHeightNow);
        Add(description is null ? new Control { MouseFilter = MouseFilterEnum.Ignore } : Text(description, WindowStyle.SmallText), DetailHeightNow);
        Add(last, LastDetailHeight);

        void Add(Control line, float height)
        {
            line.CustomMinimumSize = new Vector2(0, height);
            if (line is Label label)
            {
                label.VerticalAlignment = VerticalAlignment.Center;
            }

            _details.AddChild(line);
        }
    }

    private void ShowDetails(SheetItem shown)
    {
        var item = shown.Carried.Item;
        var line = new HBoxContainer();
        var isClose = !AreFieldsFar();
        line.AddThemeConstantOverride("separation", isClose ? CloseFieldSeparation : FieldSeparation);
        var isWeapon = item.EquipmentType == EquipmentType.Weapon;
        var (type, rank) = item.Weapon is { } used ? ($"{used.Type}", RankInLine(item.Rank)) : ("", null);
        Add(type, rank, StarRow.WidthOf(1) * PixelGrid.UnitOf(this), WidestType);
        AddText("Might", isWeapon ? $"{item.Weapon!.Might}" : null, WidestCount);
        AddText("Hit", isWeapon ? $"{item.Weapon!.Accuracy}" : null, WidestCount);
        AddText("Range", isWeapon ? RangeOf(item.Weapon!) : null, WidestRange);
        AddText("Weight", isWeapon ? $"{item.Weapon!.Weight}" : null, WidestWeight);
        AddText("Uses", UsesOf(shown), WidestUses);
        AddText("Kills", isWeapon && shown.Kills is { } kills ? $"{kills}" : null, WidestCount);
        if (item.Skills.Count > 0)
        {
            AddText("Gives", string.Join(", ", item.Skills), "");
        }

        AddDetails(Names.Of(item) + (shown.CanUse ? "" : " (cannot use it now)"), Names.DescriptionOf(item), line);

        void AddText(string name, string? value, string widest) =>
            Add(name, value is null ? null : Text(value, WindowStyle.SmallText), WidthOf(widest), WidthOf(name));

        // What an item does not have leaves its place empty.
        void Add(string name, Control? value, float width, float nameWidth)
        {
            if (value is null)
            {
                // A ring has none of them.
                if (isClose && item.Weapon is null)
                {
                    return;
                }

                line.AddChild(new Control
                {
                    CustomMinimumSize = new Vector2(nameWidth + ValueSeparation + width, 0),
                    MouseFilter = MouseFilterEnum.Ignore,
                });
                return;
            }

            var field = new HBoxContainer();
            field.AddThemeConstantOverride("separation", ValueSeparation);
            var title = Styled(name, WindowStyle.SmallText, WindowStyle.Dim);
            title.CustomMinimumSize = new Vector2(nameWidth, 0);
            field.AddChild(title);
            value.CustomMinimumSize = value.CustomMinimumSize with { X = width };
            field.AddChild(value);
            line.AddChild(field);
        }
    }

    private static float WidestType => Enum.GetValues<WeaponType>().Max(name => WidthOf($"{name}"));

    private static float WidthOf(string text) => Mathf.Ceil(LabelText.WidestOf(text));

    /// <summary>Whether there is room for all that a weapon can have. It does not depend on which one it is, so that the values stay in their place.</summary>
    private bool AreFieldsFar()
    {
        var star = StarRow.WidthOf(1) * PixelGrid.UnitOf(this);
        var values = new[]
        {
            ("Might", WidestCount), ("Hit", WidestCount), ("Range", WidestRange), ("Weight", WidestWeight), ("Uses", WidestUses), ("Kills", WidestCount),
            ("Gives", $"{Skill.Miracle}"),
        };
        var width = WidestType + ValueSeparation + star + values.Sum(field => FieldSeparation + WidthOf(field.Item1) + ValueSeparation + WidthOf(field.Item2));
        var margins = 2 * (Mathf.CeilToInt(Edge * PixelGrid.UnitOf(this)) + Padding) + _detailsBox.GetThemeStylebox("panel").GetMinimumSize().X;
        return width <= this.Room().X - margins;
    }

    private static VBoxContainer Column(int width)
    {
        var column = new VBoxContainer { CustomMinimumSize = new Vector2(width, 0) };
        column.AddThemeConstantOverride("separation", 0);
        return column;
    }

    private static HBoxContainer Line(string name, string value) => Line(name, Text(value, WindowStyle.SmallText));

    private static HBoxContainer Line(string name, Control value)
    {
        var line = new HBoxContainer { CustomMinimumSize = new Vector2(0, LineHeight) };
        line.AddThemeConstantOverride("separation", 10);
        var left = Styled(name, WindowStyle.SmallText, WindowStyle.Dim);
        left.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        line.AddChild(left);
        line.AddChild(value);
        return line;
    }

    private static VBoxContainer Stacked(string name, string value)
    {
        var box = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        box.AddThemeConstantOverride("separation", 0);
        box.AddChild(Styled(name, WindowStyle.SmallText, WindowStyle.Dim));
        box.AddChild(Text(value, WindowStyle.LargeText));
        return box;
    }

    private static string RangeOf(WeaponData weapon) =>
        weapon.MinRange == weapon.MaxRange ? $"{weapon.MinRange}" : $"{weapon.MinRange}–{weapon.MaxRange}";

    private static string? UsesOf(SheetItem item) => item.UsesLeft is { } left
        ? $"{left}/{(item.Carried.Unbroken ?? item.Carried.Item).Durability}"
        : null;
}
