using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;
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
/// The original goes through a menu for the service, another for what to do, and the item. Here it is all in one window, and
/// what costs or gives gold is asked again, as there.
/// </remarks>
public partial class TownScreen : GameWindow
{
    private const int TitleSize = 28;
    private const int RowHeight = 44;

    // More than a unit can carry, and enough for the question to fit beside them.
    private const int VisibleRows = 9;

    private static readonly Color TabColor = new(0.22f, 0.24f, 0.34f);
    private static readonly string[] TabNames = ["Repair", "Buy", "Sell", "Store", "Take out"];

    private readonly BattleSession _session = null!;
    private readonly int _unitId;
    private readonly Action<Order> _send = _ => { };
    private readonly Action _close = () => { };
    private readonly StyleBoxFlat[] _tabs = new StyleBoxFlat[TabNames.Length];
    private readonly List<StyleBoxFlat> _rows = [];
    private readonly VBoxContainer _list = new();
    private readonly ScrollContainer _scroll = null!;
    private readonly VBoxContainer _details = new() { SizeFlagsVertical = SizeFlags.ExpandFill };
    private readonly Label _message = Text(" ", MediumText);
    private readonly Label _done = Text("", MediumText, Dim);
    private IReadOnlyList<TownOffer> _offers = [];

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private TownScreen()
    {
    }

    /// <param name="unitId">Who is in the town.</param>
    /// <param name="send">Gives an order, which has to be done when it returns.</param>
    /// <param name="close">Leaves the town.</param>
    public TownScreen(BattleSession session, int unitId, Action<Order> send, Action close)
        : base(null)
    {
        (_session, _unitId, _send, _close) = (session, unitId, send, close);
        _scroll = Scrolling(_list);
        Lines.AddThemeConstantOverride("separation", 10);
        AddTitle();
        AddTabs();
        AddColumns();
        // A warning can contain the unit name even when the rest of the line is in English.
        _message.CustomMinimumSize = new Vector2(0, LabelText.FontFor(Names.Of(Unit)).GetHeight(MediumText));
        Lines.AddChild(_message);
        ShowTab(Enum.GetValues<TownTab>().FirstOrDefault(HasService));
        SetAnchorsPreset(LayoutPreset.Center);
        (GrowHorizontal, GrowVertical) = (GrowDirection.Both, GrowDirection.Both);
    }

    public TownTab Tab { get; private set; }

    /// <summary>The place of the item marked.</summary>
    public int Selected { get; private set; }

    /// <summary>Whether it asks if the player is sure.</summary>
    public bool IsAsking { get; private set; }

    /// <summary>The answer marked.</summary>
    public bool IsYes { get; private set; }

    /// <summary>Why nothing can be done with what is marked, if there is a reason.</summary>
    public string Message => _message.Text;

    /// <summary>What was just done.</summary>
    public string Done => _done.Text;

    private BattleUnit Unit => _session.State.Unit(_unitId);

    private TownOffer? Offer => _offers.ElementAtOrDefault(Selected);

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
        if (Offer is not { Problem: null })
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

    private void AddTitle()
    {
        var line = new HBoxContainer();
        var title = Text($"Town — {Names.Of(Unit)}", TitleSize);
        line.AddChild(title);
        _done.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _done.HorizontalAlignment = HorizontalAlignment.Center;
        _done.ClipText = true;
        line.AddChild(_done);
        line.AddChild(TallButton("Leave", _close, TabColor, out _));
        Lines.AddChild(line);
    }

    private void AddTabs()
    {
        var line = new HBoxContainer();
        line.AddThemeConstantOverride("separation", 8);
        foreach (var tab in Enum.GetValues<TownTab>())
        {
            var button = TallButton(TabNames[(int)tab], () => ShowTab(tab), TabColor, out _tabs[(int)tab]);
            button.CustomMinimumSize = new Vector2(164, 0);
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            button.Modulate = HasService(tab) ? Colors.White : new Color(1, 1, 1, 0.5f);
            line.AddChild(button);
        }

        Lines.AddChild(line);
    }

    private void AddColumns()
    {
        var columns = new HBoxContainer();
        columns.AddThemeConstantOverride("separation", 16);
        _scroll.CustomMinimumSize = new Vector2(520, VisibleRows * RowHeight);
        _scroll.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _list.AddThemeConstantOverride("separation", 0);
        columns.AddChild(_scroll);
        var style = new StyleBoxFlat { BgColor = new Color(1, 1, 1, 0.05f) };
        style.SetCornerRadiusAll(4);
        style.SetContentMarginAll(14);
        var box = new PanelContainer { CustomMinimumSize = new Vector2(330, 0) };
        box.AddThemeStyleboxOverride("panel", style);
        _details.AddThemeConstantOverride("separation", 2);
        box.AddChild(_details);
        columns.AddChild(box);
        Lines.AddChild(columns);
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
            _tabs[i].BgColor = i == (int)tab ? Highlight : TabColor;
        }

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
        var style = new StyleBoxFlat { BgColor = Colors.Transparent };
        style.SetCornerRadiusAll(4);
        style.ContentMarginLeft = style.ContentMarginRight = 12;
        var row = new PanelContainer { CustomMinimumSize = new Vector2(0, RowHeight) };
        row.AddThemeStyleboxOverride("panel", style);
        var isEquipped = Tab is TownTab.Repair or TownTab.Sell or TownTab.Store && Unit.EquippedSlot == offer.Slot;
        var line = new HBoxContainer { Modulate = offer.Problem is null ? Colors.White : new Color(1, 1, 1, 0.45f) };
        line.AddThemeConstantOverride("separation", 12);
        var mark = Text(isEquipped ? "E" : "", MediumText, Dim);
        mark.CustomMinimumSize = new Vector2(16, 0);
        line.AddChild(mark);
        var name = Text(Names.Of(offer.Item.Item), MediumText);
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        line.AddChild(name);
        line.AddChild(Text(UsesOf(offer.Item) ?? "", MediumText, Dim));
        var price = Text(PriceOf(offer), MediumText);
        price.CustomMinimumSize = new Vector2(100, 0);
        price.HorizontalAlignment = HorizontalAlignment.Right;
        line.AddChild(price);
        row.AddChild(line);
        row.GuiInput += input => ReadMouse(index, row, input);
        _list.AddChild(row);
        _rows.Add(style);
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
            _rows[i].BgColor = i == index ? Highlight : Colors.Transparent;
        }

        _done.SetGameText("");
        ShowRow(_scroll, () => Selected);
        ShowDetails();
        if (ProblemOf() is { } problem)
        {
            Say(problem, ProblemColor);
        }
        else
        {
            Say(IsRepairPartial ? $"The gold is only enough for {Uses(Offer!.Uses)}" : " ", Dim);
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
            _details.AddChild(Text(Names.Of(offer.Item.Item), LargeText));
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

        _details.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        AddDetail("Gold", Change(Unit.Gold, Offer?.GoldAfter ?? Unit.Gold));
        if (IsAsking)
        {
            AddQuestion();
        }

        static string Change(int now, int after) => now == after ? $"{now}" : $"{now} → {after}";
    }

    private void AddDetail(string name, string value)
    {
        var line = new HBoxContainer();
        var left = Text(name, MediumText, Dim);
        left.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        line.AddChild(left);
        line.AddChild(Text(value, MediumText));
        _details.AddChild(line);
    }

    private void AddQuestion()
    {
        _details.AddChild(Text($"{TabNames[(int)Tab]} for {Offer!.Price} gold?", MediumText));
        var line = new HBoxContainer();
        line.AddThemeConstantOverride("separation", 8);
        foreach (var (text, isYes) in new[] { ("Yes", true), ("No", false) })
        {
            var button = TallButton(
                text,
                () =>
                {
                    IsYes = isYes;
                    Accept();
                },
                IsYes == isYes ? Highlight : TabColor,
                out _);
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            line.AddChild(button);
        }

        _details.AddChild(line);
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

    private void Say(string text, Color color)
    {
        _message.SetGameText(text);
        _message.AddThemeColorOverride("font_color", color);
    }
}
