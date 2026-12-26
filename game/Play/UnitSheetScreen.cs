using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;
using Fe4.Game.Map;
using Godot;

namespace Fe4.Game.Play;

/// <summary>All that is known of a unit, in one window.</summary>
/// <remarks>
/// The original splits it in two halves and a page for the holy blood. An item or a skill is always marked, and its details are at
/// the bottom.
/// </remarks>
public partial class UnitSheetScreen : GameWindow
{
    private const int NameSize = 28;
    private const int RowHeight = 40;
    private const int ColumnSeparation = 28;

    // For three lines of text, also in Japanese, so that the window stays as it is with what has no description.
    private const int DetailsHeight = 112;

    // Those of the inventory.
    private const int ItemRows = 8;

    private static readonly Color BoxColor = new(0.22f, 0.24f, 0.34f);
    private static readonly Color BonusColor = new(0.55f, 0.85f, 1);

    private readonly BattleSession _session = null!;
    private readonly MapUnits _units = null!;
    private readonly Action _close = () => { };

    // The rows of the items and, after them, the boxes of the skills. Each one with its color when it is not marked.
    private readonly List<(StyleBoxFlat Style, Color Color)> _marks = [];
    private readonly VBoxContainer _details = new();
    private MapUnit _picture = null!;
    private UnitSheet _sheet = null!;

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private UnitSheetScreen()
    {
    }

    /// <param name="units">Whoever draws them on the map.</param>
    /// <param name="close">Goes back to what was there before.</param>
    public UnitSheetScreen(BattleSession session, MapUnits units, int unitId, Action close)
        : base(session.SideOf(session.State.Unit(unitId)))
    {
        (_session, _units, _close) = (session, units, close);
        Lines.AddThemeConstantOverride("separation", 10);
        Show(unitId);
        SetAnchorsPreset(LayoutPreset.Center);
        (GrowHorizontal, GrowVertical) = (GrowDirection.Both, GrowDirection.Both);
    }

    public int UnitId => _sheet.Unit.Id;

    /// <summary>The item marked, or the skill, which are counted after the items.</summary>
    public int Selected { get; private set; }

    /// <summary>What it says of what is marked.</summary>
    public string Details => string.Join("|", _details.FindChildren("*", "Label", true, false).Select(label => ((Label)label).Text));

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
        Clear();
        _marks.Clear();
        AddHeader();
        var columns = new HBoxContainer();
        columns.AddThemeConstantOverride("separation", ColumnSeparation);
        columns.AddChild(StatColumn());
        columns.AddChild(ItemColumn());
        columns.AddChild(OtherColumn());
        Lines.AddChild(columns);
        var style = new StyleBoxFlat { BgColor = new Color(1, 1, 1, 0.05f) };
        style.SetCornerRadiusAll(4);
        style.ContentMarginLeft = style.ContentMarginRight = 14;
        style.ContentMarginTop = style.ContentMarginBottom = 6;
        var box = new PanelContainer { CustomMinimumSize = new Vector2(0, DetailsHeight) };
        box.AddThemeStyleboxOverride("panel", style);
        _details.AddThemeConstantOverride("separation", 0);
        box.AddChild(_details);
        Lines.AddChild(box);
        Select(0);
    }

    private void AddHeader()
    {
        var unit = _sheet.Unit;
        var line = new HBoxContainer { CustomMinimumSize = new Vector2(0, 80) };
        line.AddThemeConstantOverride("separation", 24);
        _picture = _units.PictureOf(unit, _session.SideOf(unit));
        line.AddChild(PlaceFor(_picture));
        var names = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        names.AddThemeConstantOverride("separation", 0);
        names.AddChild(Text(Names.Of(unit), NameSize));
        names.AddChild(Text(Names.Of(unit.Class), MediumText, Dim));
        line.AddChild(names);
        foreach (var (name, value) in new[]
            {
                ("Level", $"{unit.Level}"),
                ("Experience", _sheet.Experience?.ToString() ?? "—"),
                ("HP", $"{unit.Hp}/{UnitStats.MaxHp(unit)}"),
                ("Status", StatusOf(_sheet)),
            })
        {
            line.AddChild(Stacked(name, value));
        }

        if (_sheet.IsOwn)
        {
            line.AddChild(HeaderButton("<", () => Jump(-1)));
            line.AddChild(HeaderButton(">", () => Jump(1)));
        }

        line.AddChild(HeaderButton("Back", _close));
        Lines.AddChild(line);

        static Control HeaderButton(string text, Action pressed)
        {
            var button = TallButton(text, pressed, BoxColor, out _);
            button.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            button.CustomMinimumSize = new Vector2(48, 0);
            return button;
        }
    }

    private static string StatusOf(UnitSheet sheet) => sheet.StatusTurnsLeft switch
    {
        null => $"{sheet.Unit.Status}",
        1 => $"{sheet.Unit.Status}, 1 turn",
        var turns => $"{sheet.Unit.Status}, {turns} turns",
    };

    private VBoxContainer StatColumn()
    {
        var column = Column(220);
        foreach (var (name, value) in _session.StatsOf(_sheet.Unit))
        {
            var line = Line(name, $"{value.Base}");
            line.CustomMinimumSize = new Vector2(0, RowHeight);
            var bonus = Text(value.Bonus == 0 ? "" : $"{value.Bonus:+0;-0}", MediumText, BonusColor);
            bonus.CustomMinimumSize = new Vector2(44, 0);
            line.AddChild(bonus);
            column.AddChild(line);
        }

        return column;
    }

    private VBoxContainer ItemColumn()
    {
        var column = Column(380);
        for (var i = 0; i < _sheet.Items.Length; i++)
        {
            column.AddChild(RowOf(_sheet.Items[i], i));
        }

        if (_sheet.Items.IsEmpty)
        {
            column.AddChild(Text("Carries nothing", MediumText, Dim));
        }

        // The window stays as it is for everyone.
        column.CustomMinimumSize = column.CustomMinimumSize with { Y = ItemRows * RowHeight };
        return column;
    }

    private PanelContainer RowOf(SheetItem item, int index)
    {
        var row = Markable(index, Colors.Transparent);
        row.CustomMinimumSize = new Vector2(0, RowHeight);
        var line = new HBoxContainer { Modulate = item.CanUse ? Colors.White : new Color(1, 1, 1, 0.45f) };
        line.AddThemeConstantOverride("separation", 12);
        var mark = Text(item.IsEquipped ? "E" : "", MediumText, Dim);
        mark.CustomMinimumSize = new Vector2(16, 0);
        line.AddChild(mark);
        var name = Text(Names.Of(item.Carried.Item), MediumText);
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        line.AddChild(name);
        line.AddChild(item.IsDrop ? Text("Drops it", MediumText, BonusColor) : Text(UsesOf(item) ?? "", MediumText, Dim));
        row.AddChild(line);
        return row;
    }

    private VBoxContainer OtherColumn()
    {
        var column = Column(540);
        column.AddThemeConstantOverride("separation", 4);
        var numbers = _sheet.Numbers;
        var line = new HBoxContainer();
        foreach (var (name, value) in new[]
            {
                ("Might", _sheet.Weapon is null ? "—" : $"{numbers.Might}"),
                ("Hit", _sheet.Weapon is null ? "—" : $"{numbers.Hit}"),
                ("Range", _sheet.Weapon?.Weapon is { } weapon ? RangeOf(weapon) : "—"),
                ("Avoid", $"{numbers.Avoid}"),
            })
        {
            var box = Stacked(name, value);
            box.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            line.AddChild(box);
        }

        column.AddChild(line);
        var items = _sheet.Items.Length;
        AddBoxes(column, "Skills", _sheet.Skills.Select((skill, i) =>
        {
            var box = Markable(items + i, BoxColor);
            box.AddChild(Text($"{skill.Skill}", MediumText));
            return box;
        }));
        AddBoxes(column, "Weapons", _sheet.Ranks.Where(rank => rank.Value != WeaponRank.None)
            .Select(rank =>
            {
                var line = new HBoxContainer();
                line.AddThemeConstantOverride("separation", 6);
                line.AddChild(Text($"{rank.Key}", MediumText));
                line.AddChild(RankOf(rank.Value));
                return Box(line);
            }));
        AddBoxes(column, "Holy blood", _sheet.Unit.Character.HolyBlood
            .Select(blood => Box(Text($"{blood.Bloodline}, {(blood.IsMajor ? "major" : "minor")}", MediumText))));
        column.AddChild(Line("Gold", $"{_sheet.Unit.Gold}"));
        column.AddChild(_sheet.CommanderId is { } commander
            ? Line("Leader", NameOf(commander))
            : Line("Leadership", _sheet.LeadershipStars == 0 ? Text("None", MediumText) : new StarRow(_sheet.LeadershipStars)));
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

        return column;

        string NameOf(int? character) => character is { } id ? Names.Of(_session.CharacterOf(id)) : "None";
    }

    private static void AddBoxes(VBoxContainer column, string title, IEnumerable<Control> boxes)
    {
        var line = new HBoxContainer();
        var name = Text(title, MediumText, Dim);
        name.CustomMinimumSize = new Vector2(120, 0);
        name.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        line.AddChild(name);
        var flow = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        flow.AddThemeConstantOverride("h_separation", 6);
        flow.AddThemeConstantOverride("v_separation", 4);
        foreach (var box in boxes)
        {
            flow.AddChild(box);
        }

        if (flow.GetChildCount() == 0)
        {
            flow.AddChild(Text("None", MediumText));
        }

        line.AddChild(flow);
        column.AddChild(line);
    }

    /// <summary>A star is what major holy blood gives, or what a holy weapon asks for.</summary>
    private static Control RankOf(WeaponRank rank) => rank == WeaponRank.Holy ? new StarRow(1) : Text($"{rank}", MediumText);

    private static PanelContainer Box(Control content)
    {
        var box = new PanelContainer();
        box.AddThemeStyleboxOverride("panel", BoxStyle(BoxColor));
        box.AddChild(content);
        return box;
    }

    private static StyleBoxFlat BoxStyle(Color color)
    {
        var style = new StyleBoxFlat { BgColor = color };
        style.SetCornerRadiusAll(4);
        style.ContentMarginLeft = style.ContentMarginRight = 10;
        return style;
    }

    /// <summary>Something that has details.</summary>
    private PanelContainer Markable(int index, Color color)
    {
        var style = BoxStyle(color);
        _marks.Add((style, color));
        var box = new PanelContainer();
        box.AddThemeStyleboxOverride("panel", style);
        box.GuiInput += input =>
        {
            if ((input is InputEventMouseMotion && index != Selected) || IsClick(input))
            {
                Select(index);
            }
        };
        return box;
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
            _marks[i].Style.BgColor = i == index ? Highlight : _marks[i].Color;
        }

        Empty(_details);
        if (index < _sheet.Items.Length)
        {
            ShowDetails(_sheet.Items[index]);
        }
        else if (index < _marks.Count)
        {
            var skill = _sheet.Skills[index - _sheet.Items.Length];
            _details.AddChild(Text($"{skill.Skill}", MediumText));
            AddDescription(_session.DescriptionOf(skill.Skill));
            _details.AddChild(Text(skill.IsPersonal ? "Personal skill" : $"Skill of its class, {Names.Of(_sheet.Unit.Class)}", MediumText, Dim));
        }
    }

    private void AddDescription(string? text)
    {
        if (text is not null)
        {
            _details.AddChild(Text(text, MediumText));
        }
    }

    private void ShowDetails(SheetItem shown)
    {
        var item = shown.Carried.Item;
        _details.AddChild(Text(Names.Of(item) + (shown.CanUse ? "" : " (cannot use it now)"), MediumText));
        AddDescription(Names.DescriptionOf(item));
        var line = new HBoxContainer();
        line.AddThemeConstantOverride("separation", 8);
        if (item.Weapon is { } weapon)
        {
            Add($"{weapon.Type}", RankOf(item.Rank));
            if (item.EquipmentType == EquipmentType.Weapon)
            {
                AddText("Might", $"{weapon.Might}");
                AddText("Hit", $"{weapon.Accuracy}");
                AddText("Range", RangeOf(weapon));
                AddText("Weight", $"{weapon.Weight}");
            }
        }

        if (UsesOf(shown) is { } uses)
        {
            AddText("Uses", uses);
        }

        if (shown.Kills is { } kills && item.EquipmentType == EquipmentType.Weapon)
        {
            AddText("Kills", $"{kills}");
        }

        if (item.Skills.Count > 0)
        {
            AddText("Gives", string.Join(", ", item.Skills));
        }

        _details.AddChild(line);

        void AddText(string name, string value) => Add(name, Text(value, MediumText));

        void Add(string name, Control value)
        {
            if (line.GetChildCount() > 0)
            {
                line.AddChild(new Control { CustomMinimumSize = new Vector2(16, 0), MouseFilter = MouseFilterEnum.Ignore });
            }

            line.AddChild(Text(name, MediumText, Dim));
            line.AddChild(value);
        }
    }

    private static VBoxContainer Column(int width)
    {
        var column = new VBoxContainer { CustomMinimumSize = new Vector2(width, 0) };
        column.AddThemeConstantOverride("separation", 0);
        return column;
    }

    private static HBoxContainer Line(string name, string value) => Line(name, Text(value, MediumText));

    private static HBoxContainer Line(string name, Control value)
    {
        var line = new HBoxContainer();
        var left = Text(name, MediumText, Dim);
        left.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        line.AddChild(left);
        line.AddChild(value);
        return line;
    }

    private static VBoxContainer Stacked(string name, string value)
    {
        var box = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        box.AddThemeConstantOverride("separation", 0);
        box.AddChild(Text(name, SmallText, Dim));
        box.AddChild(Text(value, LargeText));
        return box;
    }

    private static string RangeOf(WeaponData weapon) =>
        weapon.MinRange == weapon.MaxRange ? $"{weapon.MinRange}" : $"{weapon.MinRange}–{weapon.MaxRange}";

    private static string? UsesOf(SheetItem item) => item.UsesLeft is { } left
        ? $"{left}/{(item.Carried.Unbroken ?? item.Carried.Item).Durability}"
        : null;
}
