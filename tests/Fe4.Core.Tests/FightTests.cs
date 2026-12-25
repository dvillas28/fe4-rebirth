using System.Collections.Immutable;
using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;

namespace Fe4.Core.Tests;

/// <summary>
/// The attacker is unit 0, of the player, and the defender is unit 1, of the enemy. Unless a test changes something,
/// both have 80 HP, hit with less than 75 and take 10. Their attack speed is 8 and their skill, 11.
/// </summary>
/// <remarks>Every test fails if the fight asks for more or fewer numbers than the ones it is given.</remarks>
public sealed class FightTests
{
    private const int Sleep = (int)UnitStatus.Sleep;
    private const int Silence = (int)UnitStatus.Silence;
    private const int BrokenId = 90;

    private static readonly Tile Castle = new(5, 3);
    private static readonly Tile Gate = new(5, 5);

    private static readonly ItemData Sword = Weapon();
    private static readonly ItemData Broken = Weapon(id: BrokenId);
    private static readonly ItemData Jewel = TestData.Ring(0, id: 60);

    private static readonly BattleUnit Attacker = Unit(0, 0, Gate);
    private static readonly BattleUnit Defender = Unit(1, 1, new Tile(6, 5));

    [Fact]
    public void BothStrikeOnce()
    {
        var result = Fight(Attacker, Defender, 74, 75);

        Assert.Equal(["0 Hit 10", "1 Missed 0"], Strikes(result));
        Assert.Equal((80, 70), (result.State.Unit(0).Hp, result.State.Unit(1).Hp));
        Assert.IsType<FightStarted>(result.Events[0]);
        Assert.Equal(new ActionEnded(0), result.Events[^1]);
        Assert.True(result.State.Unit(0).HasActed);
    }

    [Fact]
    public void WhoIsDefeatedDoesNotStrikeBack()
    {
        var result = Fight(Attacker, Defender with { Hp = 7 }, 0);

        Assert.Equal(["0 Hit 7"], Strikes(result));
        Assert.Contains(new UnitDefeated(1, 0, Defeat.Died), result.Events);
        Assert.Equal([0], result.State.Units.Select(unit => unit.Id));
    }

    [Fact]
    public void AnAttackerCanBeDefeated()
    {
        var result = Fight(Attacker with { Hp = 10 }, Defender, 99, 0);

        Assert.Equal(new UnitDefeated(0, 1, Defeat.Died), result.Events[^1]);
        Assert.Equal([1], result.State.Units.Select(unit => unit.Id));
        // Only the player's units keep a record.
        Assert.Equal((0, 0), (result.State.Unit(1).Wins, result.State.Unit(1).Inventory[0].Kills));
    }

    [Fact]
    public void PursuitStrikesAgainIfFaster()
    {
        Assert.Equal(
            ["0 Hit 10", "1 Hit 10", "0 Hit 10"], Strikes(Fight(Fast(With(Attacker, Skill.Pursuit)), Defender, 0, 0, 0)));
        Assert.Equal(["0 Hit 10", "1 Hit 10"], Strikes(Fight(With(Attacker, Skill.Pursuit), Defender, 0, 0)));
        Assert.Equal(
            ["0 Hit 10", "1 Hit 10", "1 Hit 10"], Strikes(Fight(Attacker, Fast(With(Defender, Skill.Pursuit)), 0, 0, 0)));
    }

    [Fact]
    public void VantageStrikesFirstWithHalfItsHp()
    {
        var defender = With(Defender, Skill.Vantage);

        Assert.Equal(["1 Hit 10", "0 Hit 10"], Strikes(Fight(Attacker, defender with { Hp = 40 }, 0, 0)));
        Assert.Equal(["0 Hit 10", "1 Hit 10"], Strikes(Fight(Attacker, defender with { Hp = 41 }, 0, 0)));
    }

    [Fact]
    public void ThePlayersVantageGoesBeforeTheEnemys()
    {
        var player = With(Attacker, Skill.Vantage) with { Hp = 40 };
        var enemy = With(Defender, Skill.Vantage) with { Hp = 40 };

        var result = Execute(State(player, enemy).WithPhase(1, 1), new AttackOrder(1, enemy.Position, 0, 0), 0, 0);

        Assert.Equal(["0 Hit 10", "1 Hit 10"], Strikes(result));
    }

    [Fact]
    public void AstraStrikesFiveTimes()
    {
        // It also works in the other's turn, and is lost.
        var result = Fight(With(Attacker, Skill.Astra), Defender, 10, 0, 0, 0, 0, 0, 10, 0);

        Assert.Equal([.. Enumerable.Repeat("0 Hit 10", 5), "1 Hit 10"], Strikes(result));
        Assert.Equal(new SkillActivated(0, Skill.Astra), Assert.Single(result.Events.OfType<SkillActivated>()));
        Assert.Equal(["0 Hit 10", "1 Hit 10"], Strikes(Fight(With(Attacker, Skill.Astra), Defender, 11, 0, 11, 0)));
    }

    [Fact]
    public void LunaAlwaysHitsAndIgnoresDefense() => Assert.Equal(
        ["0 Hit 21", "1 Hit 10"], Strikes(Fight(With(Attacker, Skill.Luna), Defender, 10, 99, 0)));

    [Fact]
    public void SolAlwaysHitsAndHealsTheWholeDamage()
    {
        var result = Fight(With(Attacker, Skill.Sol) with { Hp = 50 }, Defender with { Hp = 4 }, 10);

        Assert.Equal(["0 Hit 4"], Strikes(result));
        Assert.Contains(new UnitHealed(0, 50, 60, HealingSource.Strike, GoldPaid: 0), result.Events);
    }

    [Theory]
    [InlineData(Skill.Holy)]
    [InlineData(Skill.Darkness)]
    public void HolyAndDarknessAdd20ToAttackAndDefense(Skill skill)
    {
        var attacker = With(Attacker, skill);

        // It is tried again before the defender strikes.
        Assert.Equal(["0 Hit 30", "1 Hit 1"], Strikes(Fight(attacker, Defender, 10, 0, 10, 0)));
        Assert.Equal(["0 Hit 30", "1 Hit 10"], Strikes(Fight(attacker, Defender, 10, 0, 11, 0)));
    }

    [Fact]
    public void OnlyTheFirstSwordSkillThatWorksCounts()
    {
        var attacker = With(Attacker, Skill.Luna, Skill.Sol, Skill.Holy);

        Assert.Equal(["0 Hit 21", "1 Hit 10"], Strikes(Fight(attacker, Defender, 10, 99, 99, 99, 0)));
        Assert.Equal(["0 Hit 10", "1 Hit 10"], Strikes(Fight(attacker, Defender, 99, 10, 99, 99, 99, 0)));
    }

    [Fact]
    public void SwordSkillsNeedASword()
    {
        var lance = Holding(With(Attacker, Skill.Astra, Skill.Holy), Weapon(type: WeaponType.Lance));

        Assert.Equal(
            ["0 Hit 10", "1 Hit 10"], Strikes(Fight(lance, Holding(Defender, Weapon(type: WeaponType.Lance)), 0, 0)));
    }

    [Fact]
    public void NihilStopsSwordSkillsAndCriticals()
    {
        var attacker = With(Attacker, Skill.Astra, Skill.Luna, Skill.Critical, Skill.Wrath) with { Hp = 41 };

        Assert.Equal(["0 Hit 10", "1 Hit 10"], Strikes(Fight(attacker, With(Defender, Skill.Nihil), 0, 0)));
    }

    [Fact]
    public void AdeptStrikesTwice()
    {
        var attacker = With(Attacker, Skill.Adept);

        // Its chance is the attack speed plus 20.
        Assert.Equal(["0 Hit 10", "0 Hit 10", "1 Hit 10"], Strikes(Fight(attacker, Defender, 27, 0, 0, 0)));
        Assert.Equal(["0 Hit 10", "1 Hit 10"], Strikes(Fight(attacker, Defender, 28, 0, 0)));
        // It does not add to what a brave weapon does.
        Assert.Equal(
            ["0 Hit 10", "0 Hit 10", "1 Hit 10"],
            Strikes(Fight(Holding(attacker, Weapon(trait: WeaponTrait.Brave)), Defender, 27, 0, 0, 0)));
    }

    [Fact]
    public void ABraveWeaponStrikesTwiceAndTenTimesWithAstra()
    {
        var attacker = Holding(Attacker, Weapon(trait: WeaponTrait.Brave));

        Assert.Equal(["0 Hit 10", "0 Hit 10", "1 Hit 10"], Strikes(Fight(attacker, Defender, 0, 0, 0)));
        Assert.Equal(
            11, Strikes(Fight(With(attacker, Skill.Astra), Defender, [10, .. Enumerable.Repeat(99, 12)])).Count());
    }

    [Fact]
    public void AccostStartsTheFightAgain()
    {
        // Its chance is half its HP, plus how much faster it is.
        Assert.Equal(
            ["0 Hit 10", "1 Missed 0", "0 Hit 10", "1 Missed 0"],
            Strikes(Fight(With(Attacker, Skill.Accost), Defender, 0, 99, 39, 0, 99, 40)));
        // Who starts it again strikes first.
        Assert.Equal(
            ["0 Hit 10", "1 Hit 10", "1 Hit 10", "0 Hit 10"],
            Strikes(Fight(Attacker, With(Defender, Skill.Accost), 0, 0, 34, 0, 0, 30)));
        Assert.Equal(2, Strikes(Fight(With(Attacker, Skill.Accost) with { Hp = 24 }, Defender, 0, 99)).Count());
    }

    [Fact]
    public void AccostStopsAfter40Strikes()
    {
        int[] luck = [.. Enumerable.Repeat<int[]>([99, 99, 0], 19).SelectMany(round => round), 99, 99];

        Assert.Equal(40, Strikes(Fight(With(Attacker, Skill.Accost), Defender, luck)).Count());
    }

    [Fact]
    public void MiracleAvoidsWhatFollowsAHitThatLeavesLittleHp()
    {
        var attacker = Holding(Attacker, Weapon(trait: WeaponTrait.Brave));
        var defender = With(Defender, Skill.Miracle);

        // With 5 HP, it takes 60 from the chance.
        var result = Fight(attacker, defender with { Hp = 15 }, 0, 15, 0);
        Assert.Equal(["0 Hit 10", "0 Missed 0", "1 Hit 10"], Strikes(result));
        Assert.True(result.State.Unit(1).IsMiracleReady);
        Assert.Equal(["0 Hit 10", "0 Hit 5"], Strikes(Fight(attacker, defender with { Hp = 15 }, 0, 14)));
        // Little HP is not enough: it must come from a hit of this turn.
        Assert.Equal(["0 Hit 5"], Strikes(Fight(attacker, defender with { Hp = 5 }, 74)));
        Assert.Equal(
            ["0 Missed 0", "0 Hit 5"], Strikes(Fight(attacker, defender with { Hp = 5, IsMiracleReady = true }, 15, 14)));
    }

    [Fact]
    public void PaviseBlocksWithTheLevelAsItsChance()
    {
        var defender = With(Defender, Skill.Pavise) with { Level = 12 };

        var result = Fight(Attacker, defender, 0, 11, 0);
        Assert.Equal(["0 Blocked 0", "1 Hit 10"], Strikes(result));
        // The weapon does not wear out.
        Assert.Equal(50, result.State.Unit(0).Inventory[0].UsesLeft);
        Assert.Equal(["0 Hit 10", "1 Hit 10"], Strikes(Fight(Attacker, defender, 0, 12, 0)));
    }

    [Fact]
    public void CriticalDoublesTheAttack()
    {
        var attacker = With(Attacker, Skill.Critical);

        Assert.Equal(["0 Critical 31", "1 Hit 10"], Strikes(Fight(attacker, Defender, 0, 10, 0)));
        Assert.Equal(["0 Hit 10", "1 Hit 10"], Strikes(Fight(attacker, Defender, 0, 11, 0)));
    }

    [Fact]
    public void WrathIsAlwaysCriticalWithHalfItsHp()
    {
        var attacker = With(Attacker, Skill.Wrath);

        // The number is asked for anyway.
        Assert.Equal(["0 Critical 31", "1 Hit 10"], Strikes(Fight(attacker with { Hp = 41 }, Defender, 0, 99, 0)));
        Assert.Equal(["0 Hit 10", "1 Hit 10"], Strikes(Fight(attacker with { Hp = 42 }, Defender, 0, 0)));
    }

    [Fact]
    public void StealTakesAllTheGoldUpToWhatFits()
    {
        var thief = With(Attacker, Skill.Steal);

        var result = Fight(thief with { Gold = 49000 }, Defender with { Gold = 3000 }, 0, 0);
        Assert.Contains(new GoldStolen(0, 1, 3000), result.Events);
        Assert.Equal((50000, 0), (result.State.Unit(0).Gold, result.State.Unit(1).Gold));

        var full = Fight(thief with { Gold = 50000 }, Defender with { Gold = 3000 }, 0, 0);
        Assert.Equal((50000, 3000), (full.State.Unit(0).Gold, full.State.Unit(1).Gold));
    }

    [Fact]
    public void WhatAnEnemyStealsIsLost()
    {
        var thief = With(Defender, Skill.Steal);
        thief = thief with { Character = thief.Character with { Kind = CharacterKind.Enemy }, Gold = 100 };

        var result = Fight(Attacker with { Gold = 3000 }, thief, 0, 0);

        Assert.Equal((0, 100), (result.State.Unit(0).Gold, result.State.Unit(1).Gold));
    }

    [Fact]
    public void AThiefThatFindsNoGoldGetsTheTargetsWrath()
    {
        var target = With(Defender, Skill.Wrath) with { Hp = 41 };

        // The original's mistake. The target is still angry in its own turn.
        Assert.Equal(
            ["0 Critical 31", "1 Critical 31"], Strikes(Fight(With(Attacker, Skill.Steal), target, 0, 0, 0, 0)));
        Assert.Equal(
            ["0 Hit 10", "1 Critical 31"],
            Strikes(Fight(With(Attacker, Skill.Steal), target with { Gold = 1 }, 0, 0, 0)));
    }

    [Theory]
    [InlineData(WeaponTrait.LifeSteal)]
    [InlineData(WeaponTrait.PermanentMagicSword)]
    public void ADrainingWeaponHealsWhatTheTargetLosesAndIsNotBlocked(WeaponTrait trait)
    {
        var attacker = Holding(Attacker, Weapon(trait: trait)) with { Hp = 50 };

        var result = Fight(attacker, With(Defender, Skill.Pavise) with { Hp = 4 }, 0);

        Assert.Equal(54, result.State.Unit(0).Hp);
    }

    [Fact]
    public void AStatusSwordCanInflictItsStatus()
    {
        var attacker = Holding(Attacker, Weapon(trait: WeaponTrait.StatusSword, additionalInfo: Sleep));

        // Its chance is 30 less the resistance, and it lasts from 4 to 6 turns. Who sleeps does not strike.
        var result = Fight(attacker, Defender, 0, 18, 34);
        Assert.Equal(["0 Hit 10"], Strikes(result));
        Assert.Contains(new StatusInflicted(1, UnitStatus.Sleep, 5), result.Events);
        Assert.Equal(
            (UnitStatus.Sleep, 5), (result.State.Unit(1).Status, result.State.Unit(1).StatusTurnsLeft));
        Assert.Equal(["0 Hit 10", "1 Hit 10"], Strikes(Fight(attacker, Defender, 0, 19, 0)));
        // It is not tried again on who already has it.
        Assert.Equal(["0 Hit 10"], Strikes(Fight(attacker, Defender with { Status = UnitStatus.Sleep }, 0)));
    }

    [Fact]
    public void AStatusSwordAlwaysWorksOnWhoHasMoreThan30OfResistance()
    {
        var attacker = Holding(Attacker, Weapon(trait: WeaponTrait.StatusSword, additionalInfo: Sleep));
        // Its resistance is 30, plus 5 of the ring.
        var defender = Holding(Defender, Sword, TestData.Ring(5)) with
        {
            PersonalStats = Defender.PersonalStats! with { Resistance = 20 },
        };

        // The original's mistake.
        Assert.Contains(new StatusInflicted(1, UnitStatus.Sleep, 4), Fight(attacker, defender, 0, 99, 0).Events);
    }

    [Fact]
    public void AStatusSwordUsesLuckOnWhoItDefeats()
    {
        var attacker = Holding(Attacker, Weapon(trait: WeaponTrait.StatusSword, additionalInfo: Silence));
        var silenced = Defender with { Hp = 5, Status = UnitStatus.Silence };

        Assert.DoesNotContain(
            Fight(attacker, Defender with { Hp = 5 }, 0, 0, 0).Events, happened => happened is StatusInflicted);
        Assert.Equal(["0 Hit 5"], Strikes(Fight(attacker, silenced, 0)));
        // A prisoner is no longer silenced when it is tried.
        Assert.Equal(["0 Hit 5"], Strikes(Fight(attacker, With(silenced, Skill.PrisonerOfWar), 0, 99)));
    }

    [Fact]
    public void HelLeaves1HpAndIsNotBlocked()
    {
        var result = Fight(
            Holding(Attacker, Weapon(trait: WeaponTrait.Hel)), With(Defender, Skill.Pavise) with { Hp = 50 }, 0, 0);

        Assert.Equal(["0 Hit 49", "1 Hit 10"], Strikes(result));
        Assert.Equal(1, result.State.Unit(1).Hp);
    }

    [Fact]
    public void SomeCannotAnswer()
    {
        var uncounterable = Holding(Attacker, Weapon(trait: WeaponTrait.Uncounterable));
        var mage = Holding(Defender, Weapon(type: WeaponType.Fire));

        Assert.Single(Strikes(Fight(uncounterable, With(Defender, Skill.Vantage) with { Hp = 40 }, 0)));
        Assert.Single(Strikes(Fight(Attacker, mage with { Status = UnitStatus.Silence }, 0)));
        Assert.Single(Strikes(Fight(Attacker, Defender with { Status = UnitStatus.Sleep }, 0)));
        Assert.Single(Strikes(Fight(Attacker, Holding(Defender), 0)));
    }

    [Fact]
    public void AWeaponThatBreaksDoesNotStrikeAgain()
    {
        var attacker = Holding(Fast(With(Attacker, Skill.Pursuit)), Weapon(trait: WeaponTrait.Brave));
        attacker = attacker with { Inventory = [attacker.Inventory[0] with { UsesLeft = 1, Kills = 3 }] };

        var result = Fight(attacker, Defender, 0, 0);

        Assert.Equal(["0 Hit 10", "1 Hit 10"], Strikes(result));
        Assert.Contains(new WeaponBroke(0, 0), result.Events);
        Assert.Equal(
            new InventoryItem(Broken, 0, 3, Unbroken: attacker.Inventory[0].Item), result.State.Unit(0).Inventory[0]);
        Assert.Equal(0, result.State.Unit(0).EquippedSlot);
    }

    [Fact]
    public void ADrainedTomeIsNoLongerEquipped()
    {
        var attacker = Holding(Attacker, Weapon(type: WeaponType.Fire));
        attacker = attacker with { Inventory = [attacker.Inventory[0] with { UsesLeft = 1 }] };

        Assert.Null(Fight(attacker, Defender, 0, 0).State.Unit(0).EquippedSlot);
    }

    [Fact]
    public void OnlyThePlayersWeaponsWearOutAndOnlyWhenTheyHit()
    {
        Assert.Equal((49, 50), Uses(Fight(Attacker, Defender, 0, 0)));
        Assert.Equal((50, 50), Uses(Fight(Attacker, Defender, 99, 0)));

        static (int?, int?) Uses(OrderResult result) =>
            (result.State.Unit(0).Inventory[0].UsesLeft, result.State.Unit(1).Inventory[0].UsesLeft);
    }

    [Theory]
    [InlineData(3, 4)]
    [InlineData(100, 100)]
    public void TheWinnersWeaponCountsItsKills(int before, int after)
    {
        // The kills from 50 on make it critical, which needs a number.
        int[] luck = before < 50 ? [0] : [0, 99];
        var attacker = Attacker with { Inventory = [Attacker.Inventory[0] with { Kills = before }], Wins = 7 };

        var winner = Fight(attacker, Defender with { Hp = 10 }, luck).State.Unit(0);

        Assert.Equal((after, 8), (winner.Inventory[0].Kills, winner.Wins));
    }

    [Fact]
    public void ThePlayerGetsWhatTheEnemyDrops()
    {
        var enemy = Dropping(Defender);

        var result = Fight(Attacker, enemy, 0);
        Assert.Contains(new ItemObtained(0, Jewel), result.Events);
        Assert.Equal([Sword, Jewel], result.State.Unit(0).Inventory.Select(carried => carried.Item));

        // An ally does not take it.
        var ally = State(Attacker with { Army = 2 }, enemy).WithPhase(1, 2);
        var defeated = Execute(ally, new AttackOrder(0, Gate, 0, 1), 0).State;
        Assert.Single(defeated.Unit(0).Inventory);
        Assert.Empty(defeated.TakenDrops);
    }

    [Fact]
    public void AnItemIsNotDroppedTwice()
    {
        var other = Dropping(Unit(2, 1, new Tile(4, 5)));
        var state = Execute(State(Attacker, Dropping(Defender), other), new AttackOrder(0, Gate, 0, 1), 0).State;
        state = state.With(state.Unit(0) with { HasActed = false });

        // Even if the second one carries another like it.
        state = Execute(state, new AttackOrder(0, Gate, 0, 2), 0).State;

        Assert.Equal([Sword, Jewel], state.Unit(0).Inventory.Select(carried => carried.Item));
    }

    [Theory]
    [InlineData(Defeat.Escaped, Skill.Escape, Skill.PrisonerOfWar)]
    [InlineData(Defeat.Captured, Skill.PrisonerOfWar)]
    [InlineData(Defeat.Died)]
    public void NotEveryoneDefeatedDies(Defeat outcome, params Skill[] skills)
    {
        var result = Fight(Attacker, With(Defender, skills) with { Hp = 10 }, 0);

        Assert.Contains(new UnitDefeated(1, 0, outcome), result.Events);
        Assert.Single(result.State.Units);
    }

    [Fact]
    public void CantoMovesAgainWithWhatWasLeft()
    {
        var rider = With(Attacker, Skill.Canto) with { Position = new Tile(5, 7) };
        var runner = Runner(new FixedNumbers(0, 0));

        // It can move 60, and each tile costs 7.
        var attacked = runner.Execute(
            State(rider, Defender, Unit(2, 0, new Tile(0, 0))), new AttackOrder(0, Gate, 0, 1));
        Assert.Equal(new CantoStarted(0), attacked.Events[^1]);
        Assert.Equal(46, attacked.State.Unit(0).CantoMovement);
        Assert.False(attacked.State.Unit(0).HasActed);

        // Nothing else can happen until it moves.
        Order[] others = [new AttackOrder(0, Gate, 0, 1), new WaitOrder(2, new Tile(0, 0)), new EndPhaseOrder()];
        Assert.All(others, order => Assert.Contains(
            "must finish its second move",
            Assert.Throws<InvalidOrderException>(() => runner.Execute(attacked.State, order)).Message));
        Assert.Throws<InvalidOrderException>(() => runner.Execute(attacked.State, new WaitOrder(0, new Tile(5, 12))));

        var moved = runner.Execute(attacked.State, new WaitOrder(0, new Tile(5, 11))).State.Unit(0);
        Assert.Equal((new Tile(5, 11), true, null), (moved.Position, moved.HasActed, moved.CantoMovement));
    }

    [Fact]
    public void ThePlayersUnitEquipsWhatItAttacksWith()
    {
        var two = Holding(Attacker, Sword, Weapon(id: 1));
        Assert.Equal(1, Execute(State(two, Defender), new AttackOrder(0, Gate, 1, 1), 0, 0).State.Unit(0).EquippedSlot);

        var enemy = Holding(Defender, Sword, Weapon(id: 1));
        var result = Execute(
            State(Attacker, enemy).WithPhase(1, 1), new AttackOrder(1, enemy.Position, 1, 0), 0, 0);
        Assert.Equal(0, result.State.Unit(1).EquippedSlot);
    }

    [Fact]
    public void AnAssaultCrossesTheGateBothWays()
    {
        var guard = Defender with { Position = Castle };
        var state = State(Attacker, guard);

        Assert.Equal(["0 Hit 10", "1 Hit 10"], Strikes(Execute(state, new AttackOrder(0, Gate, 0, 1, IsAssault: true), 0, 0)));
        Assert.Equal(
            ["1 Hit 10", "0 Hit 10"],
            Strikes(Execute(state.WithPhase(1, 1), new AttackOrder(1, Castle, 0, 0, IsAssault: true), 0, 0)));
        // A bow reaches it without an assault, and only so.
        var archer = State(Holding(Attacker, Weapon(type: WeaponType.Bow, minRange: 2, maxRange: 2)), guard);
        Assert.Equal(["0 Hit 10"], Strikes(Execute(archer, new AttackOrder(0, Gate, 0, 1), 0)));
        AssertInvalid("reaches one tile", archer, new AttackOrder(0, Gate, 0, 1, IsAssault: true));
    }

    [Fact]
    public void OnlyThePlayerDecidesWhetherToGoInAfterAnAssault()
    {
        var foe = Unit(0, 1, Gate);
        var guard = Unit(1, 0, Castle) with { Hp = 10 };
        var order = new AttackOrder(0, Gate, 0, 1, IsAssault: true);

        var result = Execute(State(foe, guard).WithCastleOwner(0, 0).WithPhase(1, 1), order, 0);

        Assert.Contains(new CastleTaken(0, 0, Army: 1), result.Events);
        Assert.Equal(1, result.State.CastleOwners[0]);
        Assert.True(result.State.Unit(0).HasActed);

        var players = Execute(State(foe with { Army = 0 }, guard with { Army = 1 }), order, 0);

        Assert.Empty(players.Events.OfType<CastleTaken>());
        Assert.Equal(1, players.State.CastleOwners[0]);
    }

    [Theory]
    [InlineData(true, 4, true)]
    [InlineData(false, 4, false)]
    [InlineData(true, null, false)]
    public void GroupRemembersThatItLostItsLeader(bool isLeader, int? group, bool expected)
    {
        var result = Fight(Attacker, Defender with { Hp = 7, IsLeader = isLeader, Ai = group }, 0);

        Assert.Equal(expected ? [(1, 4)] : [], result.State.LeaderlessGroups);
    }

    [Fact]
    public void WrongAttacksChangeNothing()
    {
        var mace = Weapon(type: WeaponType.Axe);
        var state = State(Holding(Attacker, Sword, mace, Jewel), Defender, Unit(2, 2, new Tile(5, 6)));

        AssertInvalid("none in place 3", state, new AttackOrder(0, Gate, 3, 1));
        AssertInvalid("none in place -1", state, new AttackOrder(0, Gate, -1, 1));
        AssertInvalid("cannot fight with the item in place 1", state, new AttackOrder(0, Gate, 1, 1));
        AssertInvalid("cannot fight with the item in place 2", state, new AttackOrder(0, Gate, 2, 1));
        AssertInvalid("no unit 9", state, new AttackOrder(0, Gate, 0, 9));
        AssertInvalid("not an enemy", state, new AttackOrder(0, Gate, 0, 2));
        AssertInvalid("not an enemy", state, new AttackOrder(0, Gate, 0, 0));
        AssertInvalid("does not reach", state, new AttackOrder(0, new Tile(4, 5), 0, 1));
        AssertInvalid("cannot assault", state, new AttackOrder(0, Gate, 0, 1, IsAssault: true));
        AssertInvalid("cannot stop", state, new AttackOrder(0, Defender.Position, 0, 1));
        AssertInvalid("phase of army 0", state, new AttackOrder(1, Defender.Position, 0, 0));
        AssertInvalid(
            "silenced",
            State(Holding(Attacker, Weapon(type: WeaponType.Fire)) with { Status = UnitStatus.Silence }, Defender),
            new AttackOrder(0, Gate, 0, 1));
    }

    /// <summary>With no numbers to give, asking for one would fail in another way.</summary>
    private static void AssertInvalid(string reason, BattleState state, AttackOrder order) =>
        Assert.Contains(reason, Assert.Throws<InvalidOrderException>(() => Execute(state, order)).Message);

    private static IEnumerable<string> Strikes(OrderResult result) =>
        result.Events.OfType<Struck>().Select(strike => $"{strike.UnitId} {strike.Result} {strike.HpLost}");

    private static OrderResult Fight(BattleUnit attacker, BattleUnit defender, params int[] luck) =>
        Execute(State(attacker, defender), new AttackOrder(0, attacker.Position, 0, 1), luck);

    private static OrderResult Execute(BattleState state, AttackOrder order, params int[] luck)
    {
        var numbers = new FixedNumbers(luck);
        var result = Runner(numbers).Execute(state, order);
        Assert.Equal(0, numbers.Left);
        return result;
    }

    private static BattleRunner Runner(IRandomNumbers numbers) =>
        new(TestData.Combat, TestData.Terrain, TestData.HolyBlood, [Broken, Jewel], numbers);

    private static BattleUnit Unit(int id, int army, Tile position) => TestData.Unit(id, Sword) with
    {
        // Out of the way of the characters that the rules name.
        Character = TestData.Character(90 + id),
        Class = TestData.Class(
            (WeaponType.Sword, WeaponRank.A), (WeaponType.Lance, WeaponRank.A), (WeaponType.Bow, WeaponRank.A),
            (WeaponType.Fire, WeaponRank.A)),
        PersonalStats = TestData.All(1) with { Hp = 80 },
        Hp = 80,
        Army = army,
        Position = position,
        EquippedSlot = 0,
    };

    private static BattleUnit With(BattleUnit unit, params Skill[] skills) =>
        unit with { Character = unit.Character with { Skills = [.. unit.Character.Skills, .. skills] } };

    /// <summary>With little HP and the only jewel there is.</summary>
    private static BattleUnit Dropping(BattleUnit unit) => Holding(unit, Sword, Jewel) with
    {
        Hp = 10,
        Character = unit.Character with { DropItemId = Jewel.Id, DropId = 7 },
    };

    private static BattleUnit Fast(BattleUnit unit) =>
        unit with { PersonalStats = unit.PersonalStats! with { Speed = 2 } };

    private static BattleUnit Holding(BattleUnit unit, params ItemData[] items) => unit with
    {
        Inventory = [.. items.Select(item => new InventoryItem(item, item.Durability))],
        EquippedSlot = items.Length == 0 ? null : 0,
    };

    private static ItemData Weapon(
        int id = 0,
        WeaponType type = WeaponType.Sword,
        WeaponTrait trait = WeaponTrait.None,
        int additionalInfo = 0,
        int minRange = 1,
        int maxRange = 1)
    {
        var item = TestData.Weapon(id, type, trait: trait, minRange: minRange, maxRange: maxRange);
        return item with
        {
            BrokenItemId = BrokenId,
            Weapon = item.Weapon! with { Might = 10, Accuracy = 70, Weight = 3, AdditionalInfo = additionalInfo },
        };
    }

    /// <summary>In the player's phase. The enemy has a castle, and the army 2 is the player's ally.</summary>
    private static BattleState State(params BattleUnit[] units)
    {
        const int Side = 13;
        ArmyData[] armies =
        [
            new(null, null, [Allegiance.Own, Allegiance.Enemy, Allegiance.Allied]),
            new(null, 0, [Allegiance.Enemy, Allegiance.Own, Allegiance.Enemy]),
            new(null, null, [Allegiance.Allied, Allegiance.Enemy, Allegiance.Own]),
        ];
        var terrain = Enumerable.Range(0, Side).Select(_ => new int[Side]).ToArray();
        return new BattleState(
            new BattleMap(terrain),
            armies,
            units,
            [new LocationData(0, LocationKind.Castle, "城", Castle.X, Castle.Y)],
            turn: 1);
    }
}
