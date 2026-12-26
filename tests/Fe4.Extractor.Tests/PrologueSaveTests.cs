using Fe4.Core;
using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;
using Fe4.Core.Rules.Ai;
using Fe4.Core.Saves;

namespace Fe4.Extractor.Tests;

/// <summary>Plays the prologue twice, until it ends or for 40 turns, with the same decisions: without stopping, and loading it in each turn.</summary>
public sealed class PrologueSaveTests(ExtractedDataFixture fixture) : IClassFixture<ExtractedDataFixture>
{
    private const int Turns = 40;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LoadingGoesOnAsIfTheGameHadNotStopped(bool playerFights)
    {
        var straight = Play(playerFights, reloads: false);
        var reloaded = Play(playerFights, reloads: true);

        Assert.Equal(straight, reloaded);
        Assert.True(straight.Count(line => line.StartsWith("Turn", StringComparison.Ordinal)) > 8, "The game ended too soon to test it.");
    }

    /// <summary>Returns every order, with what each one leaves, and the luck in each turn.</summary>
    private List<string> Play(bool playerFights, bool reloads)
    {
        var folder = Directory.CreateTempSubdirectory("fe4-saves-");
        try
        {
            var path = Path.Combine(folder.FullName, "slot-1.json");
            var (chapter, plans) = (fixture.Prologue, fixture.ProloguePlans);
            var map = fixture.Maps.Extract(chapter: 0).Data;
            var luck = RandomNumbers.AtPowerOn();
            var runner = fixture.PrologueRunner(luck);
            var ai = new ArmyAi(plans, fixture.Combat, fixture.Terrain, fixture.HolyBlood, luck);
            var state = runner.Begin(fixture.PrologueStart).State;
            List<string> log = [];
            while (state.Turn <= Turns && state.Outcome == BattleOutcome.Undecided)
            {
                if (state.CanSave)
                {
                    log.Add($"Turn {state.Turn}, luck {luck.State.Position}: {string.Join(' ', luck.State.Table)}");
                    if (reloads)
                    {
                        SaveFile.Write(path, SavedGame.Of("prologue", state, luck.State, ai.Memory));
                        var resumed = SaveFile.Read(path).Resume(fixture.Data, chapter, map);
                        state = resumed.State;
                        luck = new RandomNumbers(resumed.Luck);
                        runner = fixture.PrologueRunner(luck);
                        ai = new ArmyAi(plans, fixture.Combat, fixture.Terrain, fixture.HolyBlood, luck, resumed.Ai);
                    }
                }

                Order? order = state.ActiveArmy == ChapterData.PlayerArmy
                    ? playerFights ? PlayerOrder(state) : new EndPhaseOrder()
                    : ai.NextUnit(state) is null ? new EndPhaseOrder() : ai.Decide(state);
                if (order is not null)
                {
                    state = runner.Execute(state, order).State;
                    log.Add($"{order} {string.Join(' ', state.AllUnits.Select(Describe))}");
                }
            }

            log.Add($"{state.Outcome}");
            return log;
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    /// <summary>Attacks with the first who can, and brings the rest closer to the nearest enemy.</summary>
    private Order PlayerOrder(BattleState state)
    {
        if (state.Units.FirstOrDefault(unit => unit.MustLeaveGate) is { } stopped)
        {
            return new EnterCastleOrder(stopped.Id, stopped.Position);
        }

        if (state.Units.FirstOrDefault(unit => unit.CantoMovement is not null) is { } moving)
        {
            return new WaitOrder(moving.Id, moving.Position);
        }

        var forecaster = new BattleForecaster(fixture.Combat, fixture.Terrain, fixture.HolyBlood, fixture.Data.Items);
        foreach (var unit in state.Units.Where(unit => UnitChoices.CanAct(state, unit)))
        {
            var choices = new UnitChoices(state, unit.Id, fixture.Terrain, fixture.HolyBlood, forecaster, goesOut: false);
            var foes = state.Units.Where(other => state.RelationBetween(unit, other) == Allegiance.Enemy)
                .OrderBy(other => other.Position.DistanceTo(unit.Position))
                .ThenBy(other => other.Id)
                .ToList();
            if (foes.SelectMany(foe => choices.AttacksOn(foe.Id)).FirstOrDefault() is { } attack)
            {
                return new AttackOrder(unit.Id, attack.Destination, attack.Slot, attack.TargetId, attack.IsAssault);
            }

            var tiles = from y in Enumerable.Range(0, state.Map.Height)
                        from x in Enumerable.Range(0, state.Map.Width)
                        let tile = new Tile(x, y)
                        where choices.CanWaitAt(tile)
                        orderby foes.Count == 0 ? 0 : tile.DistanceTo(foes[0].Position)
                        select tile;
            return new WaitOrder(unit.Id, tiles.First());
        }

        return new EndPhaseOrder();
    }

    private static string Describe(BattleUnit unit) =>
        $"{unit.Id}:{unit.Hp}hp@{unit.Position.X},{unit.Position.Y}/{unit.Level}.{unit.Experience}/{unit.Gold}g/"
        + string.Join('+', unit.Inventory.Select(item => $"{item.Item.Id}x{item.UsesLeft}k{item.Kills}"));
}
