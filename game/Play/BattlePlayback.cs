using System.Text.RegularExpressions;
using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;
using Fe4.Game.Map;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Play;

/// <summary>Shows on the map what happened in a battle, one event after another.</summary>
public partial class BattlePlayback : Node
{
    // In pixels of the map per second. The original moves 3 or 1 in each of its 60 frames.
    private const double WalkSpeed = 3 * 60;
    private const double SlowWalkSpeed = 60;
    private const int SpeedToWalkFast = 5;

    private const double MessageTime = 0.9;
    // The original's, for what an event or a village gives, and what a button takes off, once.
    private const double GiftTime = 148.0 / 60;
    private const double VillageGoldTime = 181.0 / 60;
    private const double CastleTakenTime = 366.0 / 60;
    private const double HurriedNoticeTime = 60.0 / 60;
    // The original's, for what a fight leaves: from the sound until the window closes, before the sound if the music was not low
    // yet, and until what comes next.
    private const double FightGainTime = 118.0 / 60;
    private const double FightLossTime = 134.0 / 60;
    private const double LowerMusicTime = 16.0 / 60;
    private const double AfterFightNoticeTime = 8.0 / 60;
    private const double EndTime = 2;
    private const double StrikeTime = 0.55;
    private const double HealedTime = 0.35;
    private const double FadeTime = 0.35;

    // From a fighter to the window with its HP.
    private const int HpDistance = 12;

    // How long the original takes, in 60 frames per second: until the experience begins to go up, for each of its points and
    // until its window closes, between ticks of the HP, from the jingle of a new level to its first stat, and for each stat.
    private const double ExperienceStartTime = 32.0 / 60;
    private const double ExperiencePointTime = 1.0 / 60;
    private const double ExperienceEndTime = 50.0 / 60;
    private const int FramesPerTick = 7;
    private const double HealTickTime = FramesPerTick / 60.0;
    private const double FirstGainTime = 107.0 / 60;
    private const double GainTime = 40.0 / 60;

    // From the sound of a strike to the first point that it takes off, in the original.
    private const int FramesUntilDrain = 2;

    // How long the HP left are seen when the player hurries a strike before they are all gone. What follows may close their window.
    private const double HurriedDrainTime = 6.0 / 60;

    private static readonly Color Healed = new(0.48f, 0.88f, 0.54f);

    private MapScreen _map = null!;
    private Dictionary<int, HpWindow> _hpWindows = [];
    // Those in the fight, or who heals and whom.
    private HashSet<int> _involved = [];
    private BattleSession _session = null!;
    private bool _isHurried;
    // Hurrying a notice does not cut its sound.
    private bool _isInNotice;
    // Nothing hurries what is shown. See LetRead and FadeAway.
    private bool _isSteady;
    // As in the original, the music goes down once for all that a fight leaves.
    private bool _isMusicLowered;
    private BattleForecast? _fight;
    // Whose gains and losses the last fight tells: who began it, unless an enemy attacked the player's side.
    private int? _teller;
    // Whose phase it is, as shown.
    private int _army;

    private GameAudio? Audio => Scene.IsSkipping ? null : this.Audio();

    private int _turn;

    // From the beginning, so that it goes away with this even if the map fails to open.
    public BattlePlayback() => AddChild(Scene);

    public ScenePlayer Scene { get; } = new();

    // An event that the player skips does not wait for anything.
    private bool IsCut => _isHurried || Scene.IsSkipping;

    /// <param name="dataFolder">Where the extractor left its files.</param>
    public void Start(MapScreen map, BattleSession session, GameSettings settings, string dataFolder)
    {
        (_map, _session, _army) = (map, session, session.State.ActiveArmy);
        Scene.Start(map, session, settings, dataFolder);
    }

    /// <summary>Goes on with the conversation. If there is none, it cuts short what is shown, or closes what waits for the player.</summary>
    public void Hurry()
    {
        _isHurried = !Scene.Accept();
        // An event goes on at its own pace, and so do its sounds.
        if (_isHurried && !Scene.IsInEvent && !_isInNotice)
        {
            Audio?.StopEffects();
        }
    }

    /// <summary>Whether what is shown is a notice that the original hurries, with A, B, X, Y or Start.</summary>
    public bool IsInHurriableNotice { get; private set; }

    /// <summary>Whether hurrying what is shown changes something. A notice of a fight or a unit that goes away cannot be hurried, and
    /// the other notices only once.</summary>
    public bool CanHurry => !_isSteady && (!_isInNotice || (IsInHurriableNotice && !_isHurried));

    /// <summary>
    /// Tells how the battle is now on the map, each time that it changes there. Null while something else is shown: an event of the
    /// chapter, or how the battle ended.
    /// </summary>
    public event Action<BattleState?>? Seen;

    /// <summary>Whether a window stays until the player closes it.</summary>
    public bool IsWaitingForPlayer { get; private set; }

    /// <param name="before">The battle before the events, with the units where the map has them.</param>
    /// <param name="after">The battle once they all happened.</param>
    public async Task Show(IReadOnlyList<BattleEvent> events, BattleState before, BattleState after)
    {
        var units = before.AllUnits.ToDictionary(unit => unit.Id);
        // The scenes need the tiles as they are seen.
        var shown = before;
        var seen = before;
        CastleTaken? withOldBanner = null;
        CastleTaken? withoutMessage = null;
        // As in the original, what an event gives and the gold of a village are told once the event is over, the items first.
        List<ItemObtained> given = [];
        VillageClosed? unpaid = null;
        // As in the original, what a fight leaves is told at its end, after the experience, and in this order.
        List<(int Place, string Text, bool IsGain)> leftovers = [];
        // By thief: all that each one takes in the fight is told at once.
        Dictionary<int, (string Name, int Amount)> stolenGold = [];
        var isLeaving = false;
        _isMusicLowered = false;
        for (var i = 0; i < events.Count; i++)
        {
            var happened = events[i];
            if (happened is not UnitLeft)
            {
                isLeaving = false;
                ChangeBanner();
            }

            // Whoever walks, arrives or goes away takes a while to be seen in its new place.
            if (happened is not (UnitMoved or UnitArrived or UnitLeft or UnitDefeated) && !IsOnlyPassing(i))
            {
                See(happened);
            }

            switch (happened)
            {
                case ChapterEventStarted:
                    var steps = events.Skip(i).TakeWhile(other => other is not ChapterEventEnded).OfType<SceneShown>();
                    if (before.Turn == 0 && _turn == 0)
                    {
                        Audio?.Theme("chapter-intro");
                    }

                    if (HasWon())
                    {
                        Audio?.Victory(isInEvent: true);
                    }

                    Scene.Begin([.. steps.Select(other => other.Step)], shown, units);
                    Seen?.Invoke(null);
                    break;
                case ChapterEventEnded:
                    await Scene.End();
                    Seen?.Invoke(seen);
                    foreach (var gift in given)
                    {
                        Audio?.Jingle("obtained");
                        await ShowNotice(TextOf(gift), GiftTime);
                    }

                    given.Clear();
                    if (unpaid is not null)
                    {
                        await ShowGold(unpaid);
                        unpaid = null;
                    }

                    if (withoutMessage is not null && events.ElementAtOrDefault(i + 1) is not ChapterEventStarted)
                    {
                        await ShowCastleTaken(withoutMessage);
                        withoutMessage = null;
                    }

                    break;
                case SceneShown { Step: StageFight fight }:
                    await ShowStagedFight(fight, units);
                    break;
                case SceneShown scene:
                    await Scene.Show(scene.Step);
                    break;
                case TurnStarted turn:
                    // The phase that follows gives time to read it.
                    _turn = turn.Turn;
                    break;
                case PhaseStarted phase:
                    await ShowPhase(phase, after);
                    break;
                case UnitMoved moved:
                    await Walk(units[moved.UnitId], moved.Path);
                    See(moved);
                    break;
                case FightStarted fight:
                    (_fight, _teller, _isMusicLowered) = (fight.Forecast, TellerOf(fight.Forecast), false);
                    await StartFight(fight.Forecast, units);
                    break;
                case SkillActivated skill:
                    Audio?.Play("skill");
                    await ShowOver(skill.UnitId, Spaced(skill.Skill), Colors.White);
                    break;
                case Struck struck:
                    await ShowStrike(struck, units);
                    break;
                case StaffUsed staff:
                    _isMusicLowered = false;
                    Audio?.Play("heal");
                    await StartHealing(staff, units);
                    break;
                // The original shows nothing of those inside a castle.
                case UnitHealed { Source: HealingSource.InsideCastle } or CaptiveFreed:
                    break;
                case UnitHealed { Source: HealingSource.Staff } healed:
                    await ShowHealing(healed, units[healed.UnitId]);
                    units[healed.UnitId] = units[healed.UnitId] with { Hp = healed.HpAfter };
                    break;
                case UnitHealed healed when units[healed.UnitId].InsideCastle is not null:
                    break;
                case UnitHealed healed:
                    units[healed.UnitId] = units[healed.UnitId] with { Hp = healed.HpAfter };
                    LookAt(healed.UnitId);
                    var recovered = healed.HpAfter - healed.HpBefore;
                    if (healed.Source == HealingSource.Cured)
                    {
                        // The original does not show it.
                        await ShowOver(healed.UnitId, $"+{recovered}", Healed);
                        break;
                    }

                    if (healed.Source != HealingSource.Strike)
                    {
                        Audio?.Play(healed.Source == HealingSource.Church ? "recover" : "heal");
                    }

                    // In the original, the HP go up in every frame in a fight, and in one of three at the beginning of a turn.
                    var (count, seconds) = CountHp(healed, healed.Source == HealingSource.Strike ? 1 : 3);
                    await ShowOver(healed.UnitId, $"+{recovered}", Healed, count, seconds);
                    break;
                case GoldStolen stolen:
                    var earlier = stolenGold.GetValueOrDefault(stolen.UnitId).Amount;
                    stolenGold[stolen.UnitId] = (Names.Of(units[stolen.UnitId]), earlier + stolen.Amount);
                    break;
                case WeaponBroke broke:
                    leftovers.Add((3, $"{Names.Of(before.Unit(broke.UnitId).Inventory[broke.Slot].Item)} broke", false));
                    break;
                case StatusInflicted status:
                    await ShowOver(status.UnitId, Spaced(status.Status), Colors.White);
                    break;
                case StatusEnded ended when units[ended.UnitId].InsideCastle is not null:
                    break;
                case StatusEnded ended:
                    LookAt(ended.UnitId);
                    await ShowOver(ended.UnitId, $"{Spaced(ended.Status)} ended", Colors.White);
                    break;
                case UnitDefeated defeated:
                    // The original does not tell what whoever falls had gained, but it does tell what the player's side lost.
                    if (defeated.UnitId == _teller)
                    {
                        stolenGold.Remove(defeated.UnitId);
                    }

                    await ShowDefeat(defeated, units);
                    See(defeated);
                    await TellDefeat(defeated, units);
                    break;
                case ExperienceGained gained:
                    await ShowExperience(gained, after);
                    break;
                case LevelGained level:
                    await ShowLevel(level, after);
                    break;
                case ItemObtained item when Scene.IsInEvent:
                    given.Add(item);
                    break;
                case ItemObtained item:
                    leftovers.Add((2, TextOf(item), true));
                    break;
                case VillageRaided raided:
                    Audio?.Play(raided.GoldLeft == 0 ? "destroyed" : "raid");
                    LookAt(raided.UnitId);
                    await ShowMessage($"{Names.Of(units[raided.UnitId])} raided a village and took {raided.GoldLost} gold");
                    break;
                case GoldGiven gold:
                    await ShowMessage(
                        $"{Names.Of(units[gold.UnitId])} gave {gold.Amount} gold to {Names.Of(units[gold.TargetId])}");
                    break;
                case VillageClosed visited when events.Skip(i + 1)
                    .SkipWhile(other => other is MapChanged or ActionEnded).FirstOrDefault() is ChapterEventStarted:
                    unpaid = visited;
                    break;
                case VillageClosed visited:
                    await ShowGold(visited);
                    break;
                case CastleTaken taken:
                    var castle = after.Locations.Single(place => place.Id == taken.Castle);
                    _map.Cursor.PlaceAt(new Vector2I(castle.X, castle.Y));
                    // As in the original, it changes once the units of the army that lost its home are gone.
                    withOldBanner = taken;
                    if (events.ElementAtOrDefault(i + 1) is not UnitLeft)
                    {
                        ChangeBanner();
                    }

                    // As in the original, the player's message waits for the event that follows, which has its own music. If that
                    // event ends the chapter, the message comes before, without its sound.
                    if (taken.Army == ChapterData.PlayerArmy
                        && events.Skip(i + 1).TakeWhile(other => other is not PhaseStarted).Any(other => other is ChapterEventStarted)
                        && events[^1] is not BattleEnded)
                    {
                        withoutMessage = taken;
                    }
                    else
                    {
                        await ShowCastleTaken(taken);
                    }

                    break;
                case MapChanged changed:
                    _map.View.Change(changed.Change);
                    shown = shown.WithTiles(changed.Change);
                    Scene.Change(changed.Change);
                    break;
                case LocationDestroyed destroyed:
                    var kind = after.Locations.Single(place => place.Id == destroyed.Location).Kind;
                    // That of a village is heard when it is raided.
                    if (kind == LocationKind.Castle)
                    {
                        Audio?.Play("destroyed");
                    }

                    await ShowMessage($"The {kind.ToString().ToLowerInvariant()} was destroyed");
                    break;
                case UnitArrived arrived:
                    units.Add(arrived.Unit.Id, arrived.Unit);
                    _map.Units.Add(arrived.Unit, SideOf(after, arrived.Unit.Army));
                    await Scene.Arrive(arrived.Unit, arrived.Walk);
                    See(arrived);
                    break;
                case WentIntoCastle entered:
                    _map.Units.Remove(entered.UnitId);
                    units[entered.UnitId] = units[entered.UnitId] with { InsideCastle = entered.Castle };
                    break;
                case WentOutOfCastle sortie:
                    if (!Scene.IsInEvent && SideOf(after, units[sortie.UnitId].Army) != Allegiance.Own)
                    {
                        Audio?.Play("sortie");
                    }

                    var outside = units[sortie.UnitId] with { Position = sortie.Tile, InsideCastle = null };
                    units[sortie.UnitId] = outside;
                    // The player's may be out already, because their next step was asked from the gate.
                    if (!_map.Units.Has(outside.Id))
                    {
                        _map.Units.Add(outside, SideOf(after, outside.Army));
                    }

                    break;
                case UnitLeft left when units[left.UnitId].InsideCastle is not null:
                    See(left);
                    break;
                case UnitLeft left when Scene.IsInEvent:
                    // As in the original, it is gone at once. If it is seen going away, that is a step of its own.
                    Scene.Forget(left.UnitId);
                    _map.Units.Remove(left.UnitId);
                    units.Remove(left.UnitId);
                    See(left);
                    break;
                case UnitLeft left:
                    // An army that loses its home cries once.
                    if (!isLeaving)
                    {
                        Audio?.Play("cry-1");
                        isLeaving = true;
                    }

                    LookAt(left.UnitId);
                    await FadeAway(left.UnitId);
                    See(left);
                    break;
                case UnitPlaced placed:
                    _map.Units.Of(placed.UnitId).PlaceAt(VectorOf(placed.Tile));
                    break;
                case BattleEnded ended:
                    if (ended.Outcome == BattleOutcome.Won)
                    {
                        // The last event already began it.
                        Audio?.Theme("ending");
                    }
                    else
                    {
                        Audio?.FadeTo("game-over");
                    }

                    Seen?.Invoke(null);
                    ShowEnd(ended.Outcome);
                    break;
                case ActionEnded or CantoStarted or StoppedAtHomeGate:
                    break;
                // The town shows them.
                case CastleVisited or ItemBought or ItemSold or ItemRepaired or ItemStored or StoredItemTaken:
                    break;
                default:
                    throw new NotSupportedException($"The game does not show {happened.GetType().Name} yet.");
            }

            if (leftovers.Count + stolenGold.Count > 0 && !GoesOn(i + 1))
            {
                EndFight();
                foreach (var (thief, (name, amount)) in stolenGold)
                {
                    leftovers.Add((thief == _teller ? 0 : 1, $"{name} stole {amount} gold", thief == _teller));
                }

                foreach (var (_, text, isGain) in leftovers.OrderBy(notice => notice.Place))
                {
                    await ShowFightNotice(text, isGain);
                }

                leftovers.Clear();
                stolenGold.Clear();
            }
        }

        ChangeBanner();
        EndFight();
        if (HasWon())
        {
            Audio?.Victory(isInEvent: false);
        }

        _map.Units.Update(after);
        Seen?.Invoke(after.Outcome == BattleOutcome.Undecided ? after : null);

        // While the player chose where it goes, whoever leaves the castle did not close the gate. Nor does it on its way.
        bool IsOnlyPassing(int place) => events[place] is WentOutOfCastle sortie
            && SideOf(after, units[sortie.UnitId].Army) == Allegiance.Own
            && events.ElementAtOrDefault(place + 1) is UnitMoved;

        void See(BattleEvent happened)
        {
            seen = BattleOnMap.After(seen, happened);
            if (!Scene.IsInEvent)
            {
                Seen?.Invoke(seen);
            }
        }

        // Whether the fight, or the healing, has more to show. An event may come in the middle.
        bool GoesOn(int next)
        {
            var isInEvent = Scene.IsInEvent;
            foreach (var other in events.Skip(next))
            {
                switch (other)
                {
                    case FightStarted or StaffUsed or ActionEnded or CantoStarted or PhaseStarted or BattleEnded:
                        return false;
                    case ChapterEventStarted or ChapterEventEnded:
                        isInEvent = other is ChapterEventStarted;
                        break;
                    case Struck or UnitHealed or StatusInflicted or UnitDefeated or ExperienceGained or LevelGained or GoldStolen
                        or WeaponBroke or ItemObtained when !isInEvent:
                        return true;
                }
            }

            return false;
        }

        int TellerOf(BattleForecast forecast)
        {
            var (attacker, defender) = (forecast.Attacker.UnitId, forecast.Defender.UnitId);
            return IsWithPlayer(attacker) || !IsWithPlayer(defender) ? attacker : defender;
        }

        bool IsWithPlayer(int unitId) => SideOf(before, units[unitId].Army) is Allegiance.Own or Allegiance.Allied;

        bool HasWon() => _army == ChapterData.PlayerArmy && after.Outcome == BattleOutcome.Undecided
            && events.Any(other => other is UnitDefeated or UnitLeft) && GameAudio.IsWon(after);

        static string TextOf(ItemObtained item) => $"Got {Names.Of(item.Item)}";

        Task ShowGold(VillageClosed visited)
        {
            Audio?.Jingle("village-gold");
            LookAt(visited.UnitId);
            return ShowNotice($"{Names.Of(units[visited.UnitId])} received {visited.Gold} gold", VillageGoldTime);
        }

        Task ShowCastleTaken(CastleTaken taken)
        {
            // The original has it only for the player's castles.
            var announce = taken.Army == ChapterData.PlayerArmy && events[^1] is not BattleEnded;
            var text = taken.UnitId is { } taker ? $"{Names.Of(units[taker])} took a castle" : "A castle was taken";
            var side = SideOf(after, taken.Army);
            if (!announce)
            {
                return ShowMessage(text, side);
            }

            Audio?.Jingle("castle-taken");
            return ShowNotice(text, CastleTakenTime, side);
        }

        void ChangeBanner()
        {
            if (withOldBanner is { } taken)
            {
                // The castle may change hands again later on.
                var state = after.WithCastleOwner(taken.Castle, taken.Army);
                _map.View.ShowBanner(state.Locations.Single(place => place.Id == taken.Castle), state);
                withOldBanner = null;
            }
        }
    }

    /// <summary>Makes a unit walk from where it is drawn.</summary>
    /// <param name="path">Without the tile it leaves.</param>
    public async Task Walk(BattleUnit unit, IReadOnlyList<Tile> path)
    {
        var node = _map.Units.Of(unit.Id);
        if (path.Count == 0 || node.Tile == VectorOf(path[^1]))
        {
            return;
        }

        Vector2I[] stops = [node.Tile, .. path.Select(VectorOf)];
        var speed = _session.SpeedOf(unit) >= SpeedToWalkFast ? WalkSpeed : SlowWalkSpeed;
        var length = (stops.Length - 1) * MapFrame.TileSize;
        var (seconds, walked) = (0.0, 0.0);
        _isHurried = false;
        if (_map.Units.Footsteps(unit) is { } footsteps)
        {
            Audio?.Walk(footsteps);
        }

        while (walked < length && !IsCut)
        {
            var step = (int)(walked / MapFrame.TileSize);
            var direction = stops[step + 1] - stops[step];
            var position = (Vector2)stops[step] * MapFrame.TileSize + (Vector2)direction * (float)(walked - step * MapFrame.TileSize);
            _map.Units.Walk(unit.Id, position, direction, seconds);
            _map.Camera.Follow(position.X, position.Y);
            var passed = await NextFrame();
            seconds += passed;
            walked += passed * speed;
        }

        Audio?.Walk();
        node.PlaceAt(stops[^1]);
        LookAt(unit.Id);
    }

    private async Task ShowPhase(PhaseStarted phase, BattleState after)
    {
        // What the events of the chapter change has not been shown yet.
        _map.Units.Rest();
        _army = phase.Army;
        if (!phase.IsAnnounced)
        {
            return;
        }

        if (Audio is { Song: not null } audio)
        {
            await Wait(audio.Fade());
        }

        Audio?.Phase(after, phase.Army);
        var side = SideOf(after, phase.Army);
        var text = side switch
        {
            Allegiance.Own => "Player phase",
            Allegiance.Enemy => "Enemy phase",
            Allegiance.Allied => "Ally phase",
            _ => "Neutral phase",
        };
        var window = new PhaseWindow(text, side == Allegiance.Own ? _turn : null, phase.Army, side);
        _map.Interface.AddChild(window);
        await Wait(MessageTime);
        window.QueueFree();
    }

    private Task StartFight(BattleForecast forecast, Dictionary<int, BattleUnit> units) =>
        StartFight(units[forecast.Attacker.UnitId], units[forecast.Defender.UnitId]);

    private async Task StartFight(BattleUnit attacker, BattleUnit defender)
    {
        LookAt(defender.Id);
        LookAt(attacker.Id);
        // One window goes above and the other below, so that neither covers a fighter.
        var (one, other) = (_map.Units.Of(attacker.Id).Tile, _map.Units.Of(defender.Id).Tile);
        var isAttackerAbove = one.Y < other.Y || (one.Y == other.Y && one.X < other.X);
        _involved = [attacker.Id, defender.Id];
        AddHpWindow(attacker, isAttackerAbove);
        AddHpWindow(defender, !isAttackerAbove);
        await Wait(StrikeTime);
    }

    /// <summary>A fight whose end is already written. The target stays out of sight, and the event takes it away.</summary>
    private async Task ShowStagedFight(StageFight fight, Dictionary<int, BattleUnit> units)
    {
        await Scene.Settle();
        var attacker = units.Values.First(unit => unit.Character.Id == fight.AttackerId);
        var target = units.Values.First(unit => unit.Character.Id == fight.TargetId);
        if (!Scene.IsSkipping)
        {
            await Walk(attacker, _session.SceneRouteOf(attacker, _session.State.Map, attacker.Position, new Tile(fight.X, fight.Y)));
            await StartFight(attacker, target);
            await Scene.Say(fight.Dialogue);
            await ShowStrike(new Struck(attacker.Id, target.Id, StrikeResult.Critical, target.Hp), units);
            await Scene.Say(fight.DeathDialogue);
            Audio?.Play("cry-1");
            EndFight();
        }

        _map.Units.Of(attacker.Id).PlaceAt(new Vector2I(fight.X, fight.Y));
        Scene.Hide(target.Id);
    }

    private void AddHpWindow(BattleUnit unit, bool isAbove)
    {
        var window = new HpWindow(Names.Of(unit), unit.Hp, UnitStats.MaxHp(unit), unit.Army);
        _map.Interface.AddChild(window);
        var size = window.GetCombinedMinimumSize();
        Rect2[] bodies = [.. _involved.Select(BodyOf)];
        Rect2[] others = [.. _hpWindows.Values.Select(other => other.GetRect())];
        var body = BodyOf(unit.Id);
        var fighters = bodies.Aggregate((one, other) => one.Merge(other));
        // Near an edge of the map there may be no room there, so it goes to a side, or around both, or around the other window too.
        window.PlaceAtFirstFree(
            [.. Around(body), .. Around(fighters), .. Around(others.Aggregate(fighters, (one, other) => one.Merge(other)))],
            [.. bodies, .. others]);
        _hpWindows.Add(unit.Id, window);

        IEnumerable<Vector2> Around(Rect2 place)
        {
            var center = body.GetCenter().X - size.X / 2;
            Vector2 above = new(center, place.Position.Y - size.Y - 1), below = new(center, place.End.Y + HpDistance);
            var (left, right) = (place.Position.X - HpDistance - size.X, place.End.X + HpDistance);
            var middle = PlaceOf(unit.Id).GetCenter().Y - size.Y / 2;
            return isAbove
                ? [above, new(left, middle), new(right, middle), below]
                : [below, new(right, middle), new(left, middle), above];
        }

        // The upper half of a rider goes over the tile above.
        Rect2 BodyOf(int id)
        {
            var tile = PlaceOf(id);
            return tile.GrowSide(Side.Top, tile.Size.Y);
        }
    }

    private void EndFight()
    {
        foreach (var window in _hpWindows.Values)
        {
            window.QueueFree();
        }

        _fight = null;
        (_hpWindows, _involved) = ([], []);
    }

    /// <summary>Shows the HP of who will be healed, on the other side of the healer. The healer's does not change.</summary>
    private async Task StartHealing(StaffUsed staff, Dictionary<int, BattleUnit> units)
    {
        var target = units[staff.TargetId];
        if (target.InsideCastle is not null)
        {
            return;
        }

        LookAt(target.Id);
        _involved = [staff.UnitId, target.Id];
        AddHpWindow(target, isAbove: _map.Units.Of(target.Id).Tile.Y <= _map.Units.Of(staff.UnitId).Tile.Y);
        await Wait(StrikeTime);
    }

    private async Task ShowHealing(UnitHealed healed, BattleUnit target)
    {
        var amount = healed.HpAfter - healed.HpBefore;
        if (target.InsideCastle is not null)
        {
            await ShowMessage($"{Names.Of(target)} recovered {amount} HP");
            return;
        }

        var (count, seconds) = CountHp(healed, framesPerPoint: 1);
        var glow = new HealGlow();
        _map.Units.Of(healed.UnitId).AddChild(glow);
        await ShowOver(healed.UnitId, $"+{amount}", Healed, progress =>
        {
            count(progress);
            glow.ShowAt((float)progress);
        }, seconds);
        glow.QueueFree();
        await Wait(HealedTime);
    }

    /// <summary>Returns what makes the HP go up and tick, for <see cref="ShowOver"/>, and how many seconds the whole takes.</summary>
    private (Action<double> Show, double Seconds) CountHp(UnitHealed healed, int framesPerPoint)
    {
        var amount = healed.HpAfter - healed.HpBefore;
        var ticks = ((amount - 1) * framesPerPoint + FramesPerTick) / FramesPerTick;
        var seconds = Math.Max(StrikeTime, ticks * HealTickTime);
        var window = _hpWindows.GetValueOrDefault(healed.UnitId);
        var played = 0;
        return (Show, seconds);

        void Show(double progress)
        {
            // The first point goes up with the first tick.
            var frame = (int)Math.Round(progress * seconds * 60);
            window?.Set(healed.HpBefore + Math.Min(1 + frame / framesPerPoint, amount));
            if (played < ticks && frame >= played * FramesPerTick && !IsCut)
            {
                Audio?.Tick();
                played++;
            }
        }
    }

    /// <summary>
    /// Returns what makes the HP go down and tells whether they still have to, and how many seconds the whole takes. As in the original, a
    /// point goes in each frame, and the gauge has its own colors again one frame after the last one.
    /// </summary>
    /// <param name="target">As it was before the strike.</param>
    private (Func<double, bool> Show, double Seconds) DrainHp(BattleUnit target, int lost)
    {
        var end = FramesUntilDrain + lost;
        // Its usual colors are seen for a frame, even if the window closes next.
        var seconds = Math.Max(StrikeTime, (end + 1) / 60.0);
        var window = _hpWindows.GetValueOrDefault(target.Id);
        return (Show, seconds);

        bool Show(double progress)
        {
            var frame = (int)Math.Round(progress * seconds * 60);
            var gone = Math.Clamp(frame - FramesUntilDrain + 1, 0, lost);
            window?.Set(target.Hp - gone, isFalling: gone > 0 && frame < end);
            return lost > 0 && frame < end;
        }
    }

    private async Task ShowStrike(Struck struck, Dictionary<int, BattleUnit> units)
    {
        var target = units[struck.TargetId];
        var fighter = _fight?.Attacker.UnitId == struck.UnitId ? _fight.Attacker : _fight?.Defender;
        // The spells of the prologue: Fire and Valflame. They are heard even if they miss.
        (string Launch, string Impact)? spell = fighter?.Weapon?.Id switch
        {
            62 => ("fire-launch", "fire-impact"),
            65 => ("valflame-orb", "valflame-impact"),
            _ => null,
        };
        if (spell is { } cast)
        {
            Audio?.Play(cast.Launch);
            await Wait(StrikeTime);
            Audio?.Play(cast.Impact);
        }

        if (struck is { Result: StrikeResult.Critical, HpLost: > 0 })
        {
            Audio?.Play("critical");
        }

        // The original has another one for what a skill blocks. Nobody can do it in the prologue, so it is not extracted.
        var sound = struck switch
        {
            { Result: StrikeResult.Blocked } => null,
            // Only two classes dodge with a sound: Junior Lord and Prince.
            { Result: StrikeResult.Missed } => spell is null && target.Class.Id is (44 or 46) ? "dodge" : null,
            { HpLost: 0 } => spell is null ? "no-damage" : null,
            _ when struck.HpLost >= target.Hp => "fatal",
            _ when spell is not null => "hit",
            _ when _fight?.Distance > 1 || fighter?.Weapon?.Weapon?.Type is WeaponType.Lance or WeaponType.Bow => "ranged",
            _ => "hit",
        };
        if (sound is not null)
        {
            Audio?.Play(sound);
        }

        units[struck.TargetId] = target with { Hp = target.Hp - struck.HpLost };
        var (text, color) = struck.Result switch
        {
            StrikeResult.Missed => ("Miss", Colors.White),
            StrikeResult.Blocked => ("Blocked", Colors.White),
            StrikeResult.Critical => ($"−{struck.HpLost}!", new Color(1, 0.55f, 0.25f)),
            _ => ($"−{struck.HpLost}", new Color(1, 0.85f, 0.29f)),
        };
        var (drain, seconds) = DrainHp(target, struck.HpLost);
        var isDraining = false;
        await ShowOver(
            struck.TargetId,
            text,
            color,
            progress =>
            {
                // The last call always has the HP left, also if it comes early because the player hurries.
                var isHalfway = drain(progress);
                isDraining = progress < 1 ? isHalfway : isDraining;
            },
            seconds);
        if (_isHurried && isDraining)
        {
            await Wait(HurriedDrainTime);
        }
    }

    private async Task ShowDefeat(UnitDefeated defeated, Dictionary<int, BattleUnit> units)
    {
        var unit = units[defeated.UnitId];
        // No recruitable enemies ($3E) in the prologue. Only the initiator can have a personal cry.
        var voiced = _fight?.Attacker.UnitId == unit.Id && SideOf(_session.State, unit.Army) != Allegiance.Enemy;
        Audio?.Play(!voiced ? "cry-1" : unit.Character.Gender == Gender.Female ? "cry-3" : "cry-2");

        await FadeAway(defeated.UnitId);
        if (_hpWindows.Remove(defeated.UnitId, out var window))
        {
            window.QueueFree();
        }
    }

    private async Task TellDefeat(UnitDefeated defeated, Dictionary<int, BattleUnit> units)
    {
        var name = Names.Of(units[defeated.UnitId]);
        if (defeated.Outcome == Defeat.Captured)
        {
            await ShowMessage($"{name} was captured");
        }
        else if (defeated.Outcome == Defeat.Escaped)
        {
            await ShowMessage($"{name} escaped");
        }
    }

    private async Task FadeAway(int unitId)
    {
        var node = _map.Units.Of(unitId);
        _isSteady = true;
        for (var left = FadeTime; left > 0; left -= await NextFrame())
        {
            node.Modulate = new Color(1, 1, 1, (float)(left / FadeTime));
        }

        _isSteady = false;
        _map.Units.Remove(unitId);
    }

    /// <summary>
    /// Waits while the player reads how the battle ended. It cannot be hurried, because whoever is hurrying the last event would
    /// close what comes next without having seen it.
    /// </summary>
    public async Task LetRead()
    {
        _isSteady = true;
        for (var left = EndTime; left > 0;)
        {
            left -= await NextFrame();
        }

        _isSteady = false;
    }

    /// <summary>It stays on the screen until the player leaves.</summary>
    private void ShowEnd(BattleOutcome outcome)
    {
        EndFight();
        if (outcome == BattleOutcome.Won)
        {
            AddMessage("Chapter complete", Allegiance.Own);
        }
        else
        {
            _map.Interface.AddChild(new GameOverScreen());
        }
    }

    /// <summary>Hurrying it shows the result at once, and hurrying it again closes it.</summary>
    private async Task ShowExperience(ExperienceGained gained, BattleState after)
    {
        EndFight();
        var unit = after.Unit(gained.UnitId);
        // With a new level it began again from 0, and at most once.
        var before = (unit.Experience - gained.Amount + ExperienceWindow.PerLevel) % ExperienceWindow.PerLevel;
        var window = new ExperienceWindow(Names.Of(unit), gained.Amount, before);
        PlaceAtBottom(window);
        await Wait(ExperienceStartTime);
        if (!IsCut)
        {
            Audio?.Count(gained.Amount * ExperiencePointTime);
        }

        var (passed, points) = (0.0, 0);
        while (points < gained.Amount && !IsCut)
        {
            passed += await NextFrame();
            points = Math.Min((int)Math.Round(passed / ExperiencePointTime), gained.Amount);
            window.Set((before + points) % ExperienceWindow.PerLevel);
        }

        window.Set(unit.Experience);
        await Wait(ExperienceEndTime);
        window.QueueFree();
    }

    /// <summary>It stays until the player closes it. Hurrying it before the last stat goes up shows them all.</summary>
    private async Task ShowLevel(LevelGained level, BattleState after)
    {
        var unit = after.Unit(level.UnitId);
        var window = new LevelWindow(Names.Of(unit), level.Level, _session.StatsOf(unit, level.Gains));
        _map.Interface.AddChild(window);
        _isHurried = false;
        if (LowersMusic())
        {
            await Wait(LowerMusicTime);
        }

        // Whoever hurried that wait sees how it ends, and a sound that began now would be left over.
        if (!IsCut)
        {
            Audio?.Jingle("level-up");
        }

        for (var i = 0; i < window.Gains; i++)
        {
            if (!IsCut)
            {
                await Wait(i == 0 ? FirstGainTime : GainTime);
            }

            if (!IsCut)
            {
                Audio?.Play("stat-gain");
            }

            window.ShowGain(i);
        }

        _isHurried = false;
        IsWaitingForPlayer = true;
        while (!IsCut)
        {
            await NextFrame();
        }

        IsWaitingForPlayer = false;
        window.QueueFree();
    }

    /// <param name="side">Paints the window with its color.</param>
    public async Task ShowMessage(string text, Allegiance? side = null)
    {
        var window = AddMessage(text, side);
        await Wait(MessageTime);
        window.QueueFree();
    }

    /// <summary>
    /// Tells what an event or a village gives, or that the player took a castle. As in the original, hurrying it takes some time
    /// off, only once, and does not stop its sound, though that of the next notice may.
    /// </summary>
    private async Task ShowNotice(string text, double seconds, Allegiance? side = null)
    {
        var window = AddMessage(text, side);
        (_isHurried, _isInNotice, IsInHurriableNotice) = (false, true, true);
        for (var passed = 0.0; passed < (_isHurried ? seconds - HurriedNoticeTime : seconds);)
        {
            passed += await NextFrame();
        }

        (_isInNotice, IsInHurriableNotice) = (false, false);
        window.QueueFree();
    }

    /// <summary>
    /// Tells what a fight gives or takes away. As in the original, it cannot be hurried, and the first one waits with its window
    /// open while the music goes down.
    /// </summary>
    private async Task ShowFightNotice(string text, bool isGain)
    {
        var window = AddMessage(text, WindowLook.FightNotice);
        _isInNotice = true;
        if (LowersMusic())
        {
            await WaitAll(LowerMusicTime);
        }

        Audio?.Jingle(isGain ? "obtained" : "loss");
        await WaitAll(isGain ? FightGainTime : FightLossTime);
        window.QueueFree();
        await WaitAll(AfterFightNoticeTime);
        (_isInNotice, _isHurried) = (false, false);

        async Task WaitAll(double seconds)
        {
            for (var passed = 0.0; passed < seconds;)
            {
                passed += await NextFrame();
            }
        }
    }

    /// <summary>Lowers the music for what a fight leaves, only once in each. Returns whether it did, because the original then waits.</summary>
    private bool LowersMusic()
    {
        if (_isMusicLowered)
        {
            return false;
        }

        _isMusicLowered = true;
        Audio?.LowerForJingle();
        return true;
    }

    private MessageWindow AddMessage(string text, Allegiance? side) => AddMessage(text, WindowLook.Menu, side);

    private MessageWindow AddMessage(string text, WindowLook look, Allegiance? side = null)
    {
        var window = new MessageWindow(text, look, side);
        _map.Interface.AddChild(window);
        return window;
    }

    private void PlaceAtBottom(GameWindow window)
    {
        _map.Interface.AddChild(window);
        var size = window.GetCombinedMinimumSize();
        var screen = window.Room();
        window.PlaceAt(new Vector2((screen.X - size.X) / 2, screen.Y - size.Y - 60));
    }

    /// <summary>Shows a word that rises next to a unit, where it does not cover who it fights with.</summary>
    /// <param name="showProgress">Takes how much of the time has passed, from 0 to 1, which is always the last one.</param>
    private async Task ShowOver(int unitId, string text, Color color, Action<double>? showProgress = null, double seconds = StrikeTime)
    {
        var label = new Label { MouseFilter = Control.MouseFilterEnum.Ignore, ZIndex = 1 };
        label.AddThemeFontSizeOverride("font_size", 34);
        label.SetGameText(text);
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeColorOverride("font_outline_color", Colors.Black);
        label.AddThemeConstantOverride("outline_size", 10);
        _map.Interface.AddChild(label);
        var place = PlaceOf(unitId);
        var width = label.GetCombinedMinimumSize().X;
        var right = place.End.X + 8;
        var tile = _map.Units.Of(unitId).Tile;
        var isFree = _involved.All(other => _map.Units.Of(other).Tile != tile + Vector2I.Right);
        var goesRight = isFree && right + width < label.GetViewportRect().Size.X;
        var start = new Vector2(goesRight ? right : place.Position.X - 8 - width, place.Position.Y + 8);
        _isHurried = false;
        for (var passed = 0.0; passed < seconds && !IsCut; passed += await NextFrame())
        {
            label.Position = start - new Vector2(0, (float)(Math.Min(passed * 4, 1) * 16));
            showProgress?.Invoke(passed / seconds);
        }

        showProgress?.Invoke(1);
        label.QueueFree();
    }

    private void LookAt(int unitId) => _map.Cursor.PlaceAt(_map.Units.Of(unitId).Tile);

    /// <summary>Returns the tile of a unit in the units of the window.</summary>
    private Rect2 PlaceOf(int unitId) => _map.PlaceOf(_map.Units.Of(unitId).Tile);

    private async Task Wait(double seconds)
    {
        _isHurried = false;
        for (var passed = 0.0; passed < seconds && !IsCut;)
        {
            passed += await NextFrame();
        }
    }

    /// <summary>Returns how many seconds passed. While the player reads what was said, nothing goes on, not even what was hurried before.</summary>
    private async Task<double> NextFrame()
    {
        do
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        while (GetTree().Paused);
        return GetProcessDeltaTime();
    }

    private static Allegiance SideOf(BattleState state, int army) => state.Armies[ChapterData.PlayerArmy].Relations[army];

    private static Vector2I VectorOf(Tile tile) => new(tile.X, tile.Y);

    /// <summary>Puts spaces in the names of the code, which are in English.</summary>
    private static string Spaced<T>(T value)
        where T : Enum => WordStart().Replace(value.ToString(), " ");

    [GeneratedRegex("(?<=[a-z])(?=[A-Z])")]
    private static partial Regex WordStart();
}
