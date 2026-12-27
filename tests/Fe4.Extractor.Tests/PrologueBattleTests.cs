using Fe4.Core;
using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;

namespace Fe4.Extractor.Tests;

/// <summary>Starts the prologue with the real data. The expected values are the ones the original shows in Mesen.</summary>
public sealed class PrologueBattleTests(ExtractedDataFixture fixture) : IClassFixture<ExtractedDataFixture>
{
    private const int Castle = 9;
    private const int CastleGate = 12;
    private const int Village = 18;

    [Theory]
    [InlineData(60, 13, 35, 14, 0, 11, 0, 12, 7, 9, 3)] // Sigurd
    [InlineData(33, 25, 60, 17, 0, 11, 5, 18, null, 16, 5)] // Gandolf, with a Skill Ring
    [InlineData(51, 14, 36, 5, 0, 0, 0, 7, null, 5, 0)] // A level 1 Barbarian
    public void StatsAreTheOriginals(
        int x, int y, int hp, int strength, int magic, int skill, int skillBonus, int speed, int? luck, int defense, int resistance)
    {
        var unit = Start().UnitAt(new Tile(x, y));
        Assert.NotNull(unit);
        var blood = fixture.HolyBlood;

        Assert.Equal((hp, hp), (unit.Hp, UnitStats.MaxHp(unit)));
        Assert.Equal(new StatValue(strength, 0), UnitStats.Strength(unit, blood));
        Assert.Equal(new StatValue(magic, 0), UnitStats.Magic(unit, blood));
        Assert.Equal(new StatValue(skill, skillBonus), UnitStats.Skill(unit, blood));
        Assert.Equal(new StatValue(speed, 0), UnitStats.Speed(unit, blood));
        Assert.Equal(luck, UnitStats.Luck(unit));
        Assert.Equal(new StatValue(defense, 0), UnitStats.Defense(unit, blood));
        Assert.Equal(new StatValue(resistance, 0), UnitStats.Resistance(unit, blood));
    }

    [Fact]
    public void EveryUnitStartsWithItsFirstWeaponEquipped()
    {
        var state = Start();

        Assert.Equal(37, state.Units.Length);
        Assert.All(state.Units, unit => Assert.Equal(0, unit.EquippedSlot));
        // Gandolf's ring is both among his items and what he drops, but he has only one.
        Assert.Equal([45, 121], state.UnitAt(new Tile(33, 25))!.Inventory.Select(carried => carried.Item.Id));
    }

    [Fact]
    public void SigurdHasTheStarInSwords()
    {
        var sigurd = Start().UnitAt(new Tile(60, 13))!;

        Assert.Equal(
            (WeaponRank.Holy, WeaponRank.B),
            (Rank(WeaponType.Sword), Rank(WeaponType.Lance)));

        WeaponRank Rank(WeaponType type) =>
            WeaponRanks.Of(sigurd.Class, sigurd.Character.HolyBlood, type, fixture.HolyBlood);
    }

    [Fact]
    public void CastlesAndVillagesAreOnTheirTerrain()
    {
        var map = Start().Map;

        Assert.Equal(8, fixture.Prologue.Locations.Length);
        Assert.All(fixture.Prologue.Locations, location => Assert.Equal(
            location.Kind == LocationKind.Castle ? Castle : Village,
            map.TerrainAt(new Tile(location.X, location.Y))));
    }

    [Theory]
    [InlineData(60, 13, 142, 46)] // Sigurd
    [InlineData(60, 10, 1, 4)] // Arden, inside the castle
    [InlineData(43, 26, 56, 31)] // A Brigand on a cliff that it could not enter
    [InlineData(42, 22, 88, 72)] // A Hunter with a bow
    [InlineData(36, 18, 70, 67)] // A Barbarian with a Hand axe
    public void RangesHaveAsManyTilesAsTheOriginals(int x, int y, int entered, int attacked)
    {
        var state = Start();
        var range = Range(state, new Tile(x, y));
        var tiles = Enumerable.Range(0, state.Map.Width * state.Map.Height)
            .Select(i => new Tile(i % state.Map.Width, i / state.Map.Width))
            .ToArray();

        Assert.Equal(entered, tiles.Count(tile => range.MovementLeftAt(tile) is not null));
        Assert.Equal(attacked, tiles.Count(range.CanAttack));
    }

    [Fact]
    public void ArdenWalksOutOfTheGate()
    {
        var state = Start();
        var arden = state.UnitAt(new Tile(60, 10))!;
        var gate = new Tile(60, 12);

        Assert.False(Range(state, arden.Position).CanMove);

        var range = Range(state.With(arden with { Position = gate }), gate);

        Assert.Equal((50, 40), (range.MovementLeftAt(gate), range.MovementLeftAt(new Tile(59, 12))));
        Assert.False(range.CanStopAt(new Tile(59, 12)));
    }

    private MovementRange Range(BattleState state, Tile tile) =>
        MovementRange.Of(state, state.UnitAt(tile)!.Id, fixture.Terrain, fixture.HolyBlood);

    [Theory]
    [InlineData(60, 13, 5000)] // Sigurd
    [InlineData(60, 10, 2000)] // Arden
    [InlineData(5, 13, 2000)] // Gerrard, whose gold is his class's
    [InlineData(35, 4, 5000)] // A Thief
    public void UnitsStartWithTheirGold(int x, int y, int gold) =>
        Assert.Equal(gold, Start().UnitAt(new Tile(x, y))!.Gold);

    [Fact]
    public void ThreeUnitsStartGuardingACastle()
    {
        var state = Start();

        Assert.Equal(
            [new Tile(5, 13), new Tile(33, 23), new Tile(60, 10)],
            state.Units.Where(state.IsGuarding).Select(unit => unit.Position).OrderBy(tile => tile.X));
    }

    [Fact]
    public void ArmiesWithAHomeKnowItsGate()
    {
        var state = Start();

        Assert.Equal(
            [new Tile(60, 12), new Tile(5, 15), new Tile(33, 25), null],
            Enumerable.Range(0, 4).Select(state.HomeGateOf));
        Assert.All(
            Enumerable.Range(0, 3).Select(army => state.HomeGateOf(army)!.Value),
            gate => Assert.Equal(CastleGate, state.Map.TerrainAt(gate)));
    }

    /// <summary>Both can be away from where they start. The tiles are those where they fight.</summary>
    [Theory]
    // Sigurd with a Steel Sword, and then with an Iron Lance, against a Barbarian with an Iron Axe.
    [InlineData(60, 13, 52, 14, 0, 51, 14, 51, 14, false, "9 132 75 100 0 24 9 2", "-11 70 -32 0 0 19 5 1")]
    [InlineData(60, 13, 52, 14, 1, 51, 14, 51, 14, false, "0 112 37 100 0 26 9 2", "-11 90 -12 53 0 19 5 1")]
    // Alec with an Iron Sword.
    [InlineData(61, 12, 51, 13, 0, 51, 14, 51, 14, false, "7 118 28 100 0 15 7 2", "-11 70 -32 42 0 19 5 1")]
    // Sigurd against DiMaggio, who leads others.
    [InlineData(60, 13, 35, 26, 0, 34, 26, 34, 26, false, "9 132 45 100 0 24 9 2", "-5 82 -20 37 0 29 11 1")]
    // A Hunter with an Iron Bow against Arden, who cannot answer.
    [InlineData(42, 22, 42, 22, 0, 60, 10, 44, 22, false, "-1 70 -2 65 0 17 5 1", "1 90 5 92 0 19 13 0")]
    // A Barbarian with a Hand Axe against Alec, two tiles away.
    [InlineData(36, 18, 36, 18, 0, 61, 12, 38, 18, false, "-10 56 -20 18 0 18 8 1", "7 118 38 100 0 15 7 0")]
    // Arden assaults the castle that Gerrard guards.
    [InlineData(60, 10, 5, 15, 0, 5, 13, 5, 13, true, "1 110 25 74 0 19 13 1", "-2 98 36 73 0 32 14 1")]
    public void ForecastsAreTheOriginals(
        int startX, int startY, int x, int y, int slot, int otherStartX, int otherStartY, int otherX, int otherY,
        bool isAssault, string expectedAttacker, string expectedDefender)
    {
        var state = Start();
        var attacker = state.UnitAt(new Tile(startX, startY))! with { Position = new Tile(x, y) };
        var defender = state.UnitAt(new Tile(otherStartX, otherStartY))! with { Position = new Tile(otherX, otherY) };
        var forecaster = new BattleForecaster(fixture.Combat, fixture.Terrain, fixture.HolyBlood, fixture.Data.Items);

        var forecast = forecaster.Of(state.With(attacker).With(defender), attacker.Id, slot, defender.Id, isAssault);

        Assert.Equal(expectedAttacker, Values(forecast.Attacker));
        Assert.Equal(expectedDefender, Values(forecast.Defender));

        static string Values(FighterForecast fighter) => string.Join(
            ' ',
            fighter.AttackSpeed,
            fighter.Hit,
            fighter.Avoid,
            fighter.HitChance,
            fighter.CriticalChance,
            fighter.Might,
            fighter.Defense,
            fighter.Attacks);
    }

    /// <summary>With the luck of a console that was just turned on. "A" is who attacks, and "used" how many numbers it took.</summary>
    [Theory]
    // The same fights as above.
    [InlineData(60, 13, 52, 14, 0, 51, 14, 51, 14, false, "A Hit 19; D Missed 0; A Hit 17", 35, 0, 3)]
    [InlineData(60, 13, 52, 14, 1, 51, 14, 51, 14, false, "A Hit 21; D Hit 10; A Hit 15", 25, 0, 3)]
    [InlineData(61, 12, 51, 13, 0, 51, 14, 51, 14, false, "A Hit 10; D Hit 12; A Hit 10", 20, 16, 3)]
    [InlineData(60, 13, 35, 26, 0, 34, 26, 34, 26, false, "A Hit 13; D Hit 20; A Hit 13", 15, 19, 3)]
    [InlineData(42, 22, 42, 22, 0, 60, 10, 44, 22, false, "A Hit 4", 36, 32, 1)]
    [InlineData(36, 18, 36, 18, 0, 61, 12, 38, 18, false, "A Hit 11", 45, 21, 1)]
    [InlineData(60, 10, 5, 15, 0, 5, 13, 5, 13, true, "A Hit 5; D Hit 19", 17, 50, 2)]
    // Gandolf assaults the castle that Midir guards.
    [InlineData(33, 25, 33, 25, 0, 33, 23, 33, 23, true, "A Hit 20", 60, 12, 1)]
    public void FightsAreTheOriginals(
        int startX, int startY, int x, int y, int slot, int otherStartX, int otherStartY, int otherX, int otherY,
        bool isAssault, string strikes, int attackerHp, int defenderHp, int used)
    {
        var state = Start();
        var attacker = state.UnitAt(new Tile(startX, startY))! with { Position = new Tile(x, y) };
        var defender = state.UnitAt(new Tile(otherStartX, otherStartY))! with { Position = new Tile(otherX, otherY) };
        var luck = RandomNumbers.AtPowerOn();
        var runner = new BattleRunner(fixture.Combat, fixture.Terrain, fixture.HolyBlood, fixture.Data.Items, luck);

        var result = runner.Execute(
            state.With(attacker).With(defender).WithPhase(turn: 1, attacker.Army),
            new AttackOrder(attacker.Id, attacker.Position, slot, defender.Id, isAssault));

        Assert.Equal(strikes, string.Join("; ", result.Events.OfType<Struck>().Select(
            strike => $"{(strike.UnitId == attacker.Id ? "A" : "D")} {strike.Result} {strike.HpLost}")));
        Assert.Equal((attackerHp, defenderHp), (HpOf(attacker), HpOf(defender)));
        Assert.Equal(used, luck.State.Position);

        int HpOf(BattleUnit unit) => result.State.Units.FirstOrDefault(other => other.Id == unit.Id)?.Hp ?? 0;
    }

    /// <summary>The same fights, with 95 of experience and the luck of a console that was just turned on.</summary>
    [Theory]
    [InlineData(60, 13, 52, 14, 0, 51, 14, 51, 14, false, 6, 17, "36 4 0 4 5 2 0 7")]
    [InlineData(61, 12, 51, 13, 0, 51, 14, 51, 14, false, 3, 4, "33 2 0 3 4 1 0 4")]
    [InlineData(60, 13, 35, 26, 0, 34, 26, 34, 26, false, 6, 10, "36 4 0 4 5 2 0 7")]
    [InlineData(60, 10, 5, 15, 0, 5, 13, 5, 13, true, 4, 22, "37 5 0 0 1 3 0 3")]
    public void LevelsAreTheOriginals(
        int startX, int startY, int x, int y, int slot, int otherStartX, int otherStartY, int otherX, int otherY,
        bool isAssault, int level, int experience, string stats)
    {
        var state = Start();
        var unit = state.UnitAt(new Tile(startX, startY))! with { Position = new Tile(x, y), Experience = 95 };
        var target = state.UnitAt(new Tile(otherStartX, otherStartY))! with { Position = new Tile(otherX, otherY) };
        var runner = new BattleRunner(
            fixture.Combat, fixture.Terrain, fixture.HolyBlood, fixture.Data.Items, RandomNumbers.AtPowerOn());

        var after = runner.Execute(
            state.With(unit).With(target).WithPhase(turn: 1, unit.Army),
            new AttackOrder(unit.Id, unit.Position, slot, target.Id, isAssault)).State.Unit(unit.Id);

        Assert.Equal((level, experience), (after.Level, after.Experience));
        var own = after.PersonalStats!;
        Assert.Equal(stats, string.Join(
            ' ', own.Hp, own.Strength, own.Magic, own.Skill, own.Speed, own.Defense, own.Resistance, own.Luck));
    }

    private BattleState Start()
    {
        var map = BattleMap.From(fixture.Maps.Extract(chapter: 0).Data);
        return new BattleSetup(fixture.Data, fixture.HolyBlood).Start(fixture.Prologue, map);
    }
}
