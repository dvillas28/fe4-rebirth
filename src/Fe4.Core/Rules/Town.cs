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
    /// <summary>What a unit can carry. Only an item that it gets in some other way can go over it.</summary>
    private const int MostItems = 7;

    public BattleState Buy(BattleState state, BattleUnit unit, BuyItemOrder order, List<BattleEvent> events)
    {
        RequireService(state, unit, TownService.SecondhandShop);
        var item = At(state.SecondhandStock, order.StockSlot, "The secondhand shop");
        BattleRunner.Require(
            Equipment.CanUse(unit, item.Item, holyBlood),
            $"Unit {unit.Id} cannot buy item {item.Item.Id}, because it could not use it.");
        RequireRoom(unit);
        var price = Prices.ToBuy(unit, item);
        RequireGold(unit, price);

        events.Add(new ItemBought(unit.Id, item, price));
        return state
            .WithSecondhandStock(state.SecondhandStock.RemoveAt(order.StockSlot))
            .With(Equipment.Receive(unit, item, holyBlood) with { Gold = unit.Gold - price });
    }

    public BattleState Sell(BattleState state, BattleUnit unit, SellItemOrder order, List<BattleEvent> events)
    {
        RequireService(state, unit, TownService.SecondhandShop);
        var item = Carried(unit, order.Slot);
        BattleRunner.Require(
            order.Slot < MostItems,
            $"Unit {unit.Id} cannot sell what it carries over {MostItems} items. It must sell or store another first.");
        BattleRunner.Require(
            Prices.Whole(item).Rank != WeaponRank.Holy,
            $"Unit {unit.Id} cannot sell item {item.Item.Id}, which is a holy weapon.");
        var price = Prices.ToSell(item);

        events.Add(new ItemSold(unit.Id, item, price));
        return state
            .WithSecondhandStock(InOrder(state.SecondhandStock, item))
            .With(Equipment.Remove(unit, order.Slot, holyBlood) with { Gold = Math.Min(unit.Gold + price, TurnStart.MostGold) });
    }

    public static BattleState Repair(BattleState state, BattleUnit unit, RepairItemOrder order, List<BattleEvent> events)
    {
        RequireService(state, unit, TownService.RepairShop);
        var item = Carried(unit, order.Slot);
        var price = Prices.ToRepair(unit, item);
        BattleRunner.Require(price > 0, $"Item {item.Item.Id} of unit {unit.Id} does not need to be repaired.");

        var whole = Prices.Whole(item);
        var uses = whole.Durability!.Value - item.UsesLeft!.Value;
        if (unit.Gold < price)
        {
            // It gets the uses that it can pay for. The original does not check if they are too many.
            var each = Prices.ToRepairOneUse(unit, item);
            RequireGold(unit, each);
            uses = unit.Gold / each;
            price = uses * each;
        }

        events.Add(new ItemRepaired(unit.Id, order.Slot, uses, price));
        var repaired = item with { Item = whole, UsesLeft = item.UsesLeft + uses, Unbroken = null };
        return state.With(unit with { Inventory = unit.Inventory.SetItem(order.Slot, repaired), Gold = unit.Gold - price });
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
        var services = state.Locations.First(place => place.Id == castle).Services
            ?? throw new InvalidOperationException(
                $"The services of castle {castle} are missing. Run the extractor again, as the README says.");
        BattleRunner.Require(
            services.Contains(service),
            $"Castle {castle} has no {service}.");
    }

    /// <summary>Adds an item where the original lists it: by its number, and not by when it arrived.</summary>
    private static ImmutableArray<InventoryItem> InOrder(ImmutableArray<InventoryItem> items, InventoryItem item) =>
        [.. items.Add(item).OrderBy(other => other.Number ?? int.MaxValue)];

    private static void RequireRoom(BattleUnit unit) => BattleRunner.Require(
        unit.Inventory.Length < MostItems,
        $"Unit {unit.Id} already carries {unit.Inventory.Length} items, and has no room for more.");

    private static void RequireGold(BattleUnit unit, int price) =>
        BattleRunner.Require(unit.Gold >= price, $"Unit {unit.Id} has {unit.Gold} gold, and it needs {price}.");

    private static InventoryItem Carried(BattleUnit unit, int slot) => At(unit.Inventory, slot, $"Unit {unit.Id}");

    private static InventoryItem At(ImmutableArray<InventoryItem> items, int slot, string owner)
    {
        BattleRunner.Require(slot >= 0 && slot < items.Length, $"{owner} has {items.Length} items, so it has none in place {slot}.");
        return items[slot];
    }
}
