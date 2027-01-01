using Fe4.Core.Data;
using Fe4.Core.Rules;
using Fe4.Game.Map;
using Fe4.Game.Menus;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Play;

/// <summary>All the player's units in a table, over the whole screen. Its columns are in pages, and it can be sorted by any of them.</summary>
/// <remarks>As in the original, going up from the first unit gets to the names of the columns, where the order is chosen.</remarks>
public partial class UnitListScreen : GameWindow, IHinted
{
    // Of the original's screen: the lines between the three boxes at the top, and where the rows start.
    private const int FirstDivider = 73;
    private const int LastDivider = 184;
    private const int TopEnd = 28;
    private const int HeadingsEnd = 53;
    private const int Edge = 7;
    private const int RowLines = 16;

    // In units of the interface, as the rest.
    private const int NameWidth = 130;
    private const int ColumnGap = 26;
    private const int Side = 10;

    private readonly Action<int> _goTo = _ => { };
    private readonly Action<int> _openSheet = _ => { };
    private readonly Action<UnitListSort> _sort = _ => { };
    private readonly MapUnits _units = null!;
    private readonly IReadOnlyList<Page> _pages = [];
    private IconData Icons => this.Style()!.Screens.Icons;

    private PixelPanel _order = null!;
    private readonly MarginContainer _top = new();
    private readonly MarginContainer _headings = new();
    private readonly MarginContainer _body = new();
    private readonly VBoxContainer _list = new();
    private readonly List<PixelPanel> _rows = [];
    private readonly List<PixelPanel> _columns = [];
    private readonly List<MapUnit> _pictures = [];
    private UnitList _shown = null!;
    private int _first;

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private UnitListScreen()
    {
    }

    public UnitListScreen(
        UnitList list, MapUnits units,
        int page, int row, Action<UnitListSort> sort, Action<int> goTo, Action<int> openSheet, Action close)
    {
        (_shown, _units, _sort, _goTo, _openSheet) = (list, units, sort, goTo, openSheet);
        _pages = Pages();
        (PageNow, Row) = (page, row);
        Close = close;
        SetLook(WindowLook.Screen);
        FillRoom();
        Lines.AddThemeConstantOverride("separation", 0);
        Lines.AddChild(_top);
        Lines.AddChild(_headings);
        Lines.AddChild(_body);
        _list.AddThemeConstantOverride("separation", 0);
        _body.AddChild(_list);
    }

    private Action Close { get; } = () => { };

    public int PageNow { get; private set; }

    public int Row { get; private set; }

    /// <summary>The column marked while the player chooses the order, or null. The first is the name.</summary>
    public int? Column { get; private set; }

    private sealed record Page(string Title, IReadOnlyList<Field> Fields);

    private sealed record Field(string Name, int Width, UnitListSort Sort, Func<UnitListRow, Control> Show, bool IsNumber = true, WeaponType? Icon = null, bool IsTight = false)
    {
        // The weapon icons can be wider than usual when the window rounds their scale up.
        public float WidthAt(float pixel, float extra = 0) =>
            (Icon is null ? Width : Math.Max(Width, Mathf.Ceil(IconData.Size * pixel))) + (IsTight ? 0 : extra);
    }

    public IReadOnlyList<ControlHint> Hints => Column is null
        ?
        [
            new(ControlsScreen.ChooseInMenu, "Go to unit"),
            new(ControlsScreen.SeeUnit, "See unit"),
            new(ControlsScreen.GoBack, "Back") { IsNotForMouse = true },
            new(ControlsScreen.ChangeOptionBy(PageNow == 0 ? -1 : PageNow == _pages.Count - 1 ? 1 : 0), "Page"),
            new(ControlsScreen.FirstRow, "First", Row > 0),
            new(ControlsScreen.LastRow, "Last", Row < _shown.Rows.Length - 1),
            new(Row == 0 ? ControlsScreen.NextUnit : Row == _shown.Rows.Length - 1 ? ControlsScreen.PreviousUnit : ControlsScreen.JumpRows, "Rows", _shown.Rows.Length > 1),
        ]
        :
        [
            new(ControlsScreen.ChooseInMenu, "Sort"),
            new(ControlsScreen.SeeUnit, "Sort backwards") { IsNotForMouse = true },
            new(ControlsScreen.GoBack, "Back"),
            new(ControlsScreen.ChangeOptionBy(Column == 0 && PageNow == 0 ? -1 : Column == _pages[PageNow].Fields.Count && PageNow == _pages.Count - 1 ? 1 : 0), "Column") { IsNotForMouse = true },
        ];

    private IReadOnlyList<Page> Pages() =>
    [
        new("Character and equipment", [.. Character(), .. Weapon()]),
        new("Stats and personal data", [.. Stats(), .. Personal()]),
        new("Weapon levels and skills", [.. Ranks(), .. Skills()]),
    ];

    private static Field[] Character() =>
    [
        new("Class", 190, new(UnitListKey.Class), row => Small(Names.Of(row.Unit.Class)), false),
        new("Lv", 50, new(UnitListKey.Level), row => Small($"{row.Unit.Level}")),
        new("Exp", 66, new(UnitListKey.Experience), row => Small($"{row.Unit.Experience}{(row.IsNearLevel ? "+" : "")}")),
        new("HP", 50, new(UnitListKey.Hp), row => Small($"{row.Unit.Hp}")),
        new("/ Max", 64, new(UnitListKey.MaxHp), row => Small($"/ {row.MaxHp}"), IsTight: true),
    ];

    private Field[] Weapon() =>
    [
        new("Weapon", 236, new(UnitListKey.Weapon), ShowWeapon, false),
        new("Might", 70, new(UnitListKey.Might), row => Small(row.Sheet.Weapon is null ? "—" : $"{row.Sheet.Numbers.Might}")),
        new("Hit", 54, new(UnitListKey.Hit), row => Small(row.Sheet.Weapon is null ? "—" : $"{row.Sheet.Numbers.Hit}")),
        new("Avoid", 70, new(UnitListKey.Avoid), row => Small($"{row.Sheet.Numbers.Avoid}")),
    ];

    private static Field[] Stats() =>
    [
        new("Str", 58, new(UnitListKey.Strength), row => Small($"{row.Strength}")),
        new("Mag", 58, new(UnitListKey.Magic), row => Small($"{row.Magic}")),
        new("Skl", 58, new(UnitListKey.Skill), row => Small($"{row.Skill}")),
        new("Spd", 58, new(UnitListKey.Speed), row => Small($"{row.Speed}")),
        new("Luck", 58, new(UnitListKey.Luck), row => Small($"{row.Luck}")),
        new("Def", 58, new(UnitListKey.Defense), row => Small($"{row.Defense}")),
        new("Res", 58, new(UnitListKey.Resistance), row => Small($"{row.Resistance}")),
    ];

    private Field[] Personal() =>
    [
        new("Move", 70, new(UnitListKey.Movement), row => Small($"{row.Movement}")),
        new("Gold", 86, new(UnitListKey.Gold), row => Small($"{row.Unit.Gold}")),
        new("Arena", 70, new(UnitListKey.Arena), row => Small($"{row.ArenaLevel}")),
        new("Can talk to", 150, new(UnitListKey.TalkTarget), row => Small(row.Sheet.TalkTargetId is { } id
            ? Names.Of(_shown.Rows.First(other => other.Unit.Character.Id == id).Unit)
            : "—"), false),
    ];

    private static Field[] Ranks() =>
    [
        .. Enum.GetValues<WeaponType>().Select(type => new Field($"{type}", 50, new(UnitListKey.Rank, type), row => row.Sheet.Ranks[type] switch
        {
            WeaponRank.None => Centered(Small("—")),
            WeaponRank.Holy => Centered(new StarRow(1)),
            var rank => Centered(Small($"{rank}")),
        }, true, type)),
    ];

    private Field[] Skills() =>
    [
        new("Skills", 270, new(UnitListKey.Skills), row =>
        {
            var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            line.AddThemeConstantOverride("separation", 12);
            foreach (var skill in row.Sheet.Skills)
            {
                line.AddChild(Lowered(IconPicture.OfSkill(Icons, skill.Skill)));
            }

            return line;
        }, false),
    ];

    private HBoxContainer ShowWeapon(UnitListRow row)
    {
        var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        line.AddThemeConstantOverride("separation", 6);
        if (row.Sheet.Weapon is { } weapon)
        {
            line.AddChild(Lowered(IconPicture.OfItem(Icons, weapon)));
            line.AddChild(Small(Names.Of(weapon)));
        }
        else
        {
            line.AddChild(Small("—"));
        }

        return line;
    }

    public override void _EnterTree()
    {
        base._EnterTree();
        var pictures = this.Style()?.Screens ?? throw new InvalidOperationException("The list of units needs the pictures of GameScreens.");
        var backdrop = new ScreenBackdrop(pictures, pictures.UnitList, Arrange);
        AddChild(backdrop);
        MoveChild(backdrop, 0);
    }

    public override void _Ready()
    {
        GetViewport().SizeChanged += RefreshLater;
        Refresh();
    }

    public override void _ExitTree()
    {
        GetViewport().SizeChanged -= RefreshLater;
        base._ExitTree();
    }

    public override void _Process(double delta)
    {
        foreach (var picture in _pictures)
        {
            picture.ShowFrame(_units.Frame);
        }
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown or MouseButton.WheelUp } wheel)
        {
            AcceptEvent();
            Scroll(wheel.ButtonIndex == MouseButton.WheelDown ? 1 : -1);
        }
    }

    public void Accept()
    {
        if (Column is { } column)
        {
            SortBy(column, false);
        }
        else
        {
            _goTo(_shown.Rows[Row].Unit.Id);
        }
    }

    /// <summary>With the names of the columns marked, it sorts the other way around.</summary>
    public void OpenSheet()
    {
        if (Column is { } column)
        {
            SortBy(column, true);
        }
        else
        {
            _openSheet(_shown.Rows[Row].Unit.Id);
        }
    }

    public void GoBack()
    {
        if (Column is null)
        {
            Close();
            return;
        }

        this.Sound("cancel");
        Column = null;
        Refresh();
    }

    public void Move(int x, int y)
    {
        var before = (Column, PageNow);
        if (y != 0)
        {
            if (Column is not null)
            {
                Column = y > 0 ? null : Column;
            }
            else if (Row + y < 0)
            {
                Column = 0;
            }
            else
            {
                Row = Math.Min(Row + y, _shown.Rows.Length - 1);
            }

            this.Sound("menu-cursor");
        }
        else if (Column is { } column && column + x >= 0 && column + x <= _pages[PageNow].Fields.Count)
        {
            Column = column + x;
            this.Sound("menu-cursor");
        }
        else if (PageNow + x >= 0 && PageNow + x < _pages.Count)
        {
            PageNow += x;
            Column = Column is null ? null : x > 0 ? 0 : _pages[PageNow].Fields.Count;
            this.Sound("menu-switch");
        }

        if (before.PageNow == PageNow && before.Column.HasValue == Column.HasValue && Row >= _first && Row < _first + VisibleRows)
        {
            Mark();
            return;
        }

        Refresh();
    }

    /// <summary>Keep the selection on the same line when scrolling by a screen. At the limit, go to the first or last unit.</summary>
    public void Jump(int direction, bool toEnd = false)
    {
        if (Column is not null)
        {
            return;
        }

        var visible = VisibleRows;
        var first = Math.Clamp(_first + direction * visible, 0, Math.Max(0, _shown.Rows.Length - visible));
        var row = toEnd || first == _first ? (direction < 0 ? 0 : _shown.Rows.Length - 1) : Row + first - _first;
        if (row != Row)
        {
            this.Sound("menu-cursor");
            Row = row;
            if (!toEnd)
            {
                _first = first;
            }

            Refresh();
        }
    }

    private void SortBy(int column, bool isReversed)
    {
        this.Sound("confirm");
        _sort((column == 0 ? default : _pages[PageNow].Fields[column - 1].Sort) with { IsReversed = isReversed });
    }

    public void Use(UnitList list)
    {
        _shown = list;
        Refresh();
    }

    private void Scroll(int step)
    {
        var first = Math.Clamp(_first + step, 0, Math.Max(0, _shown.Rows.Length - VisibleRows));
        if (first == _first)
        {
            return;
        }

        _first = first;
        Column = null;
        Row = Math.Clamp(Row, first, first + VisibleRows - 1);
        Refresh();
    }

    private int VisibleRows => Math.Max(1, Mathf.FloorToInt((this.Room().Y / PixelGrid.UnitOf(this) - HeadingsEnd - Edge - 2) / RowLines));

    private void RefreshLater() => Callable.From(() =>
    {
        if (IsInstanceValid(this) && IsInsideTree())
        {
            Refresh();
        }
    }).CallDeferred();

    private void Refresh()
    {
        var pixel = PixelGrid.UnitOf(this);
        var visible = VisibleRows;
        _first = Math.Clamp(Math.Clamp(_first, Row - visible + 1, Row), 0, Math.Max(0, _shown.Rows.Length - visible));
        Empty(_top);
        Empty(_headings);
        Empty(_list);
        _rows.Clear();
        _columns.Clear();
        _pictures.Clear();
        Margins(_top, 4, 0);
        Margins(_headings, 0, 0);
        Margins(_body, 1, 0);
        _top.CustomMinimumSize = new Vector2(0, TopEnd * pixel);
        _headings.CustomMinimumSize = new Vector2(0, (HeadingsEnd - TopEnd) * pixel);
        _top.AddChild(Top(pixel));
        var extra = Extra(pixel);
        _headings.AddChild(Headings(extra, pixel));
        for (var i = _first; i < Math.Min(_shown.Rows.Length, _first + visible); i++)
        {
            AddRow(i, extra, pixel);
        }

        void Margins(MarginContainer box, int top, int bottom)
        {
            box.AddThemeConstantOverride("margin_left", Mathf.CeilToInt(Edge * pixel));
            box.AddThemeConstantOverride("margin_right", Mathf.CeilToInt(Edge * pixel));
            box.AddThemeConstantOverride("margin_top", Mathf.CeilToInt(top * pixel));
            box.AddThemeConstantOverride("margin_bottom", Mathf.CeilToInt(bottom * pixel));
        }
    }

    /// <summary>What each column can take more than it needs.</summary>
    private float Extra(float pixel)
    {
        var fields = _pages[PageNow].Fields;
        var room = this.Room().X - 2 * Mathf.Ceil(Edge * pixel) - WindowStyle.RowStart - 2 * Side - Mathf.Ceil(RowLines * pixel) - NameWidth
            - fields.Sum(field => field.WidthAt(pixel) + (field.IsNumber ? 0 : ColumnGap));
        return Mathf.Floor(Math.Max(0, room) / fields.Count(field => !field.IsTight));
    }

    private HBoxContainer Top(float pixel)
    {
        var line = new HBoxContainer();
        line.AddThemeConstantOverride("separation", 0);
        _order = new PixelPanel
        {
            ThemeTypeVariation = Column is null ? WindowStyle.Row : WindowStyle.MarkedRow,
            TextureFilter = TextureFilterEnum.Nearest,
            CustomMinimumSize = new Vector2((FirstDivider - 2 - Edge) * pixel, 0),
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        var order = new HBoxContainer { TextureFilter = TextureFilterEnum.Linear };
        order.AddThemeConstantOverride("separation", 8);
        var name = Small(SortName());
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        order.AddChild(name);
        order.AddChild(new OrderMark(_shown.Sort.IsReversed));
        _order.AddChild(order);
        line.AddChild(_order);
        var middle = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        middle.AddThemeConstantOverride("separation", 8);
        middle.AddChild(new Control { CustomMinimumSize = new Vector2(14, 0) });
        middle.AddChild(Short("<", () => TurnPage(-1)));
        var title = Text(_pages[PageNow].Title, WindowStyle.LargeText);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        middle.AddChild(title);
        middle.AddChild(Short(">", () => TurnPage(1)));
        middle.AddChild(new Control { CustomMinimumSize = new Vector2(14, 0) });
        line.AddChild(middle);
        var right = new HBoxContainer { CustomMinimumSize = new Vector2((ScreenData.Width - LastDivider - 2 - Edge) * pixel, 0), Alignment = BoxContainer.AlignmentMode.Center };
        right.AddThemeConstantOverride("separation", 14);
        right.AddChild(Small($"{PageNow + 1}/{_pages.Count}"));
        right.AddChild(Short("Back", Close));
        line.AddChild(right);
        return line;

        void TurnPage(int step)
        {
            if (PageNow + step >= 0 && PageNow + step < _pages.Count)
            {
                Column = null;
                Move(step, 0);
            }
        }

        static Control Short(string text, Action pressed)
        {
            var button = StyledButton(text, pressed);
            button.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
            button.CustomMinimumSize = new Vector2(56, 0);
            return button;
        }

        string SortName() => _shown.Sort switch
        {
            { Key: UnitListKey.Joined } => "Name",
            { Key: UnitListKey.Rank, Type: { } type } => $"{type}",
            var sorted => _pages.SelectMany(page => page.Fields).First(field => field.Sort.Key == sorted.Key).Name,
        };
    }

    private HBoxContainer Headings(float extra, float pixel)
    {
        var line = new HBoxContainer();
        line.AddThemeConstantOverride("separation", 0);
        line.AddChild(new Control { CustomMinimumSize = new Vector2(WindowStyle.RowStart + RowLines * pixel + Side, 0) });
        Add("Name", NameWidth, 0, false, null);
        for (var i = 0; i < _pages[PageNow].Fields.Count; i++)
        {
            var field = _pages[PageNow].Fields[i];
            if (!field.IsNumber)
            {
                line.AddChild(new Control { CustomMinimumSize = new Vector2(ColumnGap, 0), MouseFilter = MouseFilterEnum.Ignore });
            }

            Add(field.Name, field.WidthAt(pixel, extra), i + 1, field.IsNumber, field.Icon);
        }

        return line;

        void Add(string name, float width, int index, bool isNumber, WeaponType? icon)
        {
            var box = new PixelPanel { ThemeTypeVariation = WindowStyle.Stripe, SelfModulate = Column == index ? Colors.White : Colors.Transparent, SizeFlagsVertical = SizeFlags.ShrinkCenter };
            box.CustomMinimumSize = new Vector2(width, 40);
            Control text = icon is { } type ? Centered(IconPicture.OfType(type)) : Styled(name, WindowStyle.SmallText, WindowStyle.Dim);
            if (text is Label label)
            {
                label.HorizontalAlignment = isNumber ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            }

            text.MouseFilter = MouseFilterEnum.Ignore;
            box.AddThemeStyleboxOverride("panel", Padded());
            box.AddChild(text);
            box.GuiInput += input =>
            {
                if (IsClick(input))
                {
                    box.AcceptEvent();
                    var sort = index == 0 ? default : _pages[PageNow].Fields[index - 1].Sort;
                    SortBy(index, _shown.Sort == sort);
                }
            };
            line.AddChild(box);
            _columns.Add(box);
        }

        StyleBox Padded()
        {
            var band = Theme.GetStylebox("panel", WindowStyle.Stripe) is StyleBoxFlat flat ? flat.BgColor : Colors.Transparent;
            var style = new StyleBoxFlat { BgColor = band };
            style.ContentMarginRight = 0;
            return style;
        }
    }

    private void AddRow(int index, float extra, float pixel)
    {
        var data = _shown.Rows[index];
        var row = new PixelPanel
        {
            ThemeTypeVariation = index == Row && Column is null ? WindowStyle.MarkedRow : WindowStyle.Row,
            TextureFilter = TextureFilterEnum.Nearest,
            CustomMinimumSize = new Vector2(0, RowLines * pixel),
        };
        var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, TextureFilter = TextureFilterEnum.Linear };
        line.AddThemeConstantOverride("separation", 0);
        var picture = _units.PictureOf(data.Unit, Allegiance.Own);
        _pictures.Add(picture);
        picture.ShowFrame(_units.Frame);
        var place = Lowered(new UnitFigure(picture));
        place.TextureFilter = TextureFilterEnum.Nearest;
        line.AddChild(place);
        line.AddChild(new Control { CustomMinimumSize = new Vector2(Side, 0), MouseFilter = MouseFilterEnum.Ignore });
        var name = Small(Names.Of(data.Unit));
        if (picture.IsGray)
        {
            name.Modulate = new Color(1, 1, 1, WindowStyle.DimmedRow);
        }

        name.CustomMinimumSize = new Vector2(NameWidth, 0);
        line.AddChild(name);
        foreach (var field in _pages[PageNow].Fields)
        {
            if (!field.IsNumber)
            {
                line.AddChild(new Control { CustomMinimumSize = new Vector2(ColumnGap, 0), MouseFilter = MouseFilterEnum.Ignore });
            }

            var cell = field.Show(data);
            cell.CustomMinimumSize = new Vector2(field.WidthAt(pixel, extra), 0);
            if (cell is Label label)
            {
                label.HorizontalAlignment = field.IsNumber ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            }

            line.AddChild(cell);
        }

        row.AddChild(line);
        row.GuiInput += input =>
        {
            if (input is InputEventMouseMotion && (index != Row || Column is not null))
            {
                (Row, Column) = (index, null);
                this.Sound("menu-cursor");
                Mark();
            }
            else if (IsClick(input))
            {
                row.AcceptEvent();
                _goTo(data.Unit.Id);
            }
        };
        _list.AddChild(row);
        _rows.Add(row);
    }

    private void Mark()
    {
        _order.ThemeTypeVariation = Column is null ? WindowStyle.Row : WindowStyle.MarkedRow;
        for (var i = 0; i < _rows.Count; i++)
        {
            _rows[i].ThemeTypeVariation = _first + i == Row && Column is null ? WindowStyle.MarkedRow : WindowStyle.Row;
        }

        for (var i = 0; i < _columns.Count; i++)
        {
            _columns[i].SelfModulate = Column == i ? Colors.White : Colors.Transparent;
        }
    }

    /// <summary>A right click on a row opens its sheet even if the keys marked another row.</summary>
    public bool OpenSheetAt(Vector2 place)
    {
        var index = _rows.FindIndex(row => row.GetGlobalRect().HasPoint(place));
        if (index < 0)
        {
            return false;
        }

        (Row, Column) = (_first + index, null);
        OpenSheet();
        return true;
    }

    private static Label Small(string text) => Text(text, WindowStyle.SmallText);

    private static CenterContainer Centered(Control control)
    {
        var box = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        box.AddChild(control);
        return box;
    }

    /// <summary>Something as high as the row, which has no room for its margins.</summary>
    private static Control Lowered(PixelOrnament ornament)
    {
        var place = new Control { MouseFilter = MouseFilterEnum.Ignore };
        ornament.SetAnchorsPreset(LayoutPreset.CenterLeft);
        ornament.GrowVertical = GrowDirection.Both;
        place.AddChild(ornament);
        ornament.MinimumSizeChanged += () => place.CustomMinimumSize = new Vector2(ornament.CustomMinimumSize.X, 0);
        place.TreeEntered += () => place.CustomMinimumSize = new Vector2(RowLines * PixelGrid.UnitOf(place), 0);
        return place;
    }

    private ScreenLayout Arrange(PixelGrid grid) => new(
        [
            new(FirstDivider, FirstDivider, ScreenPictures.UnitListTop),
            new(LastDivider, (int)grid.Size.X - (ScreenData.Width - LastDivider), ScreenPictures.UnitListTop),
        ],
        [new(HeadingsEnd, HeadingsEnd)],
        // Black letters could not be read on the dark end of the shade.
        this.Style()!.Letters == LetterColor.Black ? 0 : 1);
}

/// <summary>An arrow down for the normal order, or up for the other one.</summary>
public partial class OrderMark : PixelOrnament
{
    private readonly bool _isUp;

    private OrderMark()
    {
    }

    public OrderMark(bool isUp)
        : base(new Vector2I(8, 16)) => _isUp = isUp;

    protected override IEnumerable<ImageTexture> Load(ScreenPictures pictures)
    {
        using var image = pictures.ImageOf("mark-order");
        if (!_isUp)
        {
            image.FlipY();
        }

        yield return ImageTexture.CreateFromImage(image);
    }

    protected override void DrawOn(PixelGrid grid) => grid.Draw(this, Textures[0], new Rect2(0, 0, 8, 16));
}

/// <summary>An icon of an item, a skill or a type of weapon.</summary>
public partial class IconPicture : PixelOrnament
{
    private readonly string _sheet = "";
    private readonly int _icon;

    private IconPicture()
    {
    }

    private IconPicture(string sheet, int icon)
        : base(new Vector2I(IconData.Size, IconData.Size)) => (_sheet, _icon) = (sheet, icon);

    public static IconPicture OfItem(IconData icons, ItemData item) => new("items-in-sheet", icons.Items[item.Id]);

    public static IconPicture OfSkill(IconData icons, Skill skill) => new("icons-skills", icons.Skills.Single(each => each.Skill == skill).Icon);

    public static IconPicture OfType(WeaponType type) => new("icons-weapon-types", (int)type);

    protected override IEnumerable<ImageTexture> Load(ScreenPictures pictures)
    {
        var region = new Rect2I(_icon % IconData.Columns * IconData.Size, _icon / IconData.Columns * IconData.Size, IconData.Size, IconData.Size);
        yield return pictures.TextureOf(_sheet, region);
    }

    protected override void DrawOn(PixelGrid grid) => grid.Draw(this, Textures[0], new Rect2(0, 0, IconData.Size, IconData.Size));
}
