using System.Collections.Immutable;
using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;

namespace Fe4.Core.Tests;

/// <summary>
/// The attacker is unit 0, of the player, and the defender is unit 1, of the enemy. Unless a test changes something,
/// all their stats are 11, their luck is 1, and their weapons have 10 of might, 70 of accuracy and 3 of weight.
/// </summary>
public sealed class BattleForecastTests
{
    private const int Hill = 1;
    private const int HillAvoid = 30;

    private static readonly ItemData Sword = Weapon();
    private static readonly ItemData Tome = Weapon(id: 70, type: WeaponType.Thunder, maxRange: 2);

    private static readonly BattleUnit Attacker = Unit(0, 0, new Tile(5, 5), Sword);
    private static readonly BattleUnit Defender = Unit(1, 1, new Tile(6, 5), Sword);

    [Fact]
    public void BothSidesComeFromTheirStatsAndWeapons()
    {
        var forecast = Forecast(Attacker, Defender);

        // Attack speed 11 - 3. Hit 70 + 2 * 11. Avoid 2 * 8 + 1. Might 10 + 11.
        var expected = new FighterForecast(
            0, 0, Sword, AttackSpeed: 8, Hit: 92, Avoid: 17, HitChance: 75, CriticalChance: 0, Might: 21, Defense: 11,
            Damage: 10, StrikesPerTurn: 1, FollowsUp: false);
        Assert.Equal(1, forecast.Distance);
        Assert.Equal(expected, forecast.Attacker);
        Assert.Equal(expected with { UnitId = 1 }, forecast.Defender);
    }

    [Fact]
    public void HpLeftCountsEveryAttackOfTheOther()
    {
        // The defender is slower, so it strikes once.
        var pursuer = Attacker with { Hp = 25, Class = Attacker.Class with { Skills = [Skill.Pursuit] } };
        var slow = Defender with { Hp = 25, Class = Defender.Class with { BaseStats = TestData.All(10) with { Speed = 5 } } };

        var forecast = Forecast(pursuer, slow);

        Assert.Equal((10, 2), (forecast.Attacker.Damage, forecast.Attacker.Attacks));
        Assert.Equal(5, forecast.HpLeft(slow));
        Assert.Equal(15, forecast.HpLeft(pursuer));
        Assert.Equal(0, forecast.HpLeft(slow with { Hp = 20 }));
        Assert.Equal(0, forecast.HpLeft(slow with { Hp = 7 }));
        Assert.Throws<ArgumentException>(() => forecast.HpLeft(slow with { Id = 2 }));
    }

    [Fact]
    public void HpLeftIsAllIfTheOtherCannotStrike()
    {
        var unarmed = Defender with { EquippedSlot = null, Inventory = [] };

        Assert.Equal(Attacker.Hp, Forecast(Attacker, unarmed).HpLeft(Attacker));
    }

    [Fact]
    public void WeaponNumbersDoNotDependOnAnybodyElse()
    {
        var enemyNextToIt = Defender with { Position = new Tile(5, 4) };
        var state = State(new Tile(5, 5), Attacker with { Inventory = With(Attacker, Sword, Tome).Inventory }, enemyNextToIt);

        Assert.Equal(new WeaponNumbers(21, 92, 17 + HillAvoid), Forecaster().WeaponNumbersOf(state, 0, 0));
        Assert.Equal(new WeaponNumbers(21, 92, 17 + HillAvoid), Forecaster().WeaponNumbersOf(state, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Forecaster().WeaponNumbersOf(state, 0, 2));
    }

    [Fact]
    public void NumbersOfAUnitLeaveOutTheTerrain()
    {
        Assert.Equal(new WeaponNumbers(21, 92, 17), Forecaster().NumbersOf(With(Attacker, Sword)));
        // Without a weapon it is faster.
        var unarmed = Forecaster().NumbersOf(Attacker with { Inventory = [], EquippedSlot = null });
        Assert.Equal((0, 0), (unarmed.Might, unarmed.Hit));
        Assert.Equal(17 + 2 * Sword.Weapon!.Weight, unarmed.Avoid);
    }

    [Fact]
    public void AGenericEnemyHasNoLuck()
    {
        var generic = Defender with { PersonalStats = null, Level = 0 };

        // Its stats are 10, those of its class.
        Assert.Equal(14, Forecast(Attacker, generic).Defender.Avoid);
    }

    [Fact]
    public void TerrainChangesTheAvoidOfWhoStandsOnIt()
    {
        var forecast = Forecast(Attacker, Defender with { Position = new Tile(5, 4) }, hill: new Tile(5, 4));

        Assert.Equal(17 + HillAvoid, forecast.Defender.Avoid);
        Assert.Equal(75 - HillAvoid, forecast.Attacker.HitChance);
        Assert.Equal(17, forecast.Attacker.Avoid);
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(200, 100)]
    public void HitChanceStaysBetween0And100(int accuracy, int chance)
    {
        var forecast = Forecast(With(Attacker, Weapon(accuracy: accuracy)), Defender);

        Assert.Equal(chance, forecast.Attacker.HitChance);
        Assert.Equal(0, Forecast(With(Attacker, Weapon(accuracy: -10)), Defender).Attacker.HitChance);
    }

    [Theory]
    [InlineData(0, 1)] // It would take nothing.
    [InlineData(100, 80)]
    public void DamageStaysBetween1And80(int might, int damage) =>
        Assert.Equal(damage, Forecast(With(Attacker, Weapon(might: might)), Defender).Attacker.Damage);

    [Fact]
    public void MagicUsesMagicAgainstResistance()
    {
        var mage = With(Attacker, Tome) with { PersonalStats = Personal with { Magic = 5 } };
        var target = Defender with { PersonalStats = Personal with { Resistance = 4, Defense = 9 } };

        var forecast = Forecast(mage, target);

        Assert.Equal((25, 14), (forecast.Attacker.Might, forecast.Defender.Defense));
        Assert.Equal(11, forecast.Attacker.Defense);
        Assert.Equal(19, Forecast(Attacker, target).Defender.Defense);
    }

    [Fact]
    public void StatsAreThoseOfTheChosenWeaponAndNotOfTheEquippedOne()
    {
        // The weapon of Baldr adds 1 to every stat and that of Dain, 3.
        var unit = With(Attacker, Weapon(statBonus: 1), Weapon(statBonus: 3));

        var chosen = Forecast(unit, Defender, slot: 1).Attacker;

        Assert.Equal(1, chosen.WeaponSlot);
        Assert.Equal((11, 24, 14), (chosen.AttackSpeed, chosen.Might, chosen.Defense));
    }

    [Fact]
    public void TheWeaponTriangleAddsToHitAndAvoid()
    {
        var forecast = Forecast(With(Attacker, Weapon(type: WeaponType.Lance)), Defender);

        Assert.Equal((112, 37), (forecast.Attacker.Hit, forecast.Attacker.Avoid));
        Assert.Equal((92, 17), (forecast.Defender.Hit, forecast.Defender.Avoid));
    }

    [Fact]
    public void AnUnarmedDefenderStillHasDefenseAndAvoid()
    {
        var forecast = Forecast(With(Attacker, Weapon(type: WeaponType.Lance)), Defender with { Inventory = [], EquippedSlot = null });
        var defender = forecast.Defender;

        Assert.Null(defender.WeaponSlot);
        Assert.Null(defender.Weapon);
        Assert.Equal((11, 23, 11), (defender.AttackSpeed, defender.Avoid, defender.Defense));
        Assert.Equal((0, 0, 0, 0, 0), (defender.Hit, defender.Might, defender.Damage, defender.CriticalChance, defender.Attacks));
        // Without two weapons there is no triangle.
        Assert.Equal(92, forecast.Attacker.Hit);
    }

    [Fact]
    public void AWeaponIsCertainToDealCriticalHitsToAWeakClass()
    {
        var slayer = With(Attacker, Weapon(effectiveAgainst: Effectiveness.Armor));
        var weak = Defender with { Class = Defender.Class with { Id = 1 } };

        Assert.Equal(100, Forecast(slayer, weak).Attacker.CriticalChance);
        Assert.Equal(0, Forecast(slayer, Defender).Attacker.CriticalChance);
        Assert.Equal(0, Forecast(Attacker, weak).Attacker.CriticalChance);
        Assert.Equal(0, Forecast(slayer with { Status = UnitStatus.Sleep }, weak).Attacker.CriticalChance);
    }

    [Fact]
    public void TheCriticalSkillGivesAsMuchAsSkill()
    {
        var fromCharacter = Attacker with { Character = Attacker.Character with { Skills = [Skill.Critical] } };
        var fromClass = Attacker with { Class = Attacker.Class with { Skills = [Skill.Critical] } };
        var killer = Weapon() with { Skills = [Skill.Critical] };

        Assert.Equal(11, Forecast(fromCharacter, Defender).Attacker.CriticalChance);
        Assert.Equal(11, Forecast(fromClass, Defender).Attacker.CriticalChance);
        Assert.Equal(11, Forecast(With(Attacker, killer), Defender).Attacker.CriticalChance);
        Assert.Equal(0, Forecast(With(Attacker, Sword, killer), Defender).Attacker.CriticalChance);
    }

    [Theory]
    [InlineData(49, CharacterKind.Static, 0)]
    [InlineData(50, CharacterKind.Static, 11)]
    [InlineData(100, CharacterKind.Child, 61)]
    [InlineData(100, CharacterKind.Holy, 0)]
    public void AWeaponWith50KillsDealsCriticalHits(int kills, CharacterKind kind, int critical)
    {
        var unit = Attacker with
        {
            Character = Attacker.Character with { Kind = kind },
            Inventory = [new InventoryItem(Sword, 50, kills)],
        };

        Assert.Equal(critical, Forecast(unit, Defender).Attacker.CriticalChance);
    }

    [Fact]
    public void NobodyAnswersAnUncounterableWeapon()
    {
        var forecast = Forecast(With(Attacker, Weapon(trait: WeaponTrait.Uncounterable)), Defender);

        Assert.Equal((1, 0), (forecast.Attacker.Attacks, forecast.Defender.Attacks));
        Assert.Equal((0, 21), (forecast.Defender.StrikesPerTurn, forecast.Defender.Might));
        // It only matters when attacking.
        Assert.Equal(1, Forecast(Attacker, With(Defender, Weapon(trait: WeaponTrait.Uncounterable))).Attacker.Attacks);
    }

    [Fact]
    public void ABraveWeaponStrikesTwiceEachTurn()
    {
        var brave = Fast(With(Attacker, Weapon(trait: WeaponTrait.Brave)));
        var pursuit = brave with { Character = brave.Character with { Skills = [Skill.Pursuit] } };

        Assert.Equal((2, false, 2), Attacks(Forecast(brave, Defender).Attacker));
        Assert.Equal((2, true, 4), Attacks(Forecast(pursuit, Defender).Attacker));
    }

    [Fact]
    public void PursuitFollowsUpOnlyWithMoreAttackSpeed()
    {
        var pursuit = Attacker with { Character = Attacker.Character with { Skills = [Skill.Pursuit] } };

        Assert.Equal((1, false, 1), Attacks(Forecast(pursuit, Defender).Attacker));
        Assert.Equal((1, true, 2), Attacks(Forecast(Fast(pursuit), Defender).Attacker));
        Assert.Equal((1, false, 1), Attacks(Forecast(Fast(pursuit) with { Character = Attacker.Character }, Defender).Attacker));
        Assert.Equal((0, false, 0), Attacks(Forecast(Fast(pursuit) with { Status = UnitStatus.Sleep }, Defender).Attacker));
    }

    [Fact]
    public void SleepStopsEveryoneAndSilenceOnlyMagic()
    {
        var mage = With(Defender, Tome);

        Assert.Equal(0, Forecast(Attacker, Defender with { Status = UnitStatus.Sleep }).Defender.Attacks);
        Assert.Equal(1, Forecast(Attacker, Defender with { Status = UnitStatus.Silence }).Defender.Attacks);
        Assert.Equal(0, Forecast(Attacker, mage with { Status = UnitStatus.Silence }).Defender.Attacks);
        Assert.Equal(1, Forecast(Attacker, mage).Defender.Attacks);
    }

    [Fact]
    public void AnEnemyAnswersWithTheFirstWeaponThatReaches()
    {
        var archer = With(Attacker, Bow());
        var enemy = With(Defender, Sword, Bow()) with { Position = new Tile(7, 5) };

        var forecast = Forecast(archer, enemy);

        Assert.Equal((2, 1, 1), (forecast.Distance, forecast.Defender.WeaponSlot, forecast.Defender.Attacks));
    }

    [Fact]
    public void AnEnemyWithoutAWeaponThatReachesKeepsItsOwn()
    {
        var forecast = Forecast(With(Attacker, Bow()), Defender with { Position = new Tile(7, 5) });

        Assert.Equal((0, 0), (forecast.Defender.WeaponSlot, forecast.Defender.Attacks));
    }

    [Fact]
    public void ThePlayersUnitsAnswerWithWhatTheyHaveEquipped()
    {
        var unit = With(Attacker, Sword, Bow());
        var archer = With(Defender, Bow()) with { Position = new Tile(7, 5) };

        var defender = Forecast(archer, unit).Defender;

        Assert.Equal((0, 0), (defender.WeaponSlot, defender.Attacks));
        Assert.Equal(1, Forecast(archer, unit with { EquippedSlot = 1 }).Defender.Attacks);
    }

    [Theory]
    [InlineData(WeaponTrait.RangedMagicSword)]
    [InlineData(WeaponTrait.PermanentMagicSword)]
    public void AMagicSwordBecomesATomeFromAfar(WeaponTrait trait)
    {
        var sword = Weapon(trait: trait, maxRange: 2, statBonus: 3, additionalInfo: Tome.Id);
        var unit = With(Attacker, sword) with { PersonalStats = Personal with { Magic = 5 } };
        var fire = With(Defender, Weapon(type: WeaponType.Fire, maxRange: 2));

        var near = Forecast(unit, fire).Attacker;
        var far = Forecast(unit, fire with { Position = new Tile(7, 5) });

        Assert.Equal((sword, 24), (near.Weapon, near.Might));
        Assert.Equal((Tome, 25), (far.Attacker.Weapon, far.Attacker.Might));
        // As Thunder, it has the advantage over Fire, and loses the sword's bonus to everything but its own defense.
        Assert.Equal(112, far.Attacker.Hit);
        Assert.Equal(14, far.Attacker.Defense);
    }

    [Fact]
    public void AMagicSwordWithoutItsTomeSaysWhatIsMissing()
    {
        var sword = Weapon(id: 15, trait: WeaponTrait.RangedMagicSword, maxRange: 2, additionalInfo: 99);

        var error = Assert.Throws<InvalidOperationException>(
            () => Forecast(With(Attacker, sword), Defender with { Position = new Tile(7, 5) }));

        Assert.Contains("Item 15 becomes item 99 from afar", error.Message);
    }

    [Fact]
    public void LoptyrHalvesTheMightOfAllButNaga()
    {
        var loptyr = With(Defender, Weapon(id: 84, trait: WeaponTrait.HalveAttack));

        Assert.Equal(10, Forecast(Attacker, loptyr).Attacker.Might);
        Assert.Equal(21, Forecast(With(Attacker, Weapon(trait: WeaponTrait.NegateHalveAttack, additionalInfo: 84)), loptyr).Attacker.Might);
        Assert.Equal(10, Forecast(With(Attacker, Weapon(trait: WeaponTrait.NegateHalveAttack, additionalInfo: 85)), loptyr).Attacker.Might);
        Assert.Equal(21, Forecast(Attacker, loptyr).Defender.Might);
    }

    [Theory]
    [InlineData(3, 0, 10)]
    [InlineData(4, 0, 0)]
    [InlineData(3, 2, 10)] // An ally's counts too.
    [InlineData(3, 1, 0)]
    public void CharmHelpsThoseWithin3Tiles(int distance, int army, int bonus)
    {
        var charming = Friend(2, new Tile(5, 5 + distance)) with { Army = army };
        charming = charming with { Character = charming.Character with { Skills = [Skill.Charm] } };

        var attacker = Forecast(Attacker, Defender, charming).Attacker;

        Assert.Equal((92 + bonus, 17 + bonus), (attacker.Hit, attacker.Avoid));
    }

    [Fact]
    public void ANearbyLoverHelps()
    {
        var attacker = Attacker with { LoverId = 2 };

        Assert.Equal(102, Forecast(attacker, Defender, Friend(2, new Tile(5, 8))).Attacker.Hit);
        Assert.Equal(92, Forecast(attacker, Defender, Friend(2, new Tile(5, 9))).Attacker.Hit);
        Assert.Equal(92, Forecast(attacker, Defender, Friend(3, new Tile(5, 8))).Attacker.Hit);
    }

    [Theory]
    [InlineData(1)] // Sigurd
    [InlineData(25)] // Seliph
    public void ThePlayersLeaderHelpsItselfAndThoseNearby(int id)
    {
        var lord = Friend(id, new Tile(5, 8)) with { IsLeader = false };
        lord = lord with { Character = lord.Character with { LeadershipStars = 2 } };

        Assert.Equal(102, Forecast(Attacker, Defender, lord).Attacker.Hit);
        Assert.Equal(92, Forecast(Attacker, Defender, lord with { Position = new Tile(5, 9) }).Attacker.Hit);
        Assert.Equal(102, Forecast(Attacker with { Character = lord.Character }, Defender).Attacker.Hit);
    }

    [Fact]
    public void OnlyTheLeaderOfTheSamePlanHelpsAnEnemy()
    {
        var follower = Defender with { Ai = 4 };
        var leader = Friend(50, new Tile(6, 7)) with { Army = 1, IsLeader = true, Ai = 4 };
        leader = leader with { Character = leader.Character with { LeadershipStars = 3 } };

        Assert.Equal(107, Forecast(Attacker, follower, leader).Defender.Hit);
        Assert.Equal(92, Forecast(Attacker, follower, leader with { Ai = 5 }).Defender.Hit);
        Assert.Equal(92, Forecast(Attacker, follower, leader with { IsLeader = false }).Defender.Hit);
        // A leader has its own stars, and nobody else's.
        var second = follower with { IsLeader = true, Character = Named(51) with { LeadershipStars = 1 } };
        Assert.Equal(97, Forecast(Attacker, second, leader).Defender.Hit);
    }

    [Fact]
    public void AnAdjacentLoverAddsToTheCriticalChanceOfTheAttacker()
    {
        var attacker = Attacker with { LoverId = 2 };
        var lover = Friend(2, new Tile(5, 6)) with { LoverId = Attacker.Character.Id };

        Assert.Equal(25, Forecast(attacker, Defender, lover).Attacker.CriticalChance);
        Assert.Equal(0, Forecast(attacker, Defender, lover with { Position = new Tile(5, 7) }).Attacker.CriticalChance);
        Assert.Equal(0, Forecast(Defender, attacker, lover).Defender.CriticalChance);
    }

    [Fact]
    public void AnAdjacentSiblingAddsToTheCriticalChance()
    {
        var attacker = Attacker with { Character = Named(12) };
        var sibling = Friend(11, new Tile(4, 5));

        Assert.Equal(15, Forecast(attacker, Defender, sibling).Attacker.CriticalChance);
        Assert.Equal(0, Forecast(attacker, Defender, sibling with { Position = new Tile(4, 4) }).Attacker.CriticalChance);
        Assert.Equal(0, Forecast(attacker, Defender, sibling with { Army = 2 }).Attacker.CriticalChance);
        // The lover goes first, and they do not add up.
        Assert.Equal(25, Forecast(attacker with { LoverId = 2 }, Defender, sibling, Friend(2, new Tile(5, 6))).Attacker.CriticalChance);
    }

    [Fact]
    public void ThreeAroundTheEnemyMakeATriangleAttack()
    {
        var attacker = Attacker with { Character = Named(22), LoverId = 21 };
        var one = Friend(21, new Tile(6, 4));
        var other = Friend(23, new Tile(6, 6));

        Assert.Equal(60, Forecast(attacker, Defender, one, other).Attacker.CriticalChance);
        Assert.Equal(0, Forecast(attacker, Defender, one, other with { Position = new Tile(8, 5) }).Attacker.CriticalChance);
        Assert.Equal(0, Forecast(attacker, Defender, one).Attacker.CriticalChance);
        // From two tiles away it does not count.
        var archer = With(attacker, Bow()) with { Position = new Tile(4, 5) };
        Assert.Equal(0, Forecast(archer, Defender, one, other).Attacker.CriticalChance);
    }

    [Fact]
    public void AttackingTogetherNeverGoesOver100()
    {
        var slayer = With(Attacker, Weapon(effectiveAgainst: Effectiveness.Armor)) with { Character = Named(12) };
        var weak = Defender with { Class = Defender.Class with { Id = 1 } };

        Assert.Equal(100, Forecast(slayer, weak, Friend(11, new Tile(4, 5))).Attacker.CriticalChance);
    }

    [Fact]
    public void AnAssaultIsFoughtFromOneTileAway()
    {
        var guard = Defender with { Position = new Tile(5, 3) };
        var state = State(null, Attacker, guard);

        var forecast = Forecaster().Of(state, 0, 0, 1, isAssault: true);

        Assert.Equal((1, 1, 1), (forecast.Distance, forecast.Attacker.Attacks, forecast.Defender.Attacks));
        Assert.Equal(0, Forecaster().Of(state, 0, 0, 1).Attacker.Attacks);
    }

    [Fact]
    public void AGuardWithABowCannotAnswerAnAssault()
    {
        var guard = With(Defender, Bow()) with { Position = new Tile(5, 3) };

        Assert.Equal(0, Forecaster().Of(State(null, Attacker, guard), 0, 0, 1, isAssault: true).Defender.Attacks);
    }

    [Fact]
    public void OnlyAWeaponAttacks()
    {
        var unit = With(Attacker, TestData.Ring(1));

        var error = Assert.Throws<ArgumentException>(() => Forecast(unit, Defender));

        Assert.Contains("The item in place 0 of unit 0 is not a weapon", error.Message);
        Assert.Throws<ArgumentOutOfRangeException>(() => Forecast(Attacker, Defender, slot: 1));
    }

    private static Stats Personal => TestData.All(1);

    private static (int, bool, int) Attacks(FighterForecast fighter) =>
        (fighter.StrikesPerTurn, fighter.FollowsUp, fighter.Attacks);

    private static BattleUnit Fast(BattleUnit unit) => unit with { PersonalStats = Personal with { Speed = 2 } };

    private static CharacterData Named(int id) => TestData.Character(id);

    private static ItemData Bow() => Weapon(type: WeaponType.Bow, minRange: 2, maxRange: 2);

    private static ItemData Weapon(
        int id = 0,
        WeaponType type = WeaponType.Sword,
        int might = 10,
        int accuracy = 70,
        int minRange = 1,
        int maxRange = 1,
        int statBonus = 0,
        WeaponTrait trait = WeaponTrait.None,
        int additionalInfo = 0,
        params Effectiveness[] effectiveAgainst)
    {
        var item = TestData.Weapon(id, type, statBonusId: statBonus, trait: trait, minRange: minRange, maxRange: maxRange);
        return item with
        {
            Weapon = item.Weapon! with
            {
                Might = might,
                Accuracy = accuracy,
                Weight = 3,
                AdditionalInfo = additionalInfo,
                EffectiveAgainst = effectiveAgainst,
            },
        };
    }

    private static BattleUnit Unit(int id, int army, Tile position, params ItemData[] items) => TestData.Unit(id, items) with
    {
        // Out of the way of the characters that the rules name.
        Character = Named(90 + id),
        Army = army,
        Position = position,
        EquippedSlot = 0,
    };

    private static BattleUnit With(BattleUnit unit, params ItemData[] items) =>
        unit with { Inventory = [.. items.Select(item => new InventoryItem(item, null))] };

    /// <summary>Someone of the player's army who does not fight.</summary>
    private static BattleUnit Friend(int character, Tile position) =>
        Unit(100 + character, 0, position, Sword) with { Character = Named(character) };

    private static BattleForecast Forecast(BattleUnit attacker, BattleUnit defender, params BattleUnit[] others) =>
        Forecaster().Of(State(null, [attacker, defender, .. others]), attacker.Id, 0, defender.Id);

    private static BattleForecast Forecast(BattleUnit attacker, BattleUnit defender, int slot) =>
        Forecaster().Of(State(null, attacker, defender), attacker.Id, slot, defender.Id);

    private static BattleForecast Forecast(BattleUnit attacker, BattleUnit defender, Tile hill) =>
        Forecaster().Of(State(hill, attacker, defender), attacker.Id, 0, defender.Id);

    private static BattleForecaster Forecaster()
    {
        var avoid = new int[TerrainData.TerrainCount];
        avoid[Hill] = HillAvoid;
        return new BattleForecaster(
            TestData.Combat,
            TestData.Terrain with { Avoid = [avoid, new int[TerrainData.TerrainCount]] },
            TestData.HolyBlood,
            [Tome]);
    }

    /// <summary>The player's army is 0, its enemy is 1 and its ally is 2.</summary>
    private static BattleState State(Tile? hill, params BattleUnit[] units)
    {
        const int Side = 12;
        var terrain = Enumerable.Range(0, Side)
            .Select(y => Enumerable.Range(0, Side).Select(x => new Tile(x, y) == hill ? Hill : 0).ToArray())
            .ToArray();
        ArmyData[] armies =
        [
            new(null, null, [Allegiance.Own, Allegiance.Enemy, Allegiance.Allied]),
            new(null, null, [Allegiance.Enemy, Allegiance.Own, Allegiance.Enemy]),
            new(null, null, [Allegiance.Allied, Allegiance.Enemy, Allegiance.Own]),
        ];
        return new BattleState(new BattleMap(terrain), armies, units);
    }
}
