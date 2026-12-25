using System.Collections.Immutable;
using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Rules;

/// <summary>Why a town does not do something with an item.</summary>
public enum TownProblem
{
    /// <summary>The unit could not use what it wants to buy.</summary>
    CannotUse,

    /// <summary>The unit cannot carry anything else.</summary>
    NoRoom,
    NotEnoughGold,

    /// <summary>Nobody buys a holy weapon.</summary>
    HolyWeapon,

    /// <summary>It is one of those that the unit carries over what it can. The original does not sell them.</summary>
    OverTheLimit,

    /// <summary>It has all its uses, or it never wears out.</summary>
    NotWorn,
}

/// <summary>What would happen with an item in a town. <see cref="BattleRunner"/> does it if there is no problem.</summary>
/// <param name="Slot">Its place where it is now: the shop, the unit's inventory or its depot.</param>
/// <param name="Price">What the unit pays, or what it gets if it sells.</param>
/// <param name="GoldAfter">What the unit would have then. The same as now if there is a problem.</param>
/// <param name="Uses">Those that a repair gives back, which can be fewer than those it lost.</param>
/// <param name="Problem">Null if it can be done.</param>
public sealed record TownOffer(int Slot, InventoryItem Item, int Price, int GoldAfter, int Uses, TownProblem? Problem);

/// <summary>What a unit can do with each item in the town where it is.</summary>
public static class TownOffers
{
    /// <summary>What a unit can carry. Only an item that it gets in some other way can go over it.</summary>
    internal const int MostItems = 7;

    /// <summary>Returns what the town where a unit is offers, or nothing if it is in none.</summary>
    public static ImmutableArray<TownService> ServicesOf(BattleState state, BattleUnit unit)
    {
        if ((unit.InsideCastle ?? unit.VisitedCastle) is not { } castle)
        {
            return [];
        }

        var services = state.Locations.First(place => place.Id == castle).Services
            ?? throw new InvalidOperationException(
                $"The services of castle {castle} are missing. Run the extractor again, as the README says.");
        return [.. services];
    }

    /// <summary>Returns everything that the secondhand shops sell.</summary>
    public static ImmutableArray<TownOffer> ToBuy(BattleState state, BattleUnit unit, HolyBloodData holyBlood) =>
        [.. state.SecondhandStock.Select((item, slot) => ToBuy(unit, item, slot, holyBlood))];

    public static ImmutableArray<TownOffer> ToSell(BattleUnit unit) => [.. unit.Inventory.Select((item, slot) => ToSell(unit, item, slot))];

    public static ImmutableArray<TownOffer> ToRepair(BattleUnit unit) => [.. unit.Inventory.Select((item, slot) => ToRepair(unit, item, slot))];

    public static ImmutableArray<TownOffer> ToStore(BattleUnit unit) =>
        [.. unit.Inventory.Select((item, slot) => Offer(unit, item, slot, 0, unit.Gold, null))];

    public static ImmutableArray<TownOffer> ToTake(BattleUnit unit) =>
        [.. unit.StoredItems.Select((item, slot) => Offer(unit, item, slot, 0, unit.Gold, HasRoom(unit) ? null : TownProblem.NoRoom))];

    internal static bool HasRoom(BattleUnit unit) => unit.Inventory.Length < MostItems;

    internal static TownOffer ToBuy(BattleUnit unit, InventoryItem item, int slot, HolyBloodData holyBlood)
    {
        var price = Prices.ToBuy(unit, item);
        return Offer(unit, item, slot, price, unit.Gold - price, !Equipment.CanUse(unit, item.Item, holyBlood) ? TownProblem.CannotUse
            : !HasRoom(unit) ? TownProblem.NoRoom
            : unit.Gold < price ? TownProblem.NotEnoughGold
            : null);
    }

    internal static TownOffer ToSell(BattleUnit unit, InventoryItem item, int slot)
    {
        var price = Prices.ToSell(item);
        return Offer(unit, item, slot, price, Math.Min(unit.Gold + price, TurnStart.MostGold), slot >= MostItems ? TownProblem.OverTheLimit
            : Prices.Whole(item).Rank == WeaponRank.Holy ? TownProblem.HolyWeapon
            : null);
    }

    internal static TownOffer ToRepair(BattleUnit unit, InventoryItem item, int slot)
    {
        var price = Prices.ToRepair(unit, item);
        if (price == 0)
        {
            return Offer(unit, item, slot, 0, unit.Gold, TownProblem.NotWorn);
        }

        var uses = Prices.Whole(item).Durability!.Value - item.UsesLeft!.Value;
        if (unit.Gold < price)
        {
            // It gets the uses that it can pay for. The original does not check if they are too many.
            var each = Prices.ToRepairOneUse(unit, item);
            if (unit.Gold < each)
            {
                return Offer(unit, item, slot, price, unit.Gold, TownProblem.NotEnoughGold);
            }

            uses = unit.Gold / each;
            price = uses * each;
        }

        return Offer(unit, item, slot, price, unit.Gold - price, null, uses);
    }

    private static TownOffer Offer(
        BattleUnit unit, InventoryItem item, int slot, int price, int goldAfter, TownProblem? problem, int uses = 0) =>
        new(slot, item, price, problem is null ? goldAfter : unit.Gold, uses, problem);
}
