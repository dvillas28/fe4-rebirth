using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Rules;

/// <summary>Carries out the orders of a battle. The same orders, from the same state and luck, always end the same.</summary>
public sealed class BattleRunner(TerrainData terrain, HolyBloodData holyBlood, IRandomNumbers random)
{
    private const int LastTurn = 999;

    /// <summary>Starts the first turn, with the player's phase.</summary>
    public OrderResult Begin(BattleState state)
    {
        if (state.Turn != 0)
        {
            throw new InvalidOperationException($"The battle has already begun: it is turn {state.Turn}.");
        }

        var events = new List<BattleEvent>();
        return new OrderResult(BeginTurn(state, events), [.. events]);
    }

    /// <summary>Returns what an order leads to, or throws <see cref="InvalidOrderException"/> and changes nothing.</summary>
    public OrderResult Execute(BattleState state, Order order)
    {
        Require(state.Turn > 0, $"The battle has not begun. Call {nameof(Begin)} first.");
        var events = new List<BattleEvent>();
        var after = order switch
        {
            WaitOrder wait => Wait(state, wait, events),
            EndPhaseOrder => EndPhase(state, events),
            _ => throw new NotSupportedException($"There are no rules for {order.GetType().Name}."),
        };
        return new OrderResult(after, [.. events]);
    }

    private BattleState Wait(BattleState state, WaitOrder order, List<BattleEvent> events)
    {
        var (x, y) = (order.Destination.X, order.Destination.Y);
        var unit = state.Units.FirstOrDefault(unit => unit.Id == order.UnitId);
        Require(unit is not null, $"There is no unit {order.UnitId} in the battle.");
        Require(
            unit!.Army == state.ActiveArmy,
            $"Unit {unit.Id} belongs to army {unit.Army}, but it is the phase of army {state.ActiveArmy}.");
        Require(!unit.HasActed, $"Unit {unit.Id} has already acted in this phase.");
        Require(unit.Status != UnitStatus.Sleep, $"Unit {unit.Id} is asleep.");

        var range = MovementRange.Of(state, unit.Id, terrain, holyBlood);
        Require(range.CanStopAt(order.Destination), $"Unit {unit.Id} cannot stop at ({x}, {y}).");
        // The original offers the player to go in or guard instead, and sends the others in.
        Require(
            order.Destination != state.HomeGateOf(unit.Army),
            $"Unit {unit.Id} cannot wait at ({x}, {y}), the gate of its army's home castle.");

        if (order.Destination != unit.Position)
        {
            events.Add(new UnitMoved(unit.Id, range.PathTo(order.Destination)));
        }

        events.Add(new ActionEnded(unit.Id));
        return state.With(unit with { Position = order.Destination, HasActed = true });
    }

    private BattleState EndPhase(BattleState state, List<BattleEvent> events)
    {
        var rested = state.WithUnits(
            [.. state.Units.Select(unit => unit.Army == state.ActiveArmy ? unit with { HasActed = false } : unit)]);
        var next = state.ActiveArmy + 1;
        return next < state.Armies.Length
            ? BeginPhase(rested.WithPhase(state.Turn, next), events)
            : BeginTurn(rested, events);
    }

    private BattleState BeginTurn(BattleState state, List<BattleEvent> events)
    {
        var turn = Math.Min(state.Turn + 1, LastTurn);
        events.Add(new TurnStarted(turn));
        return BeginPhase(TurnStart.BeginTurn(state.WithPhase(turn, ChapterData.PlayerArmy), events), events);
    }

    private BattleState BeginPhase(BattleState state, List<BattleEvent> events)
    {
        var army = state.ActiveArmy;
        var isAnnounced = army == ChapterData.PlayerArmy
            || (state.Armies[army].JapaneseName is not null && state.Units.Any(unit => unit.Army == army));
        events.Add(new PhaseStarted(army, isAnnounced));
        return TurnStart.BeginPhase(state, random, events);
    }

    private static void Require(bool condition, string problem)
    {
        if (!condition)
        {
            throw new InvalidOrderException(problem);
        }
    }
}
