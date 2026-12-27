using System.Collections.Immutable;
using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;

namespace Fe4.Core.Tests;

/// <summary>Units that use the services of a town, and those that give their gold to another.</summary>
public sealed class TownTests
{
    private const int Player = 0;
    private const int Foes = 1;
    private const int Friends = 2;

    private const int Home = 0;
    private const int FriendsCastle = 1;
    private const int FoesCastle = 2;

    private const int Plain = 1;
    private const int CastleTerrain = 9;
    private const int Wall = 20;

    private static readonly Tile HomeGate = new(3, 3);
    private static readonly Tile FriendsGate = new(7, 3);
    private static readonly Tile NearFriends = new(7, 5);

    private static readonly ArmyData[] Armies =
    [
        new("味方", Home, [Allegiance.Own, Allegiance.Enemy, Allegiance.Allied]),
        new("敵", FoesCastle, [Allegiance.Enemy, Allegiance.Own, Allegiance.Enemy]),
        new("友", FriendsCastle, [Allegiance.Allied, Allegiance.Enemy, Allegiance.Own]),
    ];

    private static readonly TownService[] AllServices = Enum.GetValues<TownService>();

    private static readonly ItemData BrokenSword = TestData.Weapon(id: 9, durability: 0) with { Cost = 100 };
    private static readonly ItemData Sword = TestData.Weapon(id: 1) with { Cost = 1500, BrokenItemId = 9 };
    private static readonly ItemData Lance = TestData.Weapon(id: 2, type: WeaponType.Lance) with { Cost = 1000 };
    private static readonly ItemData Ring = TestData.Ring(statBonusId: 0) with { Cost = 5001 };
    private static readonly ItemData BargainBand = TestData.Ring(statBonusId: 0, id: 51) with { Skills = [Skill.Bargain] };

    private static readonly InventoryItem NewSword = new(Sword, 50);
    private static readonly InventoryItem UsedSword = new(Sword, 33, Kills: 60);
    private static readonly InventoryItem Broken = new(BrokenSword, 0, Kills: 7, Unbroken: Sword);

    /// <summary>The half of the price, which is rounded first, for the uses it has left.</summary>
    [Theory]
    [InlineData(1500, 50, 50, 1500, 750, 0)]
    [InlineData(1500, 50, 33, 990, 495, 510)]
    [InlineData(1500, 50, 1, 30, 15, 1470)]
    [InlineData(1500, 50, 0, 1000, 0, 1500)]
    [InlineData(1001, 30, 29, 966, 483, 33)]
    [InlineData(50000, 50, 49, 49000, 24500, 1000)]
    [InlineData(5001, null, null, 5001, 2500, 0)]
    public void PriceDependsOnTheUsesLeft(int cost, int? most, int? left, int toBuy, int toSell, int toRepair)
    {
        var item = new InventoryItem(TestData.Weapon(durability: most) with { Cost = cost }, left);
        var (unit, haggler) = (Unit(0, HomeGate), Unit(0, HomeGate, new InventoryItem(BargainBand, null)));

        Assert.Equal((toBuy, toSell, toRepair), (Prices.ToBuy(unit, item), Prices.ToSell(item), Prices.ToRepair(unit, item)));
        Assert.Equal((toBuy / 2, toRepair / 2), (Prices.ToBuy(haggler, item), Prices.ToRepair(haggler, item)));
    }

    [Fact]
    public void BrokenItemIsWorthWhatItWas()
    {
        var unit = Unit(0, HomeGate);

        Assert.Equal((1000, 0, 1500), (Prices.ToBuy(unit, Broken), Prices.ToSell(Broken), Prices.ToRepair(unit, Broken)));
    }

    [Fact]
    public void WhatOneSellsAnotherBuysAsItWas()
    {
        var seller = AtHome(Unit(0, HomeGate, NewSword, UsedSword, new InventoryItem(Ring, null)) with { Gold = 100, EquippedSlot = 1 });
        var buyer = AtHome(Unit(1, HomeGate) with { Gold = 1000 });

        var sold = Execute(Battle(seller, buyer), new SellItemOrder(0, 1));

        Assert.Equal([new ItemSold(0, UsedSword, 495)], sold.Events);
        var after = sold.State.Unit(0);
        // It takes the first that it can use, and it can go on.
        Assert.Equal((595, 0, false), (after.Gold, after.EquippedSlot, after.HasActed));
        Assert.Equal([Sword, Ring], after.Inventory.Select(carried => carried.Item));
        Assert.Equal([UsedSword], sold.State.SecondhandStock);

        var bought = Execute(sold.State, new BuyItemOrder(1, 0));

        Assert.Equal([new ItemBought(1, UsedSword, 990)], bought.Events);
        Assert.Equal((10, 0, false), (bought.State.Unit(1).Gold, bought.State.Unit(1).EquippedSlot, bought.State.Unit(1).HasActed));
        Assert.Equal([UsedSword], bought.State.Unit(1).Inventory);
        Assert.Empty(bought.State.SecondhandStock);
    }

    [Theory]
    [InlineData(0, 2, 1)]
    [InlineData(2, 1, 1)]
    [InlineData(1, 1, 1)]
    [InlineData(2, 2, 1)]
    public void EquippedWeaponAfterSelling(int slot, int equippedBefore, int equippedAfter)
    {
        var unit = AtHome(Unit(0, HomeGate, new InventoryItem(Ring, null), UsedSword, NewSword) with { EquippedSlot = equippedBefore });

        Assert.Equal(equippedAfter, Execute(Battle(unit), new SellItemOrder(0, slot)).State.Unit(0).EquippedSlot);
    }

    [Fact]
    public void SellerKeepsGoldUpToTheLimit()
    {
        var unit = AtHome(Unit(0, HomeGate, NewSword) with { Gold = 49900 });

        Assert.Equal(50000, Execute(Battle(unit), new SellItemOrder(0, 0)).State.Unit(0).Gold);
    }

    [Fact]
    public void HolyWeaponsAreNotSoldEvenIfBroken()
    {
        var holy = Sword with { Rank = WeaponRank.Holy };
        var state = Battle(AtHome(Unit(0, HomeGate, new InventoryItem(holy, 50), Broken with { Unbroken = holy })));

        AssertRejected("holy weapon", state, new SellItemOrder(0, 0));
        AssertRejected("holy weapon", state, new SellItemOrder(0, 1));
        AssertRejected("none in place 2", state, new SellItemOrder(0, 2));
    }

    [Fact]
    public void WhatCannotBeBought()
    {
        var full = AtHome(Unit(1, HomeGate, [.. Enumerable.Repeat(NewSword, 7)]) with { Gold = 5000 });
        var state = Battle(AtHome(Unit(0, HomeGate) with { Gold = 999 }), full)
            .WithSecondhandStock([new InventoryItem(Lance, 50), Broken, new InventoryItem(Lance with { Rank = WeaponRank.Holy }, 50)]);

        AssertRejected("could not use it", state, new BuyItemOrder(0, 0));
        AssertRejected("it needs more", state, new BuyItemOrder(0, 1));
        // Anyone can take a holy weapon.
        AssertRejected("it needs more", state, new BuyItemOrder(0, 2));
        AssertRejected("none in place 3", state, new BuyItemOrder(0, 3));
        AssertRejected("no room", state, new BuyItemOrder(1, 1));
    }

    [Fact]
    public void WhoCanUseAnItem()
    {
        var man = Unit(0, HomeGate);
        var woman = man with { Character = man.Character with { Gender = Gender.Female } };
        var forWomen = TestData.Weapon(trait: WeaponTrait.FemaleOnly);

        Assert.True(Equipment.CanUse(man, Ring, TestData.HolyBlood));
        Assert.True(Equipment.CanUse(man, Sword, TestData.HolyBlood));
        Assert.True(Equipment.CanUse(woman, forWomen, TestData.HolyBlood));
        Assert.False(Equipment.CanUse(man, forWomen, TestData.HolyBlood));
        Assert.False(Equipment.CanUse(man, Sword with { Rank = WeaponRank.A }, TestData.HolyBlood));
        Assert.False(Equipment.CanUse(man, TestData.Weapon(type: WeaponType.Staff), TestData.HolyBlood));
    }

    [Fact]
    public void RepairGivesBackEveryUseAndTheSameItem()
    {
        var state = Battle(AtHome(Unit(0, HomeGate, UsedSword, Broken) with { Gold = 3000 }));

        var used = Execute(state, new RepairItemOrder(0, 0));
        var broken = Execute(used.State, new RepairItemOrder(0, 1));

        Assert.Equal([new ItemRepaired(0, 0, 17, 510)], used.Events);
        Assert.Equal([new ItemRepaired(0, 1, 50, 1500)], broken.Events);
        var after = broken.State.Unit(0);
        Assert.Equal([new InventoryItem(Sword, 50, Kills: 60), new InventoryItem(Sword, 50, Kills: 7)], after.Inventory);
        Assert.Equal((990, false), (after.Gold, after.HasActed));
        AssertRejected("does not need", broken.State, new RepairItemOrder(0, 0));
    }

    [Theory]
    [InlineData(false, 100, 3, 10)]
    [InlineData(true, 100, 6, 10)]
    [InlineData(false, 30, 1, 0)]
    public void WhoCannotPayTheWholeRepairPaysForSomeUses(bool haggles, int gold, int uses, int goldAfter)
    {
        var band = new InventoryItem(haggles ? BargainBand : Ring, null);
        var state = Battle(AtHome(Unit(0, HomeGate, Broken, band) with { Gold = gold }));

        var after = Execute(state, new RepairItemOrder(0, 0)).State.Unit(0);

        Assert.Equal((Sword, uses, goldAfter), (after.Inventory[0].Item, after.Inventory[0].UsesLeft, after.Gold));
        AssertRejected("it needs more", Battle(after with { Gold = haggles ? 14 : 29 }), new RepairItemOrder(0, 0));
    }

    [Fact]
    public void DepotKeepsTheItemsOfEachUnit()
    {
        var state = Battle(AtHome(Unit(0, HomeGate, UsedSword) with { EquippedSlot = 0 }), AtHome(Unit(1, HomeGate)));

        var stored = Execute(state, new StoreItemOrder(0, 0));

        Assert.Equal([new ItemStored(0, UsedSword)], stored.Events);
        Assert.Equal((0, null), (stored.State.Unit(0).Inventory.Length, stored.State.Unit(0).EquippedSlot));
        Assert.Equal([UsedSword], stored.State.Unit(0).StoredItems);
        AssertRejected("has 0 items", stored.State, new TakeStoredItemOrder(1, 0));

        var taken = Execute(stored.State, new TakeStoredItemOrder(0, 0));

        Assert.Equal([new StoredItemTaken(0, UsedSword)], taken.Events);
        Assert.Equal((0, 0), (taken.State.Unit(0).StoredItems.Length, taken.State.Unit(0).EquippedSlot));
        Assert.Equal([UsedSword], taken.State.Unit(0).Inventory);
        var full = taken.State.With(
            stored.State.Unit(0) with { Inventory = [.. Enumerable.Repeat(NewSword, 7)] });
        AssertRejected("no room", full, new TakeStoredItemOrder(0, 0));
    }

    [Fact]
    public void ItemsAreListedByTheirNumbersAndNotByWhenTheyArrived()
    {
        var second = NewSword with { Number = 20 };
        var first = UsedSword with { Number = 10 };
        var state = Battle(AtHome(Unit(0, HomeGate, second, first)));

        var stored = Execute(Execute(state, new StoreItemOrder(0, 0)).State, new StoreItemOrder(0, 0)).State;
        var sold = Execute(Execute(state, new SellItemOrder(0, 0)).State, new SellItemOrder(0, 0)).State;

        Assert.Equal([first, second], stored.Unit(0).StoredItems);
        Assert.Equal([first, second], sold.SecondhandStock);
    }

    [Fact]
    public void ItemOverTheLimitIsNotSold()
    {
        var state = Battle(AtHome(Unit(0, HomeGate, [.. Enumerable.Repeat(NewSword, 8)])));

        AssertRejected("over 7 items", state, new SellItemOrder(0, 7));
        Assert.Equal(7, Execute(state, new SellItemOrder(0, 6)).State.Unit(0).Inventory.Length);
    }

    [Fact]
    public void MissingServicesAskToExtractAgain()
    {
        var state = Battle(services: null, AtHome(Unit(0, HomeGate, UsedSword)));

        var problem = Assert.Throws<InvalidOperationException>(() => Execute(state, new RepairItemOrder(0, 0)));

        Assert.Contains("Run the extractor again", problem.Message);
    }

    [Fact]
    public void WhoCannotUseATown()
    {
        var unit = AtHome(Unit(0, HomeGate, UsedSword) with { Gold = 5000 });
        var order = new RepairItemOrder(0, 0);

        AssertRejected("not in a castle", Battle(unit with { InsideCastle = null, Position = NearFriends }), order);
        AssertRejected("already acted", Battle(unit with { HasActed = true }), order);
        AssertRejected("asleep", Battle(unit with { Status = UnitStatus.Sleep, StatusTurnsLeft = 2 }), order);
        AssertRejected("locked up", Battle(unit with { InsideCastle = FoesCastle }), order);
        AssertRejected("not the player's", Battle(unit with { Army = Friends, InsideCastle = FriendsCastle }).WithPhase(1, Friends), order);
        AssertRejected("has no RepairShop", Battle([TownService.Depot], unit), order);
        // Someone attacked and has to move first.
        AssertRejected("second move", Battle(unit, Unit(1, NearFriends) with { CantoMovement = 10 }), order);
    }

    [Fact]
    public void VisitorUsesTheTownAndGoesOnWithWhatItHadLeft()
    {
        // It walks two tiles of ten to the gate, out of the 60 that it has.
        var state = Battle(Unit(0, NearFriends, UsedSword) with { Gold = 5000 }, Unit(1, new Tile(12, 7)));

        var visit = Execute(state, new VisitCastleOrder(0, FriendsGate));

        Assert.Equal([typeof(UnitMoved), typeof(CastleVisited)], visit.Events.Select(happened => happened.GetType()));
        Assert.Equal((FriendsCastle, false), (visit.State.Unit(0).VisitedCastle, visit.State.Unit(0).HasActed));
        AssertRejected("second move", visit.State, new WaitOrder(1, new Tile(12, 7)));
        AssertRejected("second move", visit.State, new EndPhaseOrder());
        AssertRejected("second move", visit.State, new AttackOrder(0, FriendsGate, 0, 1));
        var repaired = Execute(visit.State, new RepairItemOrder(0, 0)).State;
        Assert.Equal((50, 4490), (repaired.Unit(0).Inventory[0].UsesLeft, repaired.Unit(0).Gold));
        AssertRejected("cannot stop", repaired, new WaitOrder(0, new Tile(7, 8)));

        var left = Execute(repaired, new WaitOrder(0, new Tile(7, 7))).State.Unit(0);

        Assert.Equal((new Tile(7, 7), true, null, null), (left.Position, left.HasActed, left.VisitedCastle, left.CantoMovement));
    }

    [Fact]
    public void VisitorCanComeBackInItsSecondMove()
    {
        var state = Execute(Battle(Unit(0, NearFriends, UsedSword)), new VisitCastleOrder(0, FriendsGate)).State;

        var again = Execute(state, new VisitCastleOrder(0, FriendsGate)).State.Unit(0);

        Assert.Equal((FriendsCastle, state.Unit(0).CantoMovement), (again.VisitedCastle, again.CantoMovement));
    }

    [Fact]
    public void CastlesThatCannotBeVisited()
    {
        AssertRejected("no castle to visit", Battle(Unit(0, new Tile(4, 4))), new VisitCastleOrder(0, HomeGate));
        AssertRejected("no castle to visit", Battle(Unit(0, new Tile(10, 4))), new VisitCastleOrder(0, new Tile(11, 3)));
        AssertRejected("no castle to visit", Battle(Unit(0, NearFriends)), new VisitCastleOrder(0, NearFriends));
        AssertRejected(
            "no castle to visit", Battle(Unit(0, NearFriends)).WithDestroyed(FriendsCastle), new VisitCastleOrder(0, FriendsGate));
        AssertRejected(
            "not the player's",
            Battle(Unit(0, NearFriends) with { Army = Friends }).WithPhase(1, Friends),
            new VisitCastleOrder(0, FriendsGate));
    }

    /// <summary>Whatever the town offers is what the order does, and the rest is rejected.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(29)]
    [InlineData(400)]
    [InlineData(1500)]
    [InlineData(49900)]
    public void OffersAreWhatTheRulesDo(int gold)
    {
        var holy = new InventoryItem(Sword with { Rank = WeaponRank.Holy }, 20);
        var ring = new InventoryItem(Ring, null);
        InventoryItem[] some = [NewSword, UsedSword, Broken, holy, ring];
        InventoryItem[][] inventories = [[], some, [.. some, NewSword, UsedSword], [.. some, NewSword, UsedSword, Broken]];
        var problems = new HashSet<TownProblem?>();
        foreach (var inventory in inventories)
        {
            var unit = AtHome(Unit(0, HomeGate, inventory) with { Gold = gold, StoredItems = [UsedSword, ring] });
            var state = Battle(unit).WithSecondhandStock([new InventoryItem(Lance, 50), UsedSword, Broken, holy, ring]);

            Compare(TownOffers.ToBuy(state, unit, TestData.HolyBlood), state.SecondhandStock, slot => new BuyItemOrder(0, slot));
            Compare(TownOffers.ToSell(unit), unit.Inventory, slot => new SellItemOrder(0, slot));
            Compare(TownOffers.ToRepair(unit), unit.Inventory, slot => new RepairItemOrder(0, slot));
            Compare(TownOffers.ToStore(unit), unit.Inventory, slot => new StoreItemOrder(0, slot));
            Compare(TownOffers.ToTake(unit), unit.StoredItems, slot => new TakeStoredItemOrder(0, slot));

            void Compare(ImmutableArray<TownOffer> offers, ImmutableArray<InventoryItem> items, Func<int, Order> orderOf)
            {
                Assert.Equal(items.Select((item, slot) => (slot, item)), offers.Select(offer => (offer.Slot, offer.Item)));
                foreach (var offer in offers)
                {
                    problems.Add(offer.Problem);
                    if (offer.Problem is not null)
                    {
                        Assert.Equal(gold, offer.GoldAfter);
                        Assert.Throws<InvalidOrderException>(() => Execute(state, orderOf(offer.Slot)));
                        continue;
                    }

                    var result = Execute(state, orderOf(offer.Slot));
                    Assert.Equal(result.State.Unit(0).Gold, offer.GoldAfter);
                    var (price, uses) = Assert.Single(result.Events) switch
                    {
                        ItemBought bought => (bought.Price, 0),
                        ItemSold sold => (sold.Price, 0),
                        ItemRepaired repaired => (repaired.Price, repaired.Uses),
                        _ => (0, 0),
                    };
                    Assert.Equal((price, uses), (offer.Price, offer.Uses));
                }
            }
        }

        Assert.Contains(null, problems);
        Assert.Contains(gold < 1500 ? TownProblem.NotEnoughGold : TownProblem.NoRoom, problems);
    }

    [Fact]
    public void ServicesAreThoseOfTheCastleWhereTheUnitIs()
    {
        var unit = Unit(0, HomeGate);

        var state = Battle(unit);
        state = new BattleState(
            state.Map,
            Armies,
            [unit],
            [.. state.Locations.Select(castle => castle with { Services = castle.Id == Home ? [TownService.Depot] : [TownService.RepairShop] })]);

        Assert.Equal([TownService.Depot], TownOffers.ServicesOf(state, AtHome(unit)));
        Assert.Equal([TownService.RepairShop], TownOffers.ServicesOf(state, unit with { VisitedCastle = FriendsCastle }));
        Assert.Empty(TownOffers.ServicesOf(state, unit));
    }

    /// <summary>On every tile, the choices are the orders that the rules accept.</summary>
    [Fact]
    public void GiftsAreTheOrdersThatTheRulesAccept()
    {
        var giver = Loving(0, NearFriends, 1) with { Gold = 700 };
        var thief = giver with { LoverId = null, Class = Fencer with { Skills = [Skill.Steal] } };
        BattleUnit[] others =
        [
            Loving(1, new Tile(7, 6), 0), Unit(2, new Tile(8, 5)), Unit(3, new Tile(6, 6)) with { Gold = 50000 },
            Unit(4, new Tile(5, 5)) with { Army = Foes }, Unit(5, new Tile(9, 5)) with { Army = Friends }, AtHome(Unit(6, HomeGate)),
        ];
        var found = 0;
        foreach (var unit in new[]
            {
                giver, thief, giver with { Gold = 0 }, thief with { CantoMovement = 20 }, thief with { CantoMovement = 1 },
                AtHome(giver),
            })
        {
            var state = Battle([unit, .. others]);
            var choices = new UnitChoices(
                state,
                0,
                TestData.Terrain,
                TestData.HolyBlood,
                new BattleForecaster(TestData.Combat, TestData.Terrain, TestData.HolyBlood, []));
            foreach (var tile in from y in Enumerable.Range(0, 10) from x in Enumerable.Range(0, 15) select new Tile(x, y))
            {
                // The one inside is asked in another way.
                var accepted = others.Where(other => other.InsideCastle is null && IsAccepted(state, new GiveGoldOrder(0, tile, other.Id)));
                var ids = accepted.Select(other => other.Id).ToHashSet();
                Assert.Equal(ids, choices.GiftTargetsFrom(tile).Select(other => other.Id).ToHashSet());
                found += ids.Count;
            }
        }

        Assert.NotEqual(0, found);

        static bool IsAccepted(BattleState state, Order order)
        {
            try
            {
                Execute(state, order);
                return true;
            }
            catch (InvalidOrderException)
            {
                return false;
            }
        }
    }

    [Fact]
    public void GiftsOnTheMapGoAroundFromAbove()
    {
        var thief = Unit(0, NearFriends) with { Gold = 700, Class = Fencer with { Skills = [Skill.Steal] } };
        var state = Battle(thief, Unit(1, new Tile(6, 5)), Unit(2, new Tile(7, 6)), Unit(3, new Tile(8, 5)), Unit(4, new Tile(7, 4)));
        var choices = new UnitChoices(
            state, 0, TestData.Terrain, TestData.HolyBlood, new BattleForecaster(TestData.Combat, TestData.Terrain, TestData.HolyBlood, []));

        Assert.Equal([4, 3, 2, 1], choices.GiftTargetsFrom(NearFriends).Select(unit => unit.Id));
    }

    [Fact]
    public void GiftsInsideAreForWhoIsInTheSameCastle()
    {
        var giver = AtHome(Loving(0, HomeGate, 1)) with { Gold = 3000 };
        var lover = AtHome(Loving(1, HomeGate, 0)) with { Gold = 48000 };
        var other = AtHome(Unit(2, HomeGate));

        Assert.Equal([1], Targets(giver, lover, other));
        Assert.Equal(2000, Gifts.AmountFor(giver, lover));
        Assert.Equal([1, 2], Targets(giver with { Class = Fencer with { Skills = [Skill.Steal] } }, lover, other));
        Assert.Empty(Targets(giver with { Gold = 0 }, lover));
        Assert.Empty(Targets(giver with { HasActed = true }, lover));
        Assert.Empty(Targets(giver, lover with { Gold = 50000 }));
        Assert.Empty(Targets(giver, lover with { InsideCastle = null, Position = NearFriends }));

        static IEnumerable<int> Targets(BattleUnit unit, params BattleUnit[] others) =>
            Gifts.TargetsInside(Battle([unit, .. others]), unit).Select(target => target.Id);
    }

    [Fact]
    public void LoverGivesAllItsGoldAndEndsItsAction()
    {
        var state = Battle(Loving(0, NearFriends, 1) with { Gold = 3000 }, Loving(1, new Tile(7, 7), 0) with { Gold = 48000 });

        var result = Execute(state, new GiveGoldOrder(0, new Tile(7, 6), 1));

        Assert.Equal([new GoldGiven(0, 1, 2000), new ActionEnded(0)], result.Events.Skip(1));
        // What does not fit goes back.
        Assert.Equal((1000, true, new Tile(7, 6)), (result.State.Unit(0).Gold, result.State.Unit(0).HasActed, result.State.Unit(0).Position));
        Assert.Equal((50000, false), (result.State.Unit(1).Gold, result.State.Unit(1).HasActed));
    }

    [Fact]
    public void GoldIsAlsoGivenInsideTheCastle()
    {
        var state = Battle(AtHome(Loving(0, HomeGate, 1) with { Gold = 700 }), AtHome(Loving(1, HomeGate, 0)));

        var result = Execute(state, new GiveGoldOrder(0, HomeGate, 1));

        Assert.Equal([new GoldGiven(0, 1, 700), new ActionEnded(0)], result.Events);
        Assert.Equal((0, true, Home), (result.State.Unit(0).Gold, result.State.Unit(0).HasActed, result.State.Unit(0).InsideCastle));
        Assert.Equal(700, result.State.Unit(1).Gold);
        AssertRejected("already acted", result.State, new RepairItemOrder(0, 0));
    }

    [Fact]
    public void ThiefGivesToAnyoneAndLearns()
    {
        var thief = Unit(0, NearFriends) with { Gold = 700, Class = Fencer with { Skills = [Skill.Steal] } };
        var state = Battle(thief, Unit(1, new Tile(7, 6)));

        var result = Execute(state, new GiveGoldOrder(0, NearFriends, 1));

        Assert.Equal([new GoldGiven(0, 1, 700), new ExperienceGained(0, 10), new ActionEnded(0)], result.Events);
        Assert.Equal(10, result.State.Unit(0).Experience);
    }

    [Fact]
    public void WhoCannotGiveGold()
    {
        var stay = new GiveGoldOrder(0, NearFriends, 1);
        var (giver, lover) = (Loving(0, NearFriends, 1) with { Gold = 700 }, Loving(1, new Tile(7, 6), 0));

        AssertRejected("must love it", Battle(giver with { LoverId = null }, lover), stay);
        AssertRejected("no gold", Battle(giver with { Gold = 0 }, lover), stay);
        AssertRejected("cannot carry more", Battle(giver, lover with { Gold = 50000 }), stay);
        AssertRejected("not next to", Battle(giver, lover with { Position = new Tile(7, 7) }), stay);
        AssertRejected("not next to", Battle(giver, AtHome(lover)), stay);
        AssertRejected("no other", Battle(giver, lover), new GiveGoldOrder(0, NearFriends, 0));
        AssertRejected("no other", Battle(giver, lover), new GiveGoldOrder(0, NearFriends, 8));
        AssertRejected("nowhere to go", Battle(giver with { CantoMovement = 1 }, lover), stay);
        Execute(Battle(giver with { CantoMovement = 10 }, lover), stay);
    }

    [Fact]
    public void WhoGivesGoldAtItsGateStillHasToGoIn()
    {
        var state = Battle(Loving(0, new Tile(4, 4), 1) with { Gold = 700 }, Loving(1, new Tile(3, 4), 0));

        var result = Execute(state, new GiveGoldOrder(0, HomeGate, 1));

        Assert.Equal(new StoppedAtHomeGate(0), result.Events[^1]);
        AssertRejected("must go in", result.State, new GiveGoldOrder(1, new Tile(3, 4), 0));
    }

    private static readonly ClassData Fencer = TestData.Class((WeaponType.Sword, WeaponRank.C));

    private static void AssertRejected(string problem, BattleState state, Order order) =>
        Assert.Contains(problem, Assert.Throws<InvalidOrderException>(() => Execute(state, order)).Message);

    private static OrderResult Execute(BattleState state, Order order) => new BattleRunner(
        TestData.Combat, TestData.Terrain, TestData.HolyBlood, [Sword, BrokenSword, Lance], new FixedNumbers()).Execute(state, order);

    private static BattleUnit AtHome(BattleUnit unit) => unit with { InsideCastle = Home, Position = HomeGate };

    private static BattleUnit Loving(int id, Tile tile, int lover) => Unit(id, tile) with { LoverId = 90 + lover };

    private static BattleUnit Unit(int id, Tile tile, params InventoryItem[] items) => TestData.Unit(id) with
    {
        Character = TestData.Character(90 + id),
        Class = Fencer,
        Army = Player,
        Position = tile,
        PersonalStats = TestData.All(1) with { Hp = 40 },
        Hp = 40,
        Inventory = [.. items],
        EquippedSlot = null,
    };

    private static BattleState Battle(params BattleUnit[] units) => Battle(AllServices, units);

    /// <summary>All plains, but for the castles, whose walls leave only the gate.</summary>
    private static BattleState Battle(TownService[]? services, params BattleUnit[] units)
    {
        var terrains = new int[MapData.TileCount];
        (terrains[1], terrains[2], terrains[3]) = (Plain, CastleTerrain, Wall);
        var tiles = Enumerable.Range(0, 10).Select(_ => Enumerable.Repeat(1, 15).ToArray()).ToArray();
        var castles = new[] { (Home, 3), (FriendsCastle, 7), (FoesCastle, 11) }.Select(
            castle => new LocationData(castle.Item1, LocationKind.Castle, "城", castle.Item2, 1, Services: services)).ToArray();
        foreach (var castle in castles)
        {
            for (var x = castle.X - 1; x <= castle.X + 1; x++)
            {
                (tiles[0][x], tiles[1][x], tiles[2][x]) = (3, 3, 3);
            }

            tiles[castle.Y][castle.X] = 2;
        }

        var areas = tiles.Select(row => new int[row.Length]).ToArray();
        return new BattleState(
            BattleMap.From(new MapData(15, 10, tiles, areas, terrains, new TileAnimation(1, 1, []))), Armies, units, castles)
            .WithPhase(1, Player);
    }
}
