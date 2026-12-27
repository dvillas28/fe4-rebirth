using System.Collections.Immutable;
using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Rules;

/// <summary>
/// What a unit does in the town of a castle, which does not end its action. Each unit has its own gold and its own depot, and
/// all the secondhand shops sell the same.
/// </summary>
internal sealed class Town(HolyBloodData holyBlood)
{
    public BattleState Buy(BattleState state, BattleUnit unit, BuyItemOrder order, List<BattleEvent> events)
    {
        RequireService(state, unit, TownService.SecondhandShop);
        var item = At(state.SecondhandStock, order.StockSlot, "The secondhand shop");
        var offer = TownOffers.ToBuy(unit, item, order.StockSlot, holyBlood);
        RequireNoProblem(unit, offer);

        events.Add(new ItemBought(unit.Id, item, offer.Price));
        return state
            .WithSecondhandStock(state.SecondhandStock.RemoveAt(order.StockSlot))
            .With(Equipment.Receive(unit, item, holyBlood) with { Gold = offer.GoldAfter });
    }

    public BattleState Sell(BattleState state, BattleUnit unit, SellItemOrder order, List<BattleEvent> events)
    {
        RequireService(state, unit, TownService.SecondhandShop);
        var item = Carried(unit, order.Slot);
        var offer = TownOffers.ToSell(unit, item, order.Slot);
        RequireNoProblem(unit, offer);

        events.Add(new ItemSold(unit.Id, item, offer.Price));
        return state
            .WithSecondhandStock(InOrder(state.SecondhandStock, item))
            .With(Equipment.Remove(unit, order.Slot, holyBlood) with { Gold = offer.GoldAfter });
    }

    public static BattleState Repair(BattleState state, BattleUnit unit, RepairItemOrder order, List<BattleEvent> events)
    {
        RequireService(state, unit, TownService.RepairShop);
        var item = Carried(unit, order.Slot);
        var offer = TownOffers.ToRepair(unit, item, order.Slot);
        RequireNoProblem(unit, offer);

        events.Add(new ItemRepaired(unit.Id, order.Slot, offer.Uses, offer.Price));
        var repaired = item with { Item = Prices.Whole(item), UsesLeft = item.UsesLeft + offer.Uses, Unbroken = null };
        return state.With(unit with { Inventory = unit.Inventory.SetItem(order.Slot, repaired), Gold = offer.GoldAfter });
    }

    public BattleState Store(BattleState state, BattleUnit unit, StoreItemOrder order, List<BattleEvent> events)
    {
        RequireService(state, unit, TownService.Depot);
        var item = Carried(unit, order.Slot);

        events.Add(new ItemStored(unit.Id, item));
        return state.With(Equipment.Remove(unit, order.Slot, holyBlood) with { StoredItems = InOrder(unit.StoredItems, item) });
    }

    public BattleState TakeStored(BattleState state, BattleUnit unit, TakeStoredItemOrder order, List<BattleEvent> events)
    {
        RequireService(state, unit, TownService.Depot);
        var item = At(unit.StoredItems, order.StoredSlot, $"The depot of unit {unit.Id}");
        RequireRoom(unit);

        events.Add(new StoredItemTaken(unit.Id, item));
        return state.With(
            Equipment.Receive(unit, item, holyBlood) with { StoredItems = unit.StoredItems.RemoveAt(order.StoredSlot) });
    }

    private static void RequireService(BattleState state, BattleUnit unit, TownService service)
    {
        var castle = unit.InsideCastle ?? unit.VisitedCastle;
        BattleRunner.Require(castle is not null, $"Unit {unit.Id} is not in a castle.");
        BattleRunner.Require(
            unit.Army == ChapterData.PlayerArmy,
            $"Unit {unit.Id} is not the player's, and only the player's units use the towns.");
        BattleRunner.Require(TownOffers.ServicesOf(state, unit).Contains(service), $"Castle {castle} has no {service}.");
    }

    /// <summary>Adds an item where the original lists it: by its number, and not by when it arrived.</summary>
    private static ImmutableArray<InventoryItem> InOrder(ImmutableArray<InventoryItem> items, InventoryItem item) =>
        [.. items.Add(item).OrderBy(other => other.Number ?? int.MaxValue)];

    private static void RequireRoom(BattleUnit unit) => BattleRunner.Require(TownOffers.HasRoom(unit), NoRoom(unit));

    private static void RequireNoProblem(BattleUnit unit, TownOffer offer)
    {
        var item = $"item {offer.Item.Item.Id}";
        BattleRunner.Require(offer.Problem is null, offer.Problem switch
        {
            TownProblem.CannotUse => $"Unit {unit.Id} cannot buy {item}, because it could not use it.",
            TownProblem.NoRoom => NoRoom(unit),
            TownProblem.NotEnoughGold => $"Unit {unit.Id} has {unit.Gold} gold, and it needs more for {item}.",
            TownProblem.HolyWeapon => $"Unit {unit.Id} cannot sell {item}, which is a holy weapon.",
            TownProblem.OverTheLimit =>
                $"Unit {unit.Id} cannot sell what it carries over {TownOffers.MostItems} items. It must sell or store another first.",
            TownProblem.NotWorn => $"{item} of unit {unit.Id} does not need to be repaired.",
            _ => "",
        });
    }

    private static string NoRoom(BattleUnit unit) =>
        $"Unit {unit.Id} already carries {unit.Inventory.Length} items, and has no room for more.";

    private static InventoryItem Carried(BattleUnit unit, int slot) => At(unit.Inventory, slot, $"Unit {unit.Id}");

    private static InventoryItem At(ImmutableArray<InventoryItem> items, int slot, string owner)
    {
        BattleRunner.Require(slot >= 0 && slot < items.Length, $"{owner} has {items.Length} items, so it has none in place {slot}.");
        return items[slot];
    }
}
