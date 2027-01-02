using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;
using Fe4.Game.Map;
using Fe4.Game.Menus;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Play;

/// <summary>What can be done with the items in a town.</summary>
public enum TownTab
{
    Repair,
    Buy,
    Sell,
    Store,
    TakeOut,
}

/// <summary>The town of a castle: a tab for each thing to do, the items, and what each one would cost.</summary>
/// <remarks>
/// The original goes through a menu for the service, another for what to do, and the item. Here it is all in one screen, and
/// what costs or gives gold is asked again, as there.
/// </remarks>
public partial class TownScreen : GameWindow, IHinted
{
    private const string TownPicture = "town";

    // Of the original's screens of the shops, in its pixels: where the header ends, the line between the columns, and where the gold is.
    private const int HeaderEnd = 72;
    private const int Divider = 80;
    private const int GoldStart = 192;
    private const int GoldHeight = ScreenData.Height - GoldStart;

    // The box of what is said starts before the line between the columns, and its tail even more.
    private const int BoxTop = 8;
    private const int BoxOverlap = 16;
    private const int TailOverlap = 24;
    private const int Edge = 8;
    private const int Padding = 3;

    // How many lines of the drawing of the town have to be seen.
    private const int LeastLines = 130;

    // In units of the interface, as the rest.
    private const int HeaderHeight = 216;
    private const int DetailsWidth = 330;
    private const int RowHeight = 40;
    private const int DetailHeight = 34;

    private static readonly string[] TabNames = ["Repair", "Buy", "Sell", "Store", "Take out"];

    private readonly BattleSession _session = null!;
    private readonly int _unitId;
    private readonly Action<Order> _send = _ => { };
    private readonly Action _close = () => { };
    private readonly Func<int> _frame = () => 0;
    private readonly MapUnit _picture = null!;
    private readonly PixelPanel[] _tabs = new PixelPanel[TabNames.Length];
    private readonly List<PixelPanel> _rows = [];
    private readonly VBoxContainer _list = new();
    private readonly ScrollContainer _scroll = null!;
    private readonly VBoxContainer _details = new();
    private readonly VBoxContainer _gold = new() { Alignment = BoxContainer.AlignmentMode.Center };
    private readonly HBoxContainer _question = new();
    private readonly Label _message = Styled(" ", WindowStyle.SmallText, WindowStyle.Problem);
    private readonly Label _done = Styled(" ", WindowStyle.SmallText, WindowStyle.Gain);

    // Each one is over a frame of the background. The town itself has none, so there they have their own.
    private readonly PixelPanel _said = Frame();
    private readonly PixelPanel _goldBox = Frame();
    private readonly HBoxContainer _header = new();
    private readonly VBoxContainer _left = new();
    private readonly Control _who = new() { MouseFilter = MouseFilterEnum.Ignore };
    private readonly MarginContainer _saidPlace = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill };
    private readonly MarginContainer _detailsPlace = new() { SizeFlagsVertical = SizeFlags.ExpandFill };
    private readonly MarginContainer _goldPlace = new();
    private readonly MarginContainer _listPlace = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill };
    private readonly Dictionary<string, ScreenBackdrop> _backdrops = [];
    private IReadOnlyList<TownOffer> _offers = [];

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private TownScreen()
    {
    }

    /// <param name="unitId">Who is in the town.</param>
    /// <param name="picture">Of who is in the town.</param>
    /// <param name="frame">Tells which standing frame it shows.</param>
    /// <param name="send">Gives an order, which has to be done when it returns.</param>
    /// <param name="close">Leaves the town.</param>
    public TownScreen(BattleSession session, int unitId, MapUnit picture, Func<int> frame, Action<Order> send, Action close)
    {
        (_session, _unitId, _picture, _frame, _send, _close) = (session, unitId, picture, frame, send, close);
        SetLook(WindowLook.DarkScreen);
        FillRoom();
        _scroll = Scrolling(_list);
        Lines.AddThemeConstantOverride("separation", 0);
        AddHeader();
        AddColumns();
    }

    public TownTab Tab { get; private set; }

    /// <summary>The place of the item marked.</summary>
    public int Selected { get; private set; }

    /// <summary>Whether it asks if the player is sure.</summary>
    public bool IsAsking { get; private set; }

    /// <summary>The answer marked.</summary>
    public bool IsYes { get; private set; }

    private bool CanAccept => Offer is { Problem: null };

    public IReadOnlyList<ControlHint> Hints =>
    [
        new(ControlsScreen.ChooseInMenu, "Choose", CanAccept),
        new(ControlsScreen.GoBack, IsAsking ? "Back" : "Leave", true, "Leave"),
        new(ControlsScreen.ChangeTab, "Other service"),
    ];

    /// <summary>Why nothing can be done with what is marked, if there is a reason.</summary>
    public string Message => _message.Text;

    /// <summary>What was just done.</summary>
    public string Done => _done.Text.Trim();

    /// <summary>How the background is, for one of its services.</summary>
    internal ScreenLayout LayoutNow
    {
        get
        {
            var (name, backdrop) = _backdrops.Single(pair => pair.Value.Visible);
            return Arrange(PixelGrid.Of(backdrop, new Rect2(Vector2.Zero, backdrop.Size)), name);
        }
    }

    private BattleUnit Unit => _session.State.Unit(_unitId);

    private TownOffer? Offer => _offers.ElementAtOrDefault(Selected);

    public override void _EnterTree()
    {
        base._EnterTree();
        var pictures = this.Style()?.Screens ?? throw new InvalidOperationException("The town needs the pictures of GameScreens.");
        foreach (var name in Enum.GetValues<TownTab>().Select(PictureOf).Append(TownPicture).Distinct())
        {
            var isTown = name == TownPicture;
            var backdrop = new ScreenBackdrop(pictures, pictures[name], grid => isTown ? ScreenLayout.Drawing : Arrange(grid, name))
            {
                LeastLines = isTown ? LeastLines : null,
                Visible = false,
            };
            _backdrops.Add(name, backdrop);
            AddChild(backdrop);
            MoveChild(backdrop, 0);
        }
    }

    public override void _Ready()
    {
        GetViewport().SizeChanged += Fit;
        ShowTab(Enum.GetValues<TownTab>().FirstOrDefault(HasService));
        Fit();
    }

    public override void _ExitTree()
    {
        GetViewport().SizeChanged -= Fit;
        base._ExitTree();
    }

    public override void _Process(double delta) => _picture.ShowFrame(_frame());

    /// <summary>Goes to another tab with x, and to another item with y. If it is asking, to the other answer.</summary>
    public void Move(int x, int y)
    {
        if (IsAsking)
        {
            Ask(!IsYes);
        }
        else if (x != 0)
        {
            Jump(x);
        }
        else if (_offers.Count > 0)
        {
            Select(Mathf.PosMod(Selected + y, _offers.Count), moved: true);
        }
    }

    /// <summary>Goes to the next tab, or to the one before with -1, and around at the ends.</summary>
    public void Jump(int step) => ShowTab((TownTab)Mathf.PosMod((int)Tab + step, TabNames.Length));

    public void Accept()
    {
        if (!CanAccept)
        {
            if (Offer?.Problem is { } problem)
            {
                this.Sound(problem is TownProblem.CannotUse or TownProblem.NotWorn ? "invalid" : "cancel");
            }

            return;
        }

        if (IsAsking && !IsYes)
        {
            GoBack();
        }
        else if (IsAsking || Tab is TownTab.Store or TownTab.TakeOut)
        {
            Trade();
        }
        else
        {
            this.Sound("accept");
            Ask(true);
        }
    }

    public void GoBack()
    {
        if (IsAsking)
        {
            this.Sound("cancel");
            Select(Selected);
        }
        else
        {
            _close();
        }
    }

    private static TownService ServiceOf(TownTab tab) => tab switch
    {
        TownTab.Repair => TownService.RepairShop,
        TownTab.Buy or TownTab.Sell => TownService.SecondhandShop,
        _ => TownService.Depot,
    };

    private bool HasService(TownTab tab) => TownOffers.ServicesOf(_session.State, Unit).Contains(ServiceOf(tab));

    private static string PictureOf(TownTab tab) => ServiceOf(tab) switch
    {
        TownService.RepairShop => "repair",
        TownService.SecondhandShop => "secondhand",
        _ => "depot",
    };

    /// <summary>Puts the frames of the background where what they have inside is.</summary>
    private ScreenLayout Arrange(PixelGrid grid, string name)
    {
        var unit = PixelGrid.UnitOf(this);
        var frames = $"{name}-front";
        var (width, height) = ((int)grid.Size.X, (int)grid.Size.Y);
        var header = Mathf.RoundToInt(_header.CustomMinimumSize.Y / unit);
        return new(
            [new(Divider, Math.Min(Mathf.RoundToInt(_left.CustomMinimumSize.X / unit), width), frames)],
            [new(HeaderEnd, header), new(GoldStart, Math.Max(header, height - GoldHeight), frames)]);
    }

    /// <summary>Leaves everything inside the frames, whose pixels do not take the same with every size of the game's window.</summary>
    private void Fit()
    {
        var unit = PixelGrid.UnitOf(this);
        var edge = Mathf.CeilToInt((Edge + Padding) * unit);
        _header.CustomMinimumSize = new Vector2(0, Mathf.RoundToInt(HeaderHeight / unit) * unit);
        var left = Mathf.CeilToInt((DetailsWidth + 2 * edge) / unit);
        _left.CustomMinimumSize = new Vector2(left * unit, 0);
        _who.CustomMinimumSize = new Vector2((left - TailOverlap) * unit, 0);
        SetMargins(_saidPlace, (TailOverlap - BoxOverlap) * unit, BoxTop * unit, 0, 0);
        SetMargins(_detailsPlace, edge, edge, edge, edge);
        SetMargins(_goldPlace, 0, 0, 0, 0);
        _goldPlace.CustomMinimumSize = new Vector2(0, GoldHeight * unit);
        SetMargins(_listPlace, edge, edge, edge, edge);
        foreach (var backdrop in _backdrops.Values)
        {
            backdrop.QueueRedraw();
        }

        ShowRow(_scroll, () => Selected);

        static void SetMargins(MarginContainer box, float left, float top, float right, float bottom)
        {
            foreach (var (side, margin) in new[] { ("left", left), ("top", top), ("right", right), ("bottom", bottom) })
            {
                box.AddThemeConstantOverride($"margin_{side}", Mathf.RoundToInt(margin));
            }
        }
    }

    private static PixelPanel Frame() => new() { TextureFilter = TextureFilterEnum.Nearest, MouseFilter = MouseFilterEnum.Pass };

    private void AddHeader()
    {
        _header.AddThemeConstantOverride("separation", 0);
        _question.AddThemeConstantOverride("separation", 16);
        var who = new HBoxContainer { TextureFilter = TextureFilterEnum.Linear, MouseFilter = MouseFilterEnum.Ignore };
        who.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        who.AddThemeConstantOverride("separation", 12);
        who.AddChild(new Control { CustomMinimumSize = new Vector2(16, 0), MouseFilter = MouseFilterEnum.Ignore });
        var place = PlaceFor(_picture);
        place.CustomMinimumSize = new Vector2(PictureSize + 16, PictureSize + 32);
        place.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        who.AddChild(place);
        var names = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore };
        names.AddThemeConstantOverride("separation", 8);
        names.AddChild(Text("Town", WindowStyle.TitleText));
        names.AddChild(ArmyName(Names.Of(Unit), Unit.Army));
        who.AddChild(names);
        _who.AddChild(who);
        _header.AddChild(_who);

        var lines = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, TextureFilter = TextureFilterEnum.Linear };
        lines.AddThemeConstantOverride("separation", 4);
        var first = new HBoxContainer();
        _done.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        first.AddChild(_done);
        var leave = StyledButton("Leave", _close);
        leave.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        first.AddChild(leave);
        lines.AddChild(first);
        // A warning can contain the unit name even when the rest of the line is in English.
        _message.CustomMinimumSize = new Vector2(0, LabelText.FontFor(Names.Of(Unit)).GetHeight(WindowStyle.SmallText));
        lines.AddChild(_message);
        lines.AddChild(_question);
        _said.AddChild(lines);
        _saidPlace.AddChild(_said);
        _header.AddChild(_saidPlace);
        Lines.AddChild(_header);
    }

    private void AddColumns()
    {
        var columns = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation", 0);
        _left.AddThemeConstantOverride("separation", 0);
        _details.AddThemeConstantOverride("separation", 0);
        _detailsPlace.AddChild(_details);
        _left.AddChild(_detailsPlace);
        _gold.TextureFilter = TextureFilterEnum.Linear;
        _goldBox.AddChild(_gold);
        _goldPlace.AddChild(_goldBox);
        _left.AddChild(_goldPlace);
        columns.AddChild(_left);

        var right = new VBoxContainer();
        right.AddThemeConstantOverride("separation", 8);
        right.AddChild(Tabs());
        _scroll.SizeFlagsVertical = SizeFlags.ExpandFill;
        _list.AddThemeConstantOverride("separation", 0);
        right.AddChild(_scroll);
        _listPlace.AddChild(right);
        columns.AddChild(_listPlace);
        Lines.AddChild(columns);
    }

    private HBoxContainer Tabs()
    {
        var line = new HBoxContainer();
        line.AddThemeConstantOverride("separation", 8);
        foreach (var tab in Enum.GetValues<TownTab>())
        {
            var button = StyledButton(TabNames[(int)tab], () => ShowTab(tab));
            button.Modulate = HasService(tab) ? Colors.White : new Color(1, 1, 1, WindowStyle.DimmedRow);
            _tabs[(int)tab] = button;
            line.AddChild(button);
        }

        return line;
    }

    private void ShowBackground()
    {
        var name = HasService(Tab) ? PictureOf(Tab) : TownPicture;
        foreach (var (picture, backdrop) in _backdrops)
        {
            backdrop.Visible = picture == name;
        }

        foreach (var frame in new[] { _said, _goldBox })
        {
            if (name == TownPicture)
            {
                frame.RemoveThemeStyleboxOverride("panel");
                frame.ThemeTypeVariation = WindowStyle.Inset;
                // It is light, so it can have the black letters.
                frame.Theme = this.Style()!.ThemeOf(WindowLook.Screen, null);
            }
            else
            {
                var empty = new StyleBoxEmpty();
                empty.SetContentMarginAll((Edge + Padding) * PixelGrid.PixelSize);
                empty.ContentMarginTop = empty.ContentMarginBottom = Edge * PixelGrid.PixelSize;
                frame.AddThemeStyleboxOverride("panel", empty);
                frame.Theme = null;
            }
        }
    }

    /// <param name="done">What was just done, to say it.</param>
    private void ShowTab(TownTab tab, int selected = 0, string done = "")
    {
        if (tab != Tab)
        {
            this.Sound("menu-switch");
        }

        Tab = tab;
        for (var i = 0; i < _tabs.Length; i++)
        {
            _tabs[i].ThemeTypeVariation = i == (int)tab ? WindowStyle.MainButton : WindowStyle.Button;
            _tabs[i].GetChild<Label>(0).ThemeTypeVariation = i == (int)tab ? WindowStyle.MainButtonText : WindowStyle.ButtonText;
        }

        ShowBackground();
        _offers = HasService(tab) ? _session.OffersOf(_unitId, tab) : [];
        Empty(_list);
        _rows.Clear();
        for (var i = 0; i < _offers.Count; i++)
        {
            AddRow(i);
        }

        Select(Math.Clamp(selected, 0, Math.Max(0, _offers.Count - 1)));
        // It is apart, because the same item may not have anything else to do now, and the reason is said too.
        _done.SetGameText(done);
    }

    private void AddRow(int index)
    {
        var offer = _offers[index];
        var row = new PixelPanel
        {
            CustomMinimumSize = new Vector2(0, RowHeight),
            ThemeTypeVariation = WindowStyle.Row,
            TextureFilter = TextureFilterEnum.Nearest,
        };
        var isEquipped = Tab is TownTab.Repair or TownTab.Sell or TownTab.Store && Unit.EquippedSlot == offer.Slot;
        var line = new HBoxContainer
        {
            Modulate = offer.Problem is null ? Colors.White : new Color(1, 1, 1, WindowStyle.DimmedRow),
            TextureFilter = TextureFilterEnum.Linear,
        };
        line.AddThemeConstantOverride("separation", 12);
        var mark = Styled(isEquipped ? "E" : "", WindowStyle.SmallText, WindowStyle.Dim);
        mark.CustomMinimumSize = new Vector2(16, 0);
        line.AddChild(mark);
        var name = Text(Names.Of(offer.Item.Item), WindowStyle.SmallText);
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        line.AddChild(name);
        line.AddChild(Styled(UsesOf(offer.Item) ?? "", WindowStyle.SmallText, WindowStyle.Dim));
        var price = Text(PriceOf(offer), WindowStyle.SmallText);
        price.CustomMinimumSize = new Vector2(100, 0);
        price.HorizontalAlignment = HorizontalAlignment.Right;
        line.AddChild(price);
        row.AddChild(line);
        row.GuiInput += input => ReadMouse(index, row, input);
        _list.AddChild(row);
        _rows.Add(row);
    }

    private void ReadMouse(int index, PanelContainer row, InputEvent input)
    {
        if (input is InputEventMouseMotion && index != Selected && !IsAsking)
        {
            Select(index, moved: true);
        }
        else if (IsClick(input))
        {
            row.AcceptEvent();
            Select(index);
            Accept();
        }
    }

    private void Select(int index, bool moved = false)
    {
        if (moved && index != Selected)
        {
            this.Sound("menu-cursor");
        }

        (Selected, IsAsking) = (index, false);
        for (var i = 0; i < _rows.Count; i++)
        {
            _rows[i].ThemeTypeVariation = i == index ? WindowStyle.MarkedRow : WindowStyle.Row;
        }

        _done.SetGameText("");
        ShowRow(_scroll, () => Selected);
        ShowDetails();
        if (ProblemOf() is { } problem)
        {
            Say(problem, WindowStyle.Problem);
        }
        else
        {
            Say(IsRepairPartial ? $"The gold is only enough for {Uses(Offer!.Uses)}" : " ", WindowStyle.Dim);
        }
    }

    private bool IsRepairPartial => Tab == TownTab.Repair
        && Offer is { Problem: null, Item: { UsesLeft: { } left } item } offer
        && left + offer.Uses < MostUsesOf(item);

    private void Ask(bool isYes)
    {
        (IsAsking, IsYes) = (true, isYes);
        ShowDetails();
    }

    private void ShowDetails()
    {
        Empty(_details);
        if (Offer is { } offer)
        {
            _details.AddChild(Text(Names.Of(offer.Item.Item), WindowStyle.LargeText));
            if (offer.Item.Item.Weapon is { } weapon && offer.Item.Item.EquipmentType == EquipmentType.Weapon)
            {
                AddDetail("Might", $"{weapon.Might}");
                AddDetail("Hit", $"{weapon.Accuracy}");
                AddDetail("Weight", $"{weapon.Weight}");
                AddDetail("Range", weapon.MinRange == weapon.MaxRange ? $"{weapon.MinRange}" : $"{weapon.MinRange}–{weapon.MaxRange}");
            }

            if (offer.Item.UsesLeft is { } left)
            {
                AddDetail("Uses", Change(left, left + offer.Uses));
            }

            if (offer.Item.Kills > 0)
            {
                AddDetail("Kills", $"{offer.Item.Kills}");
            }
        }

        Empty(_gold);
        _gold.AddChild(Detail("Gold", Change(Unit.Gold, Offer?.GoldAfter ?? Unit.Gold)));
        Empty(_question);
        if (IsAsking)
        {
            AddQuestion();
        }

        static string Change(int now, int after) => now == after ? $"{now}" : $"{now} → {after}";
    }

    private void AddDetail(string name, string value)
    {
        var line = Detail(name, value);
        line.CustomMinimumSize = new Vector2(0, DetailHeight);
        _details.AddChild(line);
    }

    private static HBoxContainer Detail(string name, string value)
    {
        var line = new HBoxContainer();
        var left = Styled(name, WindowStyle.SmallText, WindowStyle.Dim);
        left.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        line.AddChild(left);
        line.AddChild(Text(value, WindowStyle.SmallText));
        return line;
    }

    private void AddQuestion()
    {
        var question = Text($"{TabNames[(int)Tab]} for {Offer!.Price} gold?", WindowStyle.SmallText);
        question.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        _question.AddChild(question);
        foreach (var (text, isYes) in new[] { ("Yes", true), ("No", false) })
        {
            var answer = new PixelPanel
            {
                CustomMinimumSize = new Vector2(120, 0),
                ThemeTypeVariation = IsYes == isYes ? WindowStyle.MarkedRow : WindowStyle.Row,
                TextureFilter = TextureFilterEnum.Nearest,
            };
            var label = Text(text, WindowStyle.SmallText);
            answer.AddChild(label);
            answer.GuiInput += input =>
            {
                if (IsClick(input))
                {
                    answer.AcceptEvent();
                    IsYes = isYes;
                    Accept();
                }
            };
            _question.AddChild(answer);
        }
    }

    private void Trade()
    {
        var offer = Offer!;
        var name = Names.Of(offer.Item.Item);
        Order order;
        string done;
        switch (Tab)
        {
            case TownTab.Repair:
                (order, done) = (new RepairItemOrder(_unitId, offer.Slot), $"{name} got {Uses(offer.Uses)} back for {offer.Price} gold");
                break;
            case TownTab.Buy:
                (order, done) = (new BuyItemOrder(_unitId, offer.Slot), $"Bought {name} for {offer.Price} gold");
                break;
            case TownTab.Sell:
                (order, done) = (new SellItemOrder(_unitId, offer.Slot), $"Sold {name} for {offer.Price} gold");
                break;
            case TownTab.Store:
                (order, done) = (new StoreItemOrder(_unitId, offer.Slot), $"Stored {name}");
                break;
            default:
                (order, done) = (new TakeStoredItemOrder(_unitId, offer.Slot), $"Took out {name}");
                break;
        }

        _send(order);
        this.Sound(Tab is TownTab.Store or TownTab.TakeOut ? "accept" : "transaction");
        ShowTab(Tab, Selected, done);
    }

    /// <summary>Returns why nothing can be done with what is marked, or null if something can.</summary>
    private string? ProblemOf()
    {
        var name = Names.Of(Unit);
        if (!HasService(Tab))
        {
            return ServiceOf(Tab) switch
            {
                TownService.RepairShop => "This town has no repair shop",
                TownService.SecondhandShop => "This town has no secondhand shop",
                _ => "This town has no depot",
            };
        }

        if (Offer is not { } offer)
        {
            return Tab switch
            {
                TownTab.Buy => "There is nothing for sale",
                TownTab.TakeOut => $"{name} has nothing in the depot",
                _ => $"{name} carries nothing",
            };
        }

        return offer.Problem switch
        {
            null => null,
            TownProblem.CannotUse => $"{name} cannot use it",
            TownProblem.NoRoom => $"{name} cannot carry anything else",
            TownProblem.NotEnoughGold => $"{name} does not have enough gold",
            TownProblem.HolyWeapon => "Holy weapons cannot be sold",
            TownProblem.OverTheLimit => $"{name} carries too much. Sell or store another item first",
            TownProblem.NotWorn => offer.Item.UsesLeft is null ? "It never wears out" : "It has all its uses",
            _ => throw new NotSupportedException($"The town does not explain {offer.Problem} yet."),
        };
    }

    private string PriceOf(TownOffer offer) =>
        Tab is TownTab.Store or TownTab.TakeOut ? ""
        : offer.Problem is TownProblem.HolyWeapon or TownProblem.OverTheLimit or TownProblem.NotWorn ? "—"
        : $"{offer.Price}";

    private static string? UsesOf(InventoryItem item) => item.UsesLeft is { } left ? $"{left}/{MostUsesOf(item)}" : null;

    private static int? MostUsesOf(InventoryItem item) => (item.Unbroken ?? item.Item).Durability;

    private static string Uses(int count) => count == 1 ? "1 use" : $"{count} uses";

    private void Say(string text, string style)
    {
        _message.SetGameText(text);
        _message.ThemeTypeVariation = style;
    }
}
