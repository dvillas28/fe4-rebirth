using Fe4.Core;
using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;
using Fe4.Core.Rules.Ai;

namespace Fe4.Extractor.Tests;

/// <summary>What the danger zone says of the prologue, against what its enemies do.</summary>
public sealed class PrologueDangerTests(ExtractedDataFixture fixture) : IClassFixture<ExtractedDataFixture>
{
    private const int Enemies = 1;

    /// <summary>The player's units stand in many places of the map, among the enemies, and the enemies have one phase in each.</summary>
    [Fact]
    public void EnemiesOnlyAttackInTheZone()
    {
        var begun = fixture.PrologueRunner(RandomNumbers.AtPowerOn()).Begin(fixture.PrologueStart).State;
        var attacks = 0;
        for (var y = 4; y < 30; y += 6)
        {
            for (var x = 6; x < 60; x += 7)
            {
                if (Among(begun, x, y) is not { } state)
                {
                    continue;
                }

                var zone = DangerZone.Of(state, fixture.Terrain, fixture.HolyBlood);
                var luck = RandomNumbers.AtPowerOn();
                var runner = fixture.PrologueRunner(luck);
                var ai = new ArmyAi(fixture.ProloguePlans, fixture.Combat, fixture.Terrain, fixture.HolyBlood, luck);
                state = runner.Execute(state, new EndPhaseOrder()).State;
                while (state.ActiveArmy == Enemies && state.Outcome == BattleOutcome.Undecided && ai.NextUnit(state) is not null)
                {
                    if (ai.Decide(state) is not { } order)
                    {
                        continue;
                    }

                    if (order is AttackOrder attack && state.Unit(attack.TargetId) is { Army: ChapterData.PlayerArmy } target)
                    {
                        attacks++;
                        Assert.True(
                            zone.Contains(target.Position),
                            $"With the player at ({x}, {y}), {attack.UnitId} hits ({target.Position.X}, {target.Position.Y}).");
                    }

                    state = runner.Execute(state, order).State;
                }
            }
        }

        Assert.True(attacks > 40, $"{attacks} attacks");
    }

    /// <summary>
    /// What each order and event did, seen one by one, ends with every unit where it is and with the same zone. The player does
    /// nothing, so the enemies raid, fight, take castles and win.
    /// </summary>
    [Fact]
    public void WhatIsSeenEndsAsTheBattle()
    {
        var luck = RandomNumbers.AtPowerOn();
        var runner = fixture.PrologueRunner(luck);
        var ai = new ArmyAi(fixture.ProloguePlans, fixture.Combat, fixture.Terrain, fixture.HolyBlood, luck);
        var state = fixture.PrologueStart;
        var seen = new HashSet<Type>();
        Follow(runner.Begin(state));
        while (state.Turn <= 40 && state.Outcome == BattleOutcome.Undecided)
        {
            var order = state.ActiveArmy != ChapterData.PlayerArmy && ai.NextUnit(state) is not null
                ? ai.Decide(state)
                : new EndPhaseOrder();
            if (order is not null)
            {
                Follow(runner.Execute(state, order));
            }
        }

        Assert.Equal(BattleOutcome.Lost, state.Outcome);
        Assert.Superset(
            new HashSet<Type> { typeof(UnitMoved), typeof(UnitDefeated), typeof(UnitArrived), typeof(UnitLeft), typeof(MapChanged), typeof(CastleTaken) },
            seen);

        void Follow(OrderResult result)
        {
            seen.UnionWith(result.Events.Select(happened => happened.GetType()));
            var shown = result.Events.Aggregate(state, BattleOnMap.After);
            state = result.State;
            Assert.Equal(Places(state), Places(shown));
            Assert.Equal(state.CastleOwners.OrderBy(pair => pair.Key), shown.CastleOwners.OrderBy(pair => pair.Key));
            Assert.True(
                DangerZone.Of(state, fixture.Terrain, fixture.HolyBlood).SetEquals(DangerZone.Of(shown, fixture.Terrain, fixture.HolyBlood)),
                $"The zone is another one in turn {state.Turn}.");
        }

        static IEnumerable<(int, Tile, int?, UnitStatus)> Places(BattleState state) =>
            state.AllUnits.Select(unit => (unit.Id, unit.Position, unit.InsideCastle, unit.Status));
    }

    [Fact]
    public void EveryArmyOfTheEnemyCountsAndNoOther()
    {
        var state = fixture.PrologueRunner(RandomNumbers.AtPowerOn()).Begin(fixture.PrologueStart).State;
        var zone = DangerZone.Of(state, fixture.Terrain, fixture.HolyBlood);

        var foes = state.Units.Where(unit => unit.Army == Enemies).ToArray();
        Assert.True(foes.Length > 30);
        Assert.True(zone.SetEquals(foes.SelectMany(foe => DangerZone.Of(state, foe.Id, fixture.Terrain, fixture.HolyBlood))));
        Assert.Empty(DangerZone.Of(
            state.WithUnits(state.Units.Where(unit => unit.Army != Enemies)), fixture.Terrain, fixture.HolyBlood));
    }

    /// <summary>Returns the battle with the player's units around a tile, but for who guards the castle. Null if they do not fit.</summary>
    private BattleState? Among(BattleState state, int x, int y)
    {
        var units = state.Units.Where(unit => unit.Army == ChapterData.PlayerArmy && !state.IsGuarding(unit)).ToArray();
        var tiles =
            (from offsetY in Enumerable.Range(-1, 3)
             from offsetX in Enumerable.Range(-1, 3)
             let tile = new Tile(x + offsetX, y + offsetY)
             where state.UnitAt(tile) is null
                 && units.All(unit => fixture.Terrain.MoveCostOf(state.Map.TerrainAt(tile), unit.Class.MovementType) is not null)
             select tile).ToArray();
        return tiles.Length < units.Length
            ? null
            : units.Zip(tiles).Aggregate(state, (before, pair) => before.With(pair.First with { Position = pair.Second }));
    }
}
