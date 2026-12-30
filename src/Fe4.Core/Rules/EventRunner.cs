using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Rules;

/// <summary>
/// Runs the events of a chapter when what they wait for happens. It changes the battle at once, and leaves in order what the
/// game has to show.
/// </summary>
/// <param name="chapter">The one the events are for.</param>
/// <param name="items">Every item, because some events give them.</param>
public sealed class EventRunner(
    ChapterEvents script,
    ChapterData chapter,
    BattleSetup setup,
    TerrainData terrain,
    HolyBloodData holyBlood,
    IReadOnlyList<ItemData> items)
{
    private const int GoldPerCastle = 1000;

    // The fountain, from which the map comes back.
    private static readonly Backdrop Courtyard = new(Picture: 0, Exit: 3, Fade: 2);

    /// <summary>The original does not pay for this many.</summary>
    private const int UnpaidCastles = 2;

    private readonly ChapterEvents _script = script;
    private readonly UnitPlacement[] _group = [.. chapter.ArrivingUnits.Select(unit => unit with { Formation = BattleSetup.GroupSlot(unit) })];
    private readonly BattleSetup _setup = setup;
    private readonly TerrainData _terrain = terrain;
    private readonly HolyBloodData _holyBlood = holyBlood;
    private readonly IReadOnlyList<ItemData> _items = items;

    /// <summary>Returns the battle after what goes before the first turn.</summary>
    internal BattleState Open(BattleState state, ICollection<BattleEvent> events) =>
        Run(state, actorId: null, _script.Opening, events);

    /// <summary>Returns the battle after the events that something sets off.</summary>
    public BattleState Tell(BattleState state, Occurrence happened, ICollection<BattleEvent> events)
    {
        var isDone = false;
        var before = events.Count;
        foreach (var rule in _script.Rules)
        {
            // The original leaves the rest of the actions out after the first one that fits, but not the rest of the phases.
            if ((rule.When is { } when && (isDone || !when.Covers(happened)))
                || (rule.Once is { } done && state.PastEvents.Contains(done))
                || rule.If.Any(check => state.PastEvents.Contains(check.Event) != check.Happened))
            {
                continue;
            }

            isDone = isDone || rule.When is not (null or PhaseBegan);
            state = rule.Once is { } once ? state.WithPastEvent(once) : state;
            state = Run(state, happened.Actor(), rule.Then, events);
        }

        // The original only leaves it for another time if an event has something to show.
        return happened is HomeCastleEntered { CharacterId: { } arriving } && events.Count == before
            ? MeetAtHome(state, arriving, events)
            : state;
    }

    /// <summary>Lets who has just gone into its castle talk with who it loves, if it is inside. Each couple does it once.</summary>
    private BattleState MeetAtHome(BattleState state, int arrivingId, ICollection<BattleEvent> events)
    {
        var loverId = state.AllUnits.FirstOrDefault(unit => unit.Character.Id == arrivingId)?.LoverId;
        if (loverId is not { } waitingId
            || !state.UnitsInside.Any(unit => unit.Character.Id == waitingId
                && unit.Army == ChapterData.PlayerArmy
                && unit.InsideCastle == state.Armies[ChapterData.PlayerArmy].HomeCastle))
        {
            return state;
        }

        var (arriving, waiting) = (LinesOf(arrivingId), LinesOf(waitingId));
        var meeting = arriving.Event ?? waiting.Event;
        if (meeting is { } done && state.LastingEvents.Contains(done))
        {
            return state;
        }

        return Run(
            state,
            arrivingId,
            [
                .. meeting is { } number ? [new RememberForever(number)] : Array.Empty<EventStep>(),
                new SpeakAtHome(arrivingId, arriving.Greeting, waitingId, waiting.Reply, Courtyard),
            ],
            events);

        HomeLines LinesOf(int characterId) => _script.HomeLines.FirstOrDefault(lines => lines.CharacterId == characterId)
            ?? throw new InvalidOperationException(
                $"Character {characterId} has nothing to say at home to who it loves. Run the extractor again, as the README says.");
    }

    /// <summary>Whether two units are near enough to talk: side by side, or one at the gate of the castle that the other guards.</summary>
    public static bool CanHear(BattleState state, BattleUnit unit, BattleUnit target) =>
        unit.Position.DistanceTo(target.Position) == 1 || state.IsAcrossGate(unit, target) || state.IsAcrossGate(target, unit);

    /// <summary>Whether a unit has something to say to another, wherever they are.</summary>
    public bool CanTalk(BattleState state, BattleUnit unit, BattleUnit target) =>
        WantsToTalk(unit, target)
        || _script.Talks.Any(talk => talk.CharacterId == unit.Character.Id
            && talk.TargetId == target.Character.Id
            && !state.PastEvents.Contains(talk.Event));

    /// <summary>Whether a unit wants to talk to another by itself, and not because of <see cref="ChapterEvents.Talks"/>.</summary>
    internal static bool WantsToTalk(BattleUnit unit, BattleUnit target) =>
        target.Army == ChapterData.PlayerArmy && unit.TalkTargetId == target.Character.Id;

    /// <summary>Runs an event. The game knows where it starts and ends, unless there is nothing to see.</summary>
    private BattleState Run(BattleState state, int? actorId, EventStep[] steps, ICollection<BattleEvent> events)
    {
        var shown = new List<BattleEvent>();
        state = new Script(this, actorId, shown).Follow(state, steps);
        if (shown.Count == 0)
        {
            return state;
        }

        events.Add(new ChapterEventStarted());
        foreach (var happened in shown)
        {
            events.Add(happened);
        }

        events.Add(new ChapterEventEnded());
        return state;
    }

    /// <summary>What an event remembers while it goes on.</summary>
    /// <param name="actorId">The character that set it off, if any.</param>
    private sealed class Script(EventRunner runner, int? actorId, ICollection<BattleEvent> events)
    {
        // Those of a group get their numbers in its order, although they arrive in another.
        private int? _firstOfGroup;

        public BattleState Follow(BattleState state, IEnumerable<EventStep> steps) => steps.Aggregate(state, Do);

        private BattleState Do(BattleState state, EventStep step)
        {
            switch (step)
            {
                case StageFight fight:
                    events.Add(new SceneShown(fight));
                    // For the original someone falls here too. The scene already has the words that go with it.
                    var others = new List<BattleEvent>();
                    state = runner.Tell(state, new CharacterFell(fight.TargetId, fight.AttackerId), others);
                    foreach (var other in others.Where(other => other is not (SceneShown or ChapterEventStarted or ChapterEventEnded)))
                    {
                        events.Add(other);
                    }

                    return state;
                case StageStep stage:
                    events.Add(new SceneShown(stage));
                    return state;
                case Remember remember:
                    return state.WithPastEvent(remember.Event);
                case Forget forget:
                    return state.WithoutPastEvent(forget.Event);
                case RememberForever remember:
                    return state.WithLastingEvent(remember.Event);
                case IfHappened check:
                    return Follow(state, state.PastEvents.Contains(check.Event) ? check.Then : check.Otherwise);
                case ChangeMap:
                    return ChangeTheMap(state);
                case Arrive arrive:
                    var placement = new UnitPlacement(
                        arrive.CharacterId, arrive.X, arrive.Y, arrive.Army, arrive.IsLeader, arrive.Ai, Formation: null);
                    return BringIn(
                        state,
                        state.NextUnitId,
                        placement,
                        new ArrivalWalk(arrive.FromX, arrive.FromY, arrive.Speed, arrive.Color));
                case ArriveFromGroup arrive:
                    return BringIn(state, FirstOfGroup(state) + arrive.Unit, runner._group[arrive.Unit], arrive.Walk);
                case ArriveRestOfGroup:
                    return BringRestOfGroup(state);
                case Leave leave:
                    return Find(state, leave.CharacterId) is { } gone ? Places.Remove(state, gone, events) : state;
                case GiveCastle give:
                    return Places.Take(state, CastleOf(state, give.Castle), give.Army, takenBy: null, events);
                case GuardCastle guard:
                    return PlaceGuard(state, guard);
                case GiveItem give:
                    return Give(state, give);
                case WantToTalk want:
                    return Find(state, want.CharacterId) is { } talker
                        ? state.With(talker with { TalkTargetId = want.TargetId })
                        : state;
                case PayForCastles:
                    return Pay(state);
                case EndChapter:
                    return state.WithOutcome(BattleOutcome.Won);
                default:
                    throw new NotSupportedException($"There are no rules for {step.GetType().Name}, which an event of the chapter has.");
            }
        }

        private BattleState ChangeTheMap(BattleState state)
        {
            foreach (var rule in runner._script.MapChanges.Where(rule => state.PastEvents.Contains(rule.Event)))
            {
                events.Add(new MapChanged(rule.Change));
                state = state.WithTiles(rule.Change);
            }

            return state;
        }

        private int FirstOfGroup(BattleState state) => _firstOfGroup ??= state.NextUnitId;

        private BattleState BringRestOfGroup(BattleState state)
        {
            var first = FirstOfGroup(state);
            for (var i = 0; i < runner._group.Length; i++)
            {
                if (state.AllUnits.All(unit => unit.Id != first + i))
                {
                    state = BringIn(state, first + i, runner._group[i], walk: null);
                }
            }

            return state;
        }

        private BattleState BringIn(BattleState state, int id, UnitPlacement placement, ArrivalWalk? walk)
        {
            var unit = runner._setup.Create(id, placement);
            if (walk is not null)
            {
                // In the original, who just appears does not look for another tile, and two units can share one. A battle does
                // not allow it, so then it fails.
                unit = unit with { Position = ArrivalTile.Nearest(state, unit, runner._terrain) };
            }

            var lover = unit.Army == ChapterData.PlayerArmy && unit.Character.DestinedLoverId is { } loverId
                ? Find(state, loverId)
                : null;
            if (lover is { Army: ChapterData.PlayerArmy })
            {
                unit = unit with { LoverId = lover.Character.Id };
                state = state.With(lover with { LoverId = unit.Character.Id });
            }

            events.Add(new UnitArrived(unit, walk));
            return state.WithArrival(unit);
        }

        private BattleState PlaceGuard(BattleState state, GuardCastle guard)
        {
            if (Find(state, guard.CharacterId) is not { } unit)
            {
                return state;
            }

            var castle = CastleOf(state, guard.Castle);
            var tile = new Tile(castle.X, castle.Y);
            events.Add(unit.InsideCastle is null ? new UnitPlaced(unit.Id, tile) : new WentOutOfCastle(unit.Id, tile));
            return state.With(unit with { Position = tile, InsideCastle = null, HasActed = true });
        }

        private BattleState Give(BattleState state, GiveItem give)
        {
            if ((give.CharacterId ?? actorId) is not { } id || Find(state, id) is not { } unit)
            {
                return state;
            }

            var item = runner._items.FirstOrDefault(item => item.Id == give.ItemId)
                ?? throw new InvalidOperationException(
                    $"There is no item {give.ItemId}, which an event gives. Run the extractor again, as the README says.");
            events.Add(new ItemObtained(unit.Id, item));
            return state.With(Equipment.Receive(unit, item, give.Number, runner._holyBlood));
        }

        private static BattleState Pay(BattleState state)
        {
            var castles = state.CastleOwners.Values.Count(
                owner => state.Armies[ChapterData.PlayerArmy].Relations[owner] is Allegiance.Own or Allegiance.Allied);
            var gold = Math.Max(0, castles - UnpaidCastles) * GoldPerCastle;
            return state.WithAllUnits(state.AllUnits.Select(unit => unit.Army == ChapterData.PlayerArmy
                ? unit with { Gold = Math.Min(unit.Gold + gold, TurnStart.MostGold) }
                : unit));
        }

        private static BattleUnit? Find(BattleState state, int characterId) =>
            state.AllUnits.FirstOrDefault(unit => unit.Character.Id == characterId);

        private static LocationData CastleOf(BattleState state, int id) => state.Locations.FirstOrDefault(place => place.Id == id)
            ?? throw new InvalidOperationException($"An event refers to location {id}, which is not in the battle.");
    }
}
