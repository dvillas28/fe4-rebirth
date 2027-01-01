using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;
using Fe4.Core.Saves;
using Fe4.Game.Map;
using Fe4.Game.Menus;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Play;

/// <summary>What the game expects from the player.</summary>
public enum BattleStep
{
    /// <summary>Nothing: it is showing what happened.</summary>
    Busy,

    /// <summary>To choose a unit, or an empty tile to open the map's menu.</summary>
    Free,

    /// <summary>To stop looking at the range of a unit that cannot be moved.</summary>
    Looking,

    /// <summary>To choose where the unit goes, or whom it attacks or heals.</summary>
    Moving,

    /// <summary>To choose from a menu.</summary>
    Menu,

    /// <summary>To choose someone inside the castle, or what it does.</summary>
    Castle,

    /// <summary>To choose what to do with the items in a town.</summary>
    Town,

    /// <summary>To stop looking at the sheet of a unit.</summary>
    Sheet,

    /// <summary>To choose one of the player's units from the list of all of them.</summary>
    Units,

    /// <summary>To choose where to save.</summary>
    Saves,

    /// <summary>To stop looking at how the game is played.</summary>
    Controls,

    /// <summary>To confirm the attack.</summary>
    Forecast,

    /// <summary>To cancel the end of the turn, which otherwise comes by itself in a moment.</summary>
    EndingTurn,

    /// <summary>Nothing any more: the battle has ended.</summary>
    Over,
}

/// <summary>Turns what the player does into orders. The rules decide everything else.</summary>
/// <remarks>
/// There are two ways to attack, and both are always there. The original's: choose a tile, and then attack, the weapon
/// and the target from menus. The modern one: choose the enemy right away, and the unit goes to the nearest tile. Healing with
/// a staff has the same two.
/// </remarks>
public partial class BattleControl : Node
{
    private MapScreen _map = null!;
    private BattleSession _session = null!;
    private GameSettings _settings = null!;

    // The folder with those of the units, for their sheets.
    private string _portraits = "";

    private int _unitId;
    private bool _goesOut;
    private UnitChoices? _choices;
    private Tile _destination;
    private Vector2I? _routeEnd;

    // The attacks among which the player chooses in the forecast, the one it shows, and whether the enemy was chosen right away.
    private IReadOnlyList<AttackChoice> _attacks = [];
    private AttackChoice _attack = null!;
    private bool _isDirect;

    private ChoiceMenu? _menu;
    private ChoiceMenu? _menuBehind;

    // What a click on the map does while the menu is open, or null to go back.
    private Action<Vector2I>? _clickMenu;
    private CastleScreen? _castle;
    private TownScreen? _town;
    private UnitSheetScreen? _sheet;
    private UnitListScreen? _list;
    private SaveScreen? _saves;
    private ControlsScreen? _controls;
    private WeaponWindow? _weaponWindow;
    private ForecastWindow? _forecast;
    private EndTurnNotice? _endTurnNotice;
    private Action _goBack = () => { };

    // Whether the player has given an order in this turn, and whether they canceled its end. See Release.
    private bool _hasGivenOrder;
    private bool _keepsTurn;

    // The last unit chosen in this turn, or the last place to which the cursor jumped. See ReadyStops.
    private int? _lastStop;

    // Whether the player has been told that the game has no more chapters.
    private bool _isEndTold;

    // The battle as it was when it started or was last saved.
    private BattleState? _kept;

    // The battle whose danger zone goes on the map, as it would be with what the player is doing, or null while something else is
    // shown, when the talks are not marked either. Then the last one that was worked out, and whether the player wants to see it.
    private BattleState? _danger;
    private BattleState? _measuredDanger;
    private bool _wantsDanger;

    // The enemies whose own zone stays on the map, and the battle and the marks of the last one that was worked out.
    private EnemyMarks _marks = EnemyMarks.None;
    private (BattleState? Battle, EnemyMarks Marks) _measuredMarks = (null, EnemyMarks.None);

    // Whether the zone stays on the map with what is shown on it, and that battle as it is seen now. See BattlePlayback.Seen.
    private bool _followsPlayback;
    private BattleState? _seen;

    // The last battle whose talks were worked out.
    private BattleState? _talking;

    private static readonly HashSet<Tile> NoTiles = [];

    // Where the player was when choosing the unit.
    private Action _leaveUnit = () => { };

    // From the beginning, so that it goes away with the map even if that fails to open.
    public BattleControl() => AddChild(Playback);

    public BattleStep Step { get; private set; } = BattleStep.Busy;

    public BattlePlayback Playback { get; } = new();

    public BattleState State => _session.State;

    /// <summary>For the tests.</summary>
    internal GameSettings Settings => _settings;

    /// <summary>See <see cref="BattleSession.Save"/>.</summary>
    public SavedGame Save() => _session.Save();

    private BattleUnit Unit => State.Unit(_unitId);

    private Tile CursorTile => TileOf(_map.Cursor.Tile);

    /// <summary>Gets ready, but nothing happens until <see cref="Begin"/>.</summary>
    /// <param name="dataFolder">Where the extractor left its files.</param>
    public void Start(MapScreen map, BattleSession session, GameSettings settings, string dataFolder)
    {
        (_map, _session, _settings) = (map, session, settings);
        _portraits = UnitPortrait.FolderOf(dataFolder);
        Playback.Start(map, session, settings, dataFolder);
        _map.Camera.Clicked += Click;
        _map.Camera.WheelClicked += PressDanger;
        _map.Panel.TalkOf = TalkOf;
        Playback.Seen += battle =>
        {
            _seen = _followsPlayback ? battle : null;
            if (battle is null)
            {
                ShowDanger();
            }
        };
    }

    /// <summary>Starts the chapter, or goes on with the saved game.</summary>
    public void Begin()
    {
        if (_session.IsResumed)
        {
            this.Audio()?.Phase(State, State.ActiveArmy);
            _kept = State;
            Release();
            _map.Cursor.PlaceAt(VectorOf(PlaceOfLord()));
            return;
        }

        var before = State;
        Run(() =>
        {
            var events = _session.Begin();
            _kept = State;
            return ShowEvents(events, before, Release);
        });
    }

    /// <summary>The slot where this battle was last saved or loaded. As in the original, a new game has the first.</summary>
    public int SlotInUse { get; set; } = 1;

    /// <summary>Returns where the lord is, who is the chapter's first unit. Inside a castle, it is the gate.</summary>
    private Tile PlaceOfLord() =>
        State.AllUnits.Where(unit => unit.Army == ChapterData.PlayerArmy).MinBy(unit => unit.Id)!.Position;

    /// <summary>Goes on from another battle, with the player to choose. For the tests.</summary>
    public void Restart(BattleState state)
    {
        _session.Restart(state);
        (_lastStop, _hasGivenOrder, _keepsTurn) = (null, false, false);
        Release();
    }

    public override void _Input(InputEvent @event)
    {
        // The map may have failed to open.
        if (_session is null)
        {
            return;
        }

        if (Step == BattleStep.Units && @event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } button
            && _list!.OpenSheetAt(button.Position))
        {
            GetViewport().SetInputAsHandled();
            return;
        }

        // With nobody chosen there is nothing to go back from, so the right button shows the sheet of who is under the mouse. The
        // cursor may be somewhere else, if the keys moved it.
        if (Step == BattleStep.Free && @event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } click)
        {
            GetViewport().SetInputAsHandled();
            if (_map.Camera.TileUnder(click.Position) is { } tile)
            {
                _map.Cursor.PlaceAt(tile);
                OpenOrCloseSheet();
            }

            return;
        }

        // In the original, these hurry a notice too. Here they do nothing else meanwhile.
        if (Playback.IsInHurriableNotice
            && @event is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.X or JoyButton.Y or JoyButton.Start })
        {
            GetViewport().SetInputAsHandled();
            Playback.Hurry();
            return;
        }

        // The gamepad has the same button for both, but in an event there are no sheets.
        Action? action = Playback.Scene.CanOpenLog && @event.IsActionPressed("conversation_log") ? Playback.Scene.OpenLog
            : @event.IsActionPressed("unit_sheet") ? OpenOrCloseSheet
            : @event.IsActionPressed("accept") ? Accept
            : @event.IsActionPressed("cancel") ? Cancel
            : Step == BattleStep.Units && @event.IsActionPressed("open_menu") ? () => _list!.Jump(1, toEnd: true)
            : Step == BattleStep.Units && @event.IsActionPressed("danger_zone") ? () => _list!.Jump(-1, toEnd: true)
            : @event.IsActionPressed("open_menu") ? OpenMapMenuOrSkip
            // The same button skips an event, but then there is no zone.
            : HasDanger && @event.IsActionPressed("danger_zone") ? () => PressDanger(_map.Cursor.Tile)
            : @event.IsActionPressed("skip_event") ? Playback.Scene.SkipEvent
            : @event.IsActionPressed("cycle_units") ? () => JumpToUnit(@event is InputEventKey { ShiftPressed: true } ? -1 : 1)
            : null;
        if (action is not null)
        {
            GetViewport().SetInputAsHandled();
            action();
        }
    }

    public override void _Process(double delta)
    {
        if (_session is null)
        {
            return;
        }

        if (Step == BattleStep.Moving)
        {
            ShowRoute();
        }
        else if (Step == BattleStep.Busy)
        {
            // Only here, because many enemies can do something in the same frame, and working out the zone of each would stop the game.
            ShowDanger();
        }
        else if (Step == BattleStep.EndingTurn && _endTurnNotice!.IsOver(delta))
        {
            EndTurn();
            return;
        }

        _map.Talks.Focus = FocusedUnit;
        var x = Pressed("cursor_left", "cursor_right");
        var y = Pressed("cursor_up", "cursor_down");
        var jump = Pressed("previous_unit", "next_unit");
        if (Step == BattleStep.Free && jump != 0)
        {
            JumpToUnit(jump);
        }
        else if (Step == BattleStep.Menu && y != 0)
        {
            _menu!.Move(y);
        }
        else if (Step == BattleStep.Menu && jump != 0 && _menu!.IsOfUnits)
        {
            // Those inside the castle, as when it takes the whole screen.
            _menu.Move(jump);
        }
        else if (Step == BattleStep.Menu && x != 0)
        {
            _menu!.Change(x);
        }
        else if (Step == BattleStep.Castle)
        {
            if (x != 0 || y != 0)
            {
                _castle!.Move(x, y);
            }

            if (jump != 0)
            {
                _castle!.Jump(jump);
            }
        }
        else if (Step == BattleStep.Town)
        {
            if (x != 0 || y != 0)
            {
                _town!.Move(x, y);
            }

            if (jump != 0)
            {
                _town!.Jump(jump);
            }
        }
        else if (Step == BattleStep.Sheet)
        {
            if (x != 0 || y != 0)
            {
                _sheet!.Move(x, y);
            }

            if (jump != 0)
            {
                _sheet!.Jump(jump);
            }
        }
        else if (Step == BattleStep.Units && jump != 0)
        {
            _list!.Jump(jump);
        }
        else if (Step == BattleStep.Units && (x != 0 || y != 0))
        {
            _list!.Move(x, y);
        }
        else if (Step == BattleStep.Saves && (x != 0 || y != 0))
        {
            _saves!.Move(x, y);
        }
        else if (Step == BattleStep.Controls && (x != 0 || jump != 0))
        {
            _controls!.Jump(x != 0 ? x : jump);
        }
        else if (Step == BattleStep.Forecast && (x != 0 || y != 0))
        {
            // Right and down go to the next one. In the original, the four of them change the enemy.
            if (x != 0 || _isDirect)
            {
                ChangeWeapon(x != 0 ? x : y);
            }
            else
            {
                ChangeTarget(y);
            }
        }

        static int Pressed(StringName negative, StringName positive) =>
            (Input.IsActionJustPressed(positive) ? 1 : 0) - (Input.IsActionJustPressed(negative) ? 1 : 0);
    }

    private void Accept()
    {
        switch (Step)
        {
            case BattleStep.Busy:
                Playback.Hurry();
                break;
            case BattleStep.Free:
                Choose(CursorTile);
                break;
            case BattleStep.Looking:
                this.Sound("cancel");
                Release();
                break;
            case BattleStep.Moving:
                GoTo(CursorTile);
                break;
            case BattleStep.Menu:
                _menu!.Choose();
                break;
            case BattleStep.Castle:
                _castle!.Accept();
                break;
            case BattleStep.Town:
                _town!.Accept();
                break;
            case BattleStep.Units:
                _list!.Accept();
                break;
            case BattleStep.Saves:
                _saves!.Accept();
                break;
            case BattleStep.Forecast:
                Attack();
                break;
            case BattleStep.EndingTurn:
                if (_endTurnNotice!.TakesButton())
                {
                    EndTurn();
                }

                break;
            case BattleStep.Over:
                OpenEndMenu();
                break;
        }
    }

    private void Cancel()
    {
        switch (Step)
        {
            case BattleStep.Busy:
                Playback.Hurry();
                break;
            case BattleStep.Free:
                break;
            case BattleStep.EndingTurn:
                if (_endTurnNotice!.TakesButton())
                {
                    KeepTurn();
                }

                break;
            case BattleStep.Over:
                OpenEndMenu();
                break;
            default:
                var isCanceling = Step == BattleStep.Looking || (Step == BattleStep.Menu && _clickMenu is null)
                    || (Step == BattleStep.Moving && !IsInCanto);
                if (Step == BattleStep.Forecast)
                {
                    this.Sound("map-cursor");
                }

                _goBack();
                // After going back, because a menu that opens again would take its place.
                if (isCanceling)
                {
                    this.Sound("cancel");
                }

                break;
        }
    }

    /// <summary>The windows take the clicks that fall on them, so this is on the map or on one of its bars.</summary>
    private void Click(Vector2I? place)
    {
        if (place is not { } tile)
        {
            // A bar has nothing to choose, but a click away from a window goes back.
            if (Step is not (BattleStep.Free or BattleStep.Moving))
            {
                Cancel();
            }

            return;
        }

        switch (Step)
        {
            case BattleStep.Menu when _clickMenu is not null:
                _clickMenu(tile);
                break;
            case BattleStep.Menu:
            case BattleStep.Town:
            case BattleStep.Sheet:
            case BattleStep.Units:
            case BattleStep.Saves:
            case BattleStep.Controls:
            case BattleStep.EndingTurn:
                Cancel();
                break;
            case BattleStep.Forecast:
                ClickInForecast(TileOf(tile));
                break;
            case BattleStep.Busy:
                Playback.Hurry();
                break;
            case BattleStep.Over when State.Outcome != BattleOutcome.Won:
                // The end of the game covers the map, so no tile was chosen.
                Accept();
                break;
            default:
                _map.Cursor.PlaceAt(tile);
                Accept();
                break;
        }
    }

    /// <summary>Gives the player the cursor, with nobody chosen, unless the battle has ended.</summary>
    private void Release()
    {
        CloseWindows();
        _choices = null;
        _map.Range.Clear();
        _danger = State.Outcome == BattleOutcome.Undecided ? State : null;
        if (State.Outcome == BattleOutcome.Won && !_isEndTold)
        {
            _isEndTold = true;
            Run(async () =>
            {
                await Playback.LetRead();
                OpenEndMenu();
            });
            return;
        }

        // Not before the first order, so that a turn in which nobody can act does not go by unseen.
        if (_settings.EndsTurnAlone && _hasGivenOrder && !_keepsTurn
            && State.Outcome == BattleOutcome.Undecided && !TurnEnd.IsAnyoneLeft(State))
        {
            if (_settings.EndDelay == 0)
            {
                EndTurn();
            }
            else
            {
                OpenEndTurnNotice();
            }

            return;
        }

        Enter(State.Outcome == BattleOutcome.Undecided ? BattleStep.Free : BattleStep.Over, () => { });
    }

    /// <summary>Tells that the turn is about to end. If the player cancels that, only the menu ends it.</summary>
    private void OpenEndTurnNotice()
    {
        _endTurnNotice = new EndTurnNotice(_settings.EndDelay, KeepTurn);
        _map.Interface.AddChild(_endTurnNotice);
        Enter(BattleStep.EndingTurn, KeepTurn);
    }

    private void KeepTurn()
    {
        this.Sound("cancel");
        _keepsTurn = true;
        Release();
    }

    private void Choose(Tile tile)
    {
        if (State.UnitAt(tile) is not { } unit)
        {
            if (Castles.IsAtHome(State, tile, ChapterData.PlayerArmy))
            {
                this.Sound("menu-open");
                OpenCastle(null);
            }
            else
            {
                OpenMapMenu();
            }
        }
        else if (UnitChoices.CanAct(State, unit))
        {
            this.Sound("confirm");
            StartMoving(unit.Id);
        }
        else if (CanLookAt(unit))
        {
            this.Sound("confirm");
            LookAt(unit.Id);
        }
    }

    private bool CanLookAt(BattleUnit unit) => unit.Army != State.ActiveArmy && unit.Status != UnitStatus.Sleep;

    /// <summary>Takes the cursor to the next unit that can still act, or to the one before with -1. See <see cref="ReadyStops"/>.</summary>
    private void JumpToUnit(int step)
    {
        if (Step != BattleStep.Free || ReadyStops.NextTo(State, CursorTile, _lastStop, step) is not { } stop)
        {
            return;
        }

        _lastStop = stop.Id;
        // Otherwise the mouse would take the cursor back.
        _map.Camera.ReleaseMouse();
        _map.Cursor.PlaceAt(VectorOf(stop.Tile));
        this.Sound("map-cursor");
    }

    /// <summary>Shows the range of a unit that is not the player's to move.</summary>
    private void LookAt(int unitId)
    {
        CloseWindows();
        _unitId = unitId;
        _danger = State;
        var range = _session.RangeOf(unitId);
        _map.Range.ShowRange(range, range.CanStopAt, State.Map.Width, State.Map.Height);
        Enter(BattleStep.Looking, Release);
    }

    private void StartMoving(int unitId) => StartMoving(unitId, goesOut: false, Release);

    /// <param name="goesOut">Whether it leaves its post at the gate of a castle.</param>
    /// <param name="leave">What to do if the player does not want to give it an order after all.</param>
    private void StartMoving(int unitId, bool goesOut, Action leave)
    {
        CloseWindows();
        // Here too, because a unit that cannot move goes straight to its menu.
        this.Audio()?.LeaveCastle();
        (_unitId, _goesOut, _leaveUnit) = (unitId, goesOut, leave);
        _lastStop = unitId;
        _choices = _session.ChoicesOf(unitId, goesOut);
        _destination = _choices.Start;
        if (!_map.Units.Has(unitId))
        {
            _map.Units.Add(Unit with { InsideCastle = null }, Allegiance.Own);
        }

        _map.Units.Of(unitId).PlaceAt(VectorOf(_choices.Start));
        _map.Cursor.PlaceAt(VectorOf(_choices.Start));
        if (!_choices.Range.CanMove)
        {
            // As in the original, it does not ask where to go. After attacking, it cannot be undone either.
            _map.Range.Clear();
            OpenUnitMenu();
            return;
        }

        _map.Range.ShowRange(_choices.Range, _choices.CanEndAt, State.Map.Width, State.Map.Height);
        // Wherever it goes, it no longer closes the way where it is now.
        _danger = State.WithAllUnits(State.AllUnits.Where(unit => unit.Id != unitId));
        _routeEnd = null;
        Enter(BattleStep.Moving, IsInCanto ? StayInPlace : LeaveUnit);
    }

    private void StartAgain() => StartMoving(_unitId, _goesOut, _leaveUnit);

    /// <summary>Puts the unit back where the battle has it, which may be inside the castle, and goes back.</summary>
    private void LeaveUnit()
    {
        if (Unit.InsideCastle is null)
        {
            _map.Units.Of(_unitId).PlaceAt(VectorOf(Unit.Position));
        }
        else
        {
            _map.Units.Remove(_unitId);
        }

        _map.Range.Clear();
        _leaveUnit();
    }

    /// <summary>Whether the unit has attacked and is making its second move, which it must finish.</summary>
    private bool IsInCanto => Unit.CantoMovement is not null;

    private void StayInPlace() => GoTo(_choices!.Start);

    private void ShowRoute()
    {
        if (_map.Cursor.Tile == _routeEnd)
        {
            return;
        }

        _routeEnd = _map.Cursor.Tile;
        var end = _choices!.CanEndAt(CursorTile) ? CursorTile
            : AttacksOn(CursorTile).FirstOrDefault()?.Destination ?? HealsOn(CursorTile).FirstOrDefault()?.Destination;
        ShowRouteTo(end);
    }

    private void ShowRouteTo(Tile? end) =>
        _map.Range.ShowRoute(end is { } tile ? [_choices!.Start, .. _choices.Range.PathTo(tile)] : []);

    private IReadOnlyList<AttackChoice> AttacksOn(Tile tile) =>
        State.UnitAt(tile) is { } target && target.Id != _unitId ? _choices!.AttacksOn(target.Id) : [];

    private IReadOnlyList<HealChoice> HealsOn(Tile tile) =>
        State.UnitAt(tile) is { } target && target.Id != _unitId ? _choices!.HealsOn(target.Id) : [];

    private void GoTo(Tile tile)
    {
        if (_choices!.CanEndAt(tile))
        {
            this.Sound("accept");
            _destination = tile;
            _map.Range.Clear();
            Run(async () =>
            {
                await Playback.Walk(Unit, _choices.Range.PathTo(tile));
                OpenUnitMenu();
            });
        }
        else if (AttacksOn(tile) is { Count: > 0 } attacks)
        {
            this.Sound("accept");
            OpenForecast(attacks, attacks[0], isDirect: true, StartAgain);
        }
        else if (HealsOn(tile) is { Count: > 0 } heals)
        {
            this.Sound("accept");
            ConfirmHeal(heals);
        }
        else
        {
            this.Sound("invalid");
        }
    }

    private void OpenUnitMenu()
    {
        this.Sound("menu-open");
        _danger = _session.With(_unitId, _destination);
        var attacks = _choices!.AttacksFrom(_destination);
        List<Choice> choices = [];
        var talks = _session.TalkTargetsFrom(_choices, _destination);
        var talk = new Choice("Talk", () => OpenTalks(talks));
        // As in the original, a conversation of the chapter goes first, and one that only the unit wants goes further down.
        var isOfChapter = talks.Any(target => target.Character.Id != Unit.TalkTargetId);
        if (isOfChapter)
        {
            choices.Add(talk);
        }

        foreach (var (name, isAssault) in new[] { ("Assault", true), ("Attack", false) })
        {
            var some = attacks.Where(attack => attack.IsAssault == isAssault).ToArray();
            if (some.Length > 0)
            {
                choices.Add(new Choice(name, () => OpenWeapons(some)));
            }
        }

        var heals = _choices.HealsFrom(_destination);
        if (!heals.IsEmpty)
        {
            choices.Add(new Choice("Staff", () => OpenStaves(heals)));
        }

        // In the original's order, where who guards the castle has going in at the end.
        var actions = _choices.PlaceActionsAt(_destination).Select(ChoiceOf).ToArray();
        var isGuarding = !_goesOut && State.IsGuarding(Unit) && _destination == Unit.Position;
        if (!isGuarding)
        {
            choices.AddRange(actions);
        }

        if (isGuarding && UnitChoices.CanLeavePost(State, Unit))
        {
            choices.Add(new Choice("Sortie", () => StartMoving(_unitId, goesOut: true, () => StartMoving(_unitId))));
        }

        if (!isOfChapter && talks.Count > 0)
        {
            choices.Add(talk);
        }

        if (_choices.CanWaitAt(_destination))
        {
            choices.Add(new Choice("Wait", () => Send(new WaitOrder(_unitId, _destination))));
        }

        if (_choices.GiftTargetsFrom(_destination) is { IsEmpty: false } targets)
        {
            choices.Add(new Choice("Give", () => OpenGifts(targets)));
        }

        AddEquip(choices, _destination, () =>
        {
            // What it can attack comes in another order with another weapon.
            _choices = _session.ChoicesOf(_unitId, _goesOut);
            OpenUnitMenu();
        });
        if (isGuarding)
        {
            choices.AddRange(actions);
        }

        OpenMenu(new ChoiceMenu(choices), VectorOf(_destination), UndoMove, attacks, TargetsOf(heals));
    }

    /// <summary>Adds changing the weapon, if the unit has more than one to choose from.</summary>
    /// <param name="tile">Where the unit is shown, which the battle may not know yet.</param>
    /// <param name="reopen">Opens the menu of those choices again, whether it changes or not.</param>
    private void AddEquip(List<Choice> choices, Tile tile, Action reopen)
    {
        if (_session.WeaponsToEquip(_unitId) is not { Count: > 0 } slots)
        {
            return;
        }

        choices.Add(new Choice("Equip", () => OpenWeapons(slots, tile, Equip, reopen)));

        void Equip(int slot)
        {
            // It is an order of its own, so, as in the original, undoing the move does not give the other weapon back.
            _session.Execute(new EquipOrder(_unitId, slot));
            reopen();
        }
    }

    /// <summary>Asks with whom the unit talks, with the cursor on each one.</summary>
    private void OpenTalks(IReadOnlyList<BattleUnit> targets)
    {
        var menu = new ChoiceMenu(
            [.. targets.Select(target => new Choice(Names.Of(target), () => Send(new TalkOrder(_unitId, _destination, target.Id))))]);
        OpenTargets(menu, [.. targets.Select(target => VectorOf(target.Position))], OpenUnitMenu);
    }

    /// <summary>Asks to whom the unit gives its gold, with the cursor on each one.</summary>
    private void OpenGifts(IReadOnlyList<BattleUnit> targets)
    {
        var menu = new ChoiceMenu([.. targets.Select(target => ChoiceToGive(Unit, target, _destination, Continue))]);
        OpenTargets(menu, [.. targets.Select(target => VectorOf(target.Position))], OpenUnitMenu);
    }

    /// <summary>
    /// Opens a list of units, with the cursor on the marked one. A click on one on the map marks it, and a second one chooses it.
    /// </summary>
    /// <param name="tiles">Of each one of the list.</param>
    private void OpenTargets(ChoiceMenu menu, IReadOnlyList<Vector2I> tiles, Action goBack)
    {
        OpenMenu(menu, VectorOf(_destination), GoBack, uncovered: tiles);
        menu.CursorSound = "map-cursor";
        menu.Changed += ShowTarget;
        ShowTarget();
        _clickMenu = tile =>
        {
            var index = tiles.ToList().IndexOf(tile);
            if (index < 0)
            {
                GoBack();
            }
            else if (index == menu.Selected)
            {
                menu.Choose();
            }
            else
            {
                menu.Select(index);
            }
        };

        void ShowTarget() => _map.Cursor.PlaceAt(tiles[menu.Selected]);

        void GoBack()
        {
            this.Sound("map-cursor");
            _map.Cursor.PlaceAt(VectorOf(_destination));
            goBack();
        }
    }

    /// <summary>Asks with which staff to heal, and then whom.</summary>
    private void OpenStaves(IReadOnlyList<HealChoice> heals) => OpenMenu(
        MenuOfStaves(Unit, heals, some => OpenTargets(
            new ChoiceMenu([.. some.Select(heal => ChoiceToHeal(Unit, heal, Continue))]),
            TargetsOf(some),
            () => OpenStaves(heals))),
        VectorOf(_destination),
        OpenUnitMenu,
        uncovered: TargetsOf(heals));

    private Vector2I[] TargetsOf(IEnumerable<HealChoice> heals) => [.. heals.Select(heal => VectorOf(State.Unit(heal.TargetId).Position))];

    /// <param name="choose">Takes what can be done with the staff chosen.</param>
    private static ChoiceMenu MenuOfStaves(BattleUnit unit, IEnumerable<HealChoice> heals, Action<IReadOnlyList<HealChoice>> choose) =>
        new(
        [
            .. heals.GroupBy(heal => heal.Slot).Select(some => new Choice(
                Names.Of(unit.Inventory[some.Key].Item),
                () => choose([.. some]),
                unit.Inventory[some.Key].UsesLeft?.ToString())),
        ]);

    /// <param name="next">What to do after healing.</param>
    /// <param name="name">The target's, unless something else tells the choices apart.</param>
    private Choice ChoiceToHeal(BattleUnit unit, HealChoice heal, Action next, string? name = null)
    {
        var target = State.Unit(heal.TargetId);
        return new Choice(
            name ?? Names.Of(target),
            () => Send(new HealOrder(unit.Id, heal.Destination, heal.Slot, target.Id), next),
            $"HP {target.Hp} → {heal.HpAfter}");
    }

    /// <summary>
    /// Asks to confirm that the unit goes and heals someone. A click on who it heals confirms it too, and one on another who can be
    /// healed changes to it.
    /// </summary>
    /// <param name="heals">One for each staff, all on the same target.</param>
    private void ConfirmHeal(IReadOnlyList<HealChoice> heals)
    {
        var target = VectorOf(State.Unit(heals[0].TargetId).Position);
        var menu = new ChoiceMenu(
            [.. heals.Select(heal => ChoiceToHeal(Unit, heal, Continue, Names.Of(Unit.Inventory[heal.Slot].Item)))]);
        // Those to whom a click can change stay in sight.
        var others = State.Units.Select(unit => unit.Position).Where(tile => HealsOn(tile).Count > 0);
        OpenMenu(menu, target, StartAgain, uncovered: [.. heals.Select(heal => heal.Destination).Concat(others).Select(VectorOf)]);
        _map.Cursor.PlaceAt(target);
        menu.Changed += ShowWay;
        ShowWay();
        _clickMenu = tile =>
        {
            if (tile == target)
            {
                menu.Choose();
            }
            else if (HealsOn(TileOf(tile)) is { Count: > 0 } changed)
            {
                ConfirmHeal(changed);
            }
            else
            {
                StartAgain();
            }
        };

        void ShowWay() => ShowGoing(heals[menu.Selected].Destination);
    }

    /// <summary>Shows the way to a tile, and the unit there.</summary>
    private void ShowGoing(Tile destination)
    {
        ShowRouteTo(destination);
        _map.Units.HideGhost();
        if (destination != _choices!.Start)
        {
            _map.Units.ShowGhost(_unitId, VectorOf(destination));
        }
    }

    /// <param name="next">What to do after giving it.</param>
    private Choice ChoiceToGive(BattleUnit unit, BattleUnit target, Tile from, Action next) => new(
        Names.Of(target),
        () => Send(new GiveGoldOrder(unit.Id, from, target.Id), next),
        $"{Gifts.AmountFor(unit, target)} gold");

    private Choice ChoiceOf(PlaceAction action)
    {
        Order order = action switch
        {
            PlaceAction.Enter => new EnterCastleOrder(_unitId, _destination),
            PlaceAction.VisitCastle => new VisitCastleOrder(_unitId, _destination),
            PlaceAction.Seize => new SeizeOrder(_unitId, _destination),
            PlaceAction.Visit => new VisitVillageOrder(_unitId, _destination),
            PlaceAction.Guard => new GuardCastleOrder(_unitId, _destination),
            _ => throw new NotSupportedException($"The unit's menu does not have {action} yet."),
        };
        // As in the original, undoing it leaves the unit where it was chosen, or goes on with it if it was already going somewhere.
        Action undoGuard = Unit.InsideCastle is null && !IsInCanto ? LeaveUnit : StartAgain;
        return new Choice(
            // The original says the same for any castle.
            action == PlaceAction.VisitCastle ? "Enter" : action.ToString(),
            action == PlaceAction.Guard ? () => ConfirmGuard((GuardCastleOrder)order, _destination, undoGuard) : () => Send(order));
    }

    /// <summary>
    /// As in the original, the unit takes its place, but it does not guard until the player says that it waits there. Until then
    /// it can be undone.
    /// </summary>
    /// <param name="gate">Of the castle.</param>
    private void ConfirmGuard(GuardCastleOrder order, Tile gate, Action goBack)
    {
        var post = gate with { Y = gate.Y - BattleState.GateDistance };
        _map.Units.Of(_unitId).PlaceAt(VectorOf(post));
        _danger = _session.With(_unitId, post);
        List<Choice> choices = [new Choice("Wait", Confirm)];
        AddEquip(choices, post, () => ConfirmGuard(order, gate, goBack));
        OpenMenu(new ChoiceMenu(choices), VectorOf(post), goBack);

        void Confirm()
        {
            // It already walked, so what happened is shown from where the order takes it: the gate, or its place from inside.
            _map.Units.Of(_unitId).PlaceAt(VectorOf(order.Destination));
            Send(order);
        }
    }

    /// <summary>Shows who is inside the home castle.</summary>
    /// <param name="selected">The unit marked at first, or null for the first one that can do something.</param>
    /// <param name="seat">The seat marked at first, whoever is there.</param>
    private void OpenCastle(int? selected = null, int? seat = null)
    {
        var home = State.Armies[ChapterData.PlayerArmy].HomeCastle;
        var inside = State.UnitsInside
            .Where(unit => unit.InsideCastle == home)
            .Select(unit => (Unit: unit, Seat: SeatOf(unit)))
            .OrderBy(guest => guest.Seat)
            .ToArray();
        var first = Math.Max(
            0,
            Array.FindIndex(inside, guest => selected is { } id ? guest.Unit.Id == id : Castles.CanActInside(State, guest.Unit)));
        (_choices, _danger) = (null, null);
        this.Audio()?.Courtyard();
        if (_settings.CastleView == CastleView.Window)
        {
            OpenCastleWindow([.. inside.Select(guest => guest.Unit)], first);
            return;
        }

        CloseWindows();
        _castle = new CastleScreen(
            inside.Select(guest => new CastleGuest(
                Names.Of(guest.Unit),
                HpOf(guest.Unit),
                guest.Seat,
                _map.Units.PictureOf(guest.Unit, Allegiance.Own),
                ProblemInside(guest.Unit),
                CommandsInside(guest.Unit),
                () => OpenSheetInside(guest.Unit.Id))),
            seat ?? (inside.Length > 0 ? inside[first].Seat : 0),
            () => _map.Units.Frame,
            Release);
        _map.Interface.AddChild(_castle);
        Enter(BattleStep.Castle, _castle.GoBack);
    }

    private void OpenCastleWindow(IReadOnlyList<BattleUnit> inside, int selected)
    {
        var gate = VectorOf(State.HomeGateOf(ChapterData.PlayerArmy)!.Value);
        Choice[] choices = inside.Count == 0
            ? [new Choice("Nobody is inside", Release)]
            : [.. inside.Select(unit => new Choice(Names.Of(unit), () => OpenCommands(unit), HpOf(unit), Note: ProblemInside(unit), OpenSheet: () => OpenSheetInside(unit.Id)))];
        var list = new ChoiceMenu(choices, selected);
        OpenMenu(list, gate, Release);
        list.Changed += () =>
        {
            // The mouse went for someone else, so the commands that are open are no longer the right ones.
            if (list.IsBehind)
            {
                OpenCastle(inside[list.Selected].Id);
            }
        };

        void OpenCommands(BattleUnit unit)
        {
            // It may be another list, if it was opened again.
            var behind = _menu!;
            behind.IsBehind = true;
            (_menuBehind, _menu) = (behind, new ChoiceMenu(CommandsInside(unit)));
            _map.Interface.AddChild(_menu);
            Place(_menu, menu => menu.PlaceBeside(behind.GetRect()));
            Enter(BattleStep.Menu, () => OpenCastle(unit.Id));
        }
    }

    private void GuardFromInside(BattleUnit unit)
    {
        // As in the original, it counts as chosen, unlike whoever heals inside.
        _unitId = unit.Id;
        _lastStop = unit.Id;
        _leaveUnit = () => OpenCastle(unit.Id);
        this.Audio()?.LeaveCastle();
        _map.Units.Add(unit with { InsideCastle = null }, Allegiance.Own);
        ConfirmGuard(
            new GuardCastleOrder(unit.Id, unit.Position with { Y = unit.Position.Y - BattleState.GateDistance }), unit.Position, LeaveUnit);
    }

    private static string HpOf(BattleUnit unit) => $"HP {unit.Hp}/{UnitStats.MaxHp(unit)}";

    /// <summary>Returns why a unit inside the castle cannot be given orders, or null if it can.</summary>
    private string? ProblemInside(BattleUnit unit) => Castles.CanActInside(State, unit) ? null
        : unit.HasActed ? $"{Names.Of(unit)} has already acted this turn"
        : unit.Status == UnitStatus.Sleep ? $"{Names.Of(unit)} is asleep"
        : $"{Names.Of(unit)} cannot act now";

    private IReadOnlyList<Choice> CommandsInside(BattleUnit unit)
    {
        // The original only has a button for it, which a mouse does not.
        var sheet = new Choice("Status", () => OpenSheetInside(unit.Id));
        if (!Castles.CanActInside(State, unit))
        {
            return [sheet];
        }

        var castle = State.Locations.Single(place => place.Id == unit.InsideCastle);
        return
        [
            new Choice("Town", () => OpenTown(unit.Id, () => OpenCastle(unit.Id))),
            new Choice(
                "Sortie",
                () => StartMoving(unit.Id, goesOut: false, () => OpenCastle(unit.Id)),
                Problem: UnitChoices.CanAct(State, unit) ? null : $"{Names.Of(State.UnitAt(unit.Position)!)} is at the gate"),
            new Choice(
                "Guard",
                () => GuardFromInside(unit),
                Problem: State.GuardOf(castle) is { } guard ? $"{Names.Of(guard)} already guards the castle" : null),
            new Choice(
                "Staff",
                () => OpenStavesInside(unit),
                Problem: _session.HealsInside(unit).Count > 0 ? null
                    : _session.CanHeal(unit) ? "Nobody else inside is hurt"
                    : _session.CanHeal(unit with { Status = UnitStatus.Healthy }) ? $"{Names.Of(unit)} is silenced"
                    : $"{Names.Of(unit)} has no staff to heal with"),
            new Choice(
                "Give",
                () => OpenGiftsInside(unit),
                Problem: !Gifts.TargetsInside(State, unit).IsEmpty ? null
                    : unit.Gold == 0 ? $"{Names.Of(unit)} has no gold"
                    : $"{Names.Of(unit)} has nobody inside to give gold to"),
            sheet,
        ];
    }

    private void OpenGiftsInside(BattleUnit unit)
    {
        Action goBack = () => OpenCastle(unit.Id);
        var targets = Gifts.TargetsInside(State, unit).OrderBy(SeatOf);
        OpenMenuInside(new ChoiceMenu([.. targets.Select(target => ChoiceToGive(unit, target, unit.Position, goBack))]), unit, goBack);
    }

    private void OpenStavesInside(BattleUnit unit)
    {
        Action leave = () => OpenCastle(unit.Id);
        OpenMenuInside(MenuOfStaves(unit, _session.HealsInside(unit), OpenTargetsInside), unit, leave);

        void OpenTargetsInside(IReadOnlyList<HealChoice> heals)
        {
            var choices = heals.OrderBy(heal => SeatOf(State.Unit(heal.TargetId))).Select(heal => ChoiceToHeal(unit, heal, leave));
            OpenMenuInside(new ChoiceMenu([.. choices]), unit, () => OpenStavesInside(unit));
        }
    }

    private int SeatOf(BattleUnit unit) => CastleSeatData.SeatOf(_session.CastleSeats, unit.Character.GenerationId ?? 0);

    /// <summary>Opens a menu that comes out of a command inside the castle, in place of any other.</summary>
    private void OpenMenuInside(ChoiceMenu menu, BattleUnit unit, Action goBack)
    {
        if (_castle is null)
        {
            OpenMenu(menu, VectorOf(unit.Position), goBack);
            return;
        }

        // The castle stays behind, and a click on it goes back.
        _castle.MouseBehaviorRecursive = Control.MouseBehaviorRecursiveEnum.Disabled;
        Close(_menu);
        _menu = menu;
        // The units are drawn over what comes after them otherwise.
        menu.ZIndex = 1000;
        _map.Interface.AddChild(menu);
        var castle = _castle;
        Place(menu, menu => menu.PlaceAt(castle.CommandArea.Position - new Vector2(0, menu.GetCombinedMinimumSize().Y + 8)));
        Enter(BattleStep.Menu, goBack);
    }

    /// <param name="leave">What to do after leaving the town.</param>
    private void OpenTown(int unitId, Action leave)
    {
        CloseWindows();
        var unit = State.Unit(unitId);
        this.Audio()?.Town(State.Locations.Single(place => place.Id == (unit.InsideCastle ?? unit.VisitedCastle)).TownSong!.Value);
        _town = new TownScreen(
            _session, unitId, _map.Units.PictureOf(unit, _session.SideOf(unit)), () => _map.Units.Frame, Trade, leave);
        _map.Interface.AddChild(_town);
        Enter(BattleStep.Town, _town.GoBack);

        void Trade(Order order)
        {
            _session.Execute(order);
            _map.Units.Update(State);
        }
    }

    /// <summary>Shows the sheet of whoever is marked, on the map or inside the castle, or closes the one that is open.</summary>
    private void OpenOrCloseSheet()
    {
        switch (Step)
        {
            case BattleStep.Free:
            case BattleStep.Looking:
                if (State.UnitAt(CursorTile) is { } unit)
                {
                    // The range may be that of another one, because the cursor goes on moving.
                    var looked = _unitId;
                    OpenSheet(unit.Id, Step == BattleStep.Free ? Release : () => LookAt(looked));
                }

                break;
            case BattleStep.Castle:
                _castle!.OpenSheet();
                break;
            case BattleStep.Units:
                _list!.OpenSheet();
                break;
            case BattleStep.Menu:
                _menu!.OpenSheet();
                break;
            case BattleStep.Sheet:
                _goBack();
                break;
        }
    }

    private void OpenSheetInside(int unitId) => OpenSheet(unitId, () => OpenCastle(unitId));

    /// <param name="goBack">Shows what was there before.</param>
    private void OpenSheet(int unitId, Action goBack)
    {
        this.Sound("confirm");
        CloseWindows();
        _map.Range.Clear();
        void CloseSheet()
        {
            this.Sound("cancel");
            goBack();
        }

        _sheet = new UnitSheetScreen(_session, _map.Units, _portraits, unitId, CloseSheet);
        _map.Interface.AddChild(_sheet);
        Enter(BattleStep.Sheet, CloseSheet);
    }

    private void UndoMove()
    {
        if (_choices!.Range.CanMove)
        {
            StartAgain();
        }
        else if (!IsInCanto)
        {
            LeaveUnit();
        }
    }

    /// <summary>After attacking, a unit that cannot move has to choose something. See <see cref="UndoMove"/>.</summary>
    private bool CanGoBackFromMenu => _goBack != UndoMove || _choices!.Range.CanMove || !IsInCanto;

    /// <summary>Asks with which weapon to attack.</summary>
    private void OpenWeapons(IReadOnlyList<AttackChoice> attacks) => OpenWeapons(
        [.. attacks.Select(attack => attack.Slot).Distinct()],
        _destination,
        slot => OpenForecast(attacks, attacks.First(attack => attack.Slot == slot), isDirect: false, OpenUnitMenu),
        OpenUnitMenu,
        attacks);

    /// <summary>Opens a list of weapons, with what each one gives the unit.</summary>
    /// <param name="slots">Their places in the inventory. They are compared with the first one.</param>
    /// <param name="tile">Where the unit is shown.</param>
    /// <param name="attacks">See <see cref="OpenMenu"/>.</param>
    private void OpenWeapons(
        IReadOnlyList<int> slots, Tile tile, Action<int> choose, Action goBack, IReadOnlyList<AttackChoice>? attacks = null)
    {
        var menu = new ChoiceMenu(
        [
            .. slots.Select(slot => new Choice(
                Names.Of(Unit.Inventory[slot].Item),
                () => choose(slot),
                Unit.Inventory[slot].UsesLeft?.ToString())),
        ]);
        OpenMenu(menu, VectorOf(tile), goBack, attacks);

        var there = _session.With(_unitId, tile);
        var numbers = slots.Select(slot => _session.Forecaster.WeaponNumbersOf(there, _unitId, slot)).ToArray();
        var window = new WeaponWindow { CustomMinimumSize = new Vector2(menu.Size.X, 0) };
        _weaponWindow = window;
        _map.Interface.AddChild(window);
        menu.Changed += ShowNumbers;
        ShowNumbers();
        Place(window, PlaceNumbers);

        // Below the menu, or above if there is no room.
        void PlaceNumbers(WeaponWindow window)
        {
            var below = menu.Position + new Vector2(0, menu.Size.Y + 8);
            var height = window.GetCombinedMinimumSize().Y;
            var fits = below.Y + height + GameWindow.EdgeDistance <= window.Room().Y;
            window.PlaceAt(fits ? below : menu.Position - new Vector2(0, height + 8));
        }

        void ShowNumbers() => window.Show(numbers[menu.Selected], numbers[0]);
    }

    /// <param name="attacks">The ones to choose from.</param>
    /// <param name="attack">The one shown at first.</param>
    /// <param name="isDirect">
    /// Whether the enemy was chosen right away. Then all of them are on it, each from its own tile. If not, all of them are from the
    /// tile where the unit already is.
    /// </param>
    private void OpenForecast(IReadOnlyList<AttackChoice> attacks, AttackChoice attack, bool isDirect, Action goBack)
    {
        // If it was open, the player has changed the enemy.
        var place = _forecast?.Place;
        CloseWindows();
        (_attacks, _isDirect) = (attacks, isDirect);
        _forecast = new ForecastWindow(Attack, () => _goBack(), ChangeWeapon) { Place = place };
        _map.Interface.AddChild(_forecast);
        Enter(BattleStep.Forecast, goBack);
        ChooseAttack(attack);
        // The letters can have another size in another screen, so its columns do too.
        Place(_forecast, _ => ShowForecast());
    }

    private void PlaceForecast(ForecastWindow forecast)
    {
        var target = VectorOf(State.Unit(_attack.TargetId).Position);
        // It also brings the camera, because a smaller screen may have left them out.
        _map.Cursor.PlaceAt(target);
        forecast.PlaceAway(
            _map.BodyOf(target),
            _map.BodyOf(VectorOf(_attack.Destination)),
            [.. AttacksOnTarget.Select(attack => _map.BodyOf(VectorOf(attack.Destination)))]);
    }

    /// <summary>The attacks on the target shown, one for each weapon that reaches it.</summary>
    private AttackChoice[] AttacksOnTarget => [.. _attacks.Where(attack => attack.TargetId == _attack.TargetId)];

    /// <summary>The attacks with the weapon shown, one for each target that it reaches.</summary>
    private AttackChoice[] AttacksWithWeapon => [.. _attacks.Where(attack => attack.Slot == _attack.Slot)];

    /// <summary>Changes to the next weapon that reaches the same target, or to the one before with -1.</summary>
    private void ChangeWeapon(int step) => ChangeAttack(AttacksOnTarget, step);

    /// <summary>Changes to the next target that the same weapon reaches, or to the one before with -1.</summary>
    private void ChangeTarget(int step) => ChangeAttack(AttacksWithWeapon, step);

    private void ChangeAttack(AttackChoice[] attacks, int step)
    {
        if (attacks.Length > 1)
        {
            this.Sound("map-cursor");
            ShowAttack(attacks[Mathf.PosMod(Array.IndexOf(attacks, _attack) + step, attacks.Length)]);
        }
    }

    private void ShowAttack(AttackChoice attack)
    {
        ChooseAttack(attack);
        ShowForecast();
    }

    private void ChooseAttack(AttackChoice attack)
    {
        _attack = attack;
        if (_isDirect)
        {
            ShowGoing(attack.Destination);
        }
    }

    private void ShowForecast()
    {
        var there = _session.With(_unitId, _attack.Destination);
        _forecast!.Show(
            _session.ForecastOf(_unitId, _attack),
            there.Unit(_unitId),
            there.Unit(_attack.TargetId),
            _settings,
            canChangeWeapon: AttacksOnTarget.Length > 1);
        PlaceForecast(_forecast);
    }

    /// <summary>A second click on the target attacks. One on another target changes to it, and one elsewhere goes back.</summary>
    private void ClickInForecast(Tile tile)
    {
        var target = State.UnitAt(tile)?.Id;
        if (target == _attack.TargetId)
        {
            Attack();
        }
        else if (AttacksWithWeapon.FirstOrDefault(attack => attack.TargetId == target) is { } other)
        {
            this.Sound("map-cursor");
            ShowAttack(other);
        }
        else if (_isDirect && AttacksOn(tile) is { Count: > 0 } attacks)
        {
            this.Sound("map-cursor");
            OpenForecast(attacks, attacks[0], isDirect: true, _goBack);
        }
        else
        {
            this.Sound("map-cursor");
            _goBack();
        }
    }

    private void Attack()
    {
        this.Sound("accept");
        Send(new AttackOrder(_unitId, _attack.Destination, _attack.Slot, _attack.TargetId, _attack.IsAssault));
    }

    /// <summary>As in the original, the same button leaves a conversation.</summary>
    private void OpenMapMenuOrSkip()
    {
        if (Step == BattleStep.Busy)
        {
            Playback.Scene.SkipConversation();
        }
        else if (Step == BattleStep.Free)
        {
            OpenMapMenu();
        }
        else if (Step == BattleStep.Over)
        {
            OpenEndMenu();
        }
        else if (Step == BattleStep.Castle && !_castle!.IsChoosingCommand)
        {
            // The original has it here too, but not while choosing a command.
            var selected = _castle.Seat;
            OpenMapMenu(() => OpenCastle(seat: selected));
        }
    }

    private void OpenMapMenu() => OpenMapMenu(Release);

    /// <param name="goBack">What to do if nothing is chosen.</param>
    /// <param name="selected">The place of the one marked at first.</param>
    private void OpenMapMenu(Action goBack, int selected = 0)
    {
        this.Sound("menu-open");
        var tile = _map.Cursor.Tile;
        // In the original's order, which has nothing about the controls or to go back to the title. It also has the
        // items, the data and the skills, and it does not show saving when it cannot be done.
        Choice[] clear = _marks.IsEmpty ? [] :
        [
            new Choice("Clear marks", () =>
            {
                ClearMarks();
                goBack();
            }),
        ];
        OpenMenu(
            new ChoiceMenu(
            [
                new Choice("Units", () => OpenUnits(goBack)),
                new Choice("Options", () => OpenOptions(tile, 0, () => OpenMapMenu(goBack, 1))),
                new Choice("Controls", () => OpenControls(() => OpenMapMenu(goBack, 2))),
                // Only while there are some, so that otherwise the menu is as always.
                .. clear,
                new Choice("Save", () => OpenSaves(goBack), Problem: State.CanSave ? null : "Saving is only possible before anyone acts"),
                new Choice("End turn", EndTurn),
                new Choice("Return to title", () => LeaveBattle(tile, () => OpenMapMenu(goBack))),
            ],
            selected),
            tile,
            goBack);
    }

    /// <summary>There is nothing else to do once the battle has ended.</summary>
    private void OpenEndMenu()
    {
        if (State.Outcome != BattleOutcome.Won)
        {
            // As in the original, only once it is seen. Whoever is hurrying the last phase would leave without seeing it.
            if (_map.Interface.GetChildren().OfType<GameOverScreen>().Any(end => !end.IsSeen))
            {
                return;
            }

            // Below its letters.
            Open(new ChoiceMenu([new Choice("Return to title", _map.Leave)]), 0.75f);
            return;
        }

        Open(EndingMenu.Create(_map.Leave), 0.5f);

        void Open(ChoiceMenu menu, float height)
        {
            CloseWindows();
            _menu = menu;
            _map.Interface.AddChild(menu);
            Place(menu, menu => menu.PlaceAt((menu.Room() - menu.GetCombinedMinimumSize()) * new Vector2(0.5f, height)));
            Enter(BattleStep.Menu, Release);
        }
    }

    /// <summary>Goes back to the title, and asks first if something would be lost.</summary>
    /// <param name="goBack">What to do if the player stays.</param>
    private void LeaveBattle(Vector2I tile, Action goBack)
    {
        if (ReferenceEquals(State, _kept))
        {
            _map.Leave();
            return;
        }

        OpenMenu(
            new ChoiceMenu(
                [new Choice("Keep playing", goBack), new Choice("Return to title", _map.Leave)],
                question: "What you did since the last save will be lost."),
            tile,
            goBack);
    }

    /// <param name="next">What to do after saving, or if the player does not.</param>
    private void OpenSaves(Action next)
    {
        CloseWindows();
        _saves = new SaveScreen(SaveScreen.Slots.Read(), SavePurpose.Save, SlotInUse, SaveIn, next);
        _map.Interface.AddChild(_saves);
        Enter(BattleStep.Saves, _saves.GoBack);

        string? SaveIn(SaveSlot slot)
        {
            try
            {
                if (!SaveScreen.Slots.TryWrite(slot, Save()))
                {
                    // Another window of the game saved there, and nobody has been asked about losing that.
                    return $"Slot {slot.Number} has changed since these were shown. Go back and choose Save again to see what it has.";
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                return $"The game could not be saved. Check that the disk has room and can be written. {error.Message}";
            }

            (_kept, SlotInUse) = (State, slot.Number);
            Run(async () =>
            {
                await Playback.ShowMessage($"Saved in slot {slot.Number}", Allegiance.Own);
                next();
            });
            return null;
        }
    }

    /// <param name="goBack">Shows what was there before.</param>
    private void OpenControls(Action goBack)
    {
        CloseWindows();
        _controls = new ControlsScreen(Close);
        _map.Interface.AddChild(_controls);
        Enter(BattleStep.Controls, Close);

        void Close()
        {
            goBack();
            // After going back, because the menu that opens again would take its place.
            this.Sound("cancel");
        }
    }

    private void OpenOptions(Vector2I tile, int selected, Action goBack, int scrolled = 0)
    {
        ChoiceMenu options = null!;
        options = OptionsMenu.Create(
            _settings,
            this.Style(),
            selected,
            place => OpenOptions(tile, place, goBack, options.Scrolled),
            _settings.ShowsControls ? OptionsMenu.RowsAboveStrip : OptionsMenu.Rows,
            scrolled);
        OpenMenu(options, tile, goBack);
    }

    private void EndTurn() => Run(async () =>
    {
        this.Audio()?.EndTurn();
        FollowPlayback(State);
        Order order = new EndPhaseOrder();
        while (true)
        {
            var before = State;
            await Playback.Show(_session.Execute(order), before, State);
            if (State.ActiveArmy == ChapterData.PlayerArmy || State.Outcome != BattleOutcome.Undecided)
            {
                break;
            }

            order = _session.NextOrder();
        }

        (_lastStop, _hasGivenOrder, _keepsTurn) = (null, false, false);
        Release();
    });

    private void Send(Order order) => Send(order, Continue);

    /// <param name="next">What to do after showing what happened.</param>
    private void Send(Order order, Action next) => Run(async () =>
    {
        _hasGivenOrder = true;
        // Inside a castle there was no zone, and it does not come while something is shown of those inside.
        FollowPlayback(_danger);
        var before = State;
        await ShowEvents(_session.Execute(order), before, next);
    });

    /// <summary>Goes on with a unit that has not ended its action, or lets the player choose another.</summary>
    private void Continue()
    {
        if (State.Units.FirstOrDefault(unit => unit.CantoMovement is not null) is not { } pending)
        {
            Release();
        }
        else if (pending.VisitedCastle is not null)
        {
            // As in the original, whoever leaves the town moves again with what it had left.
            OpenTown(pending.Id, () => StartMoving(pending.Id));
        }
        else
        {
            StartMoving(pending.Id);
        }
    }

    private async Task ShowEvents(IReadOnlyList<BattleEvent> events, BattleState before, Action next)
    {
        await Playback.Show(events, before, State);
        next();
    }

    /// <summary>Closes everything and does something that takes time. The player can only hurry it meanwhile.</summary>
    private async void Run(Func<Task> work)
    {
        CloseWindows();
        _map.Range.Clear();
        Enter(BattleStep.Busy, () => { });
        try
        {
            await work();
        }
        catch (Exception error)
        {
            // Nobody waits for this, so the error would be lost.
            GD.PushError(error.ToString());
        }
    }

    /// <param name="attacks">Those on offer, whose targets it tries not to cover.</param>
    /// <param name="uncovered">Other tiles that it tries not to cover.</param>
    private void OpenMenu(
        ChoiceMenu menu,
        Vector2I tile,
        Action goBack,
        IReadOnlyList<AttackChoice>? attacks = null,
        IReadOnlyList<Vector2I>? uncovered = null)
    {
        CloseWindows();
        _menu = menu;
        _map.Interface.AddChild(menu);
        var targets = (attacks ?? []).Select(attack => VectorOf(State.Unit(attack.TargetId).Position)).Concat(uncovered ?? []).Distinct();
        Vector2I[] seen = [.. targets];
        Place(menu, menu => menu.PlaceBeside(_map.PlaceOf(tile), [.. seen.Select(_map.PlaceOf)]));
        Enter(BattleStep.Menu, goBack);
    }

    /// <summary>Puts a window in its place, and there again whenever the screen changes. The window has to be on it.</summary>
    /// <param name="place">Those that depend on another window have to be placed after it.</param>
    private void Place<T>(T window, Action<T> place)
        where T : Control
    {
        place(window);
        var viewport = GetViewport();
        var tree = GetTree();
        var isWaiting = false;
        viewport.SizeChanged += WaitForTheRest;
        window.TreeExiting += () => viewport.SizeChanged -= WaitForTheRest;

        // The map and what is behind get to their new places before the next frame.
        void WaitForTheRest()
        {
            // The size may change more than once in a frame.
            if (!isWaiting)
            {
                isWaiting = true;
                tree.Connect(SceneTree.SignalName.ProcessFrame, Callable.From(PlaceAgain), (uint)ConnectFlags.OneShot);
            }
        }

        void PlaceAgain()
        {
            isWaiting = false;
            // One that has just been closed is still there until the end of the frame.
            if (IsInstanceValid(window) && window.IsInsideTree() && !window.IsQueuedForDeletion())
            {
                place(window);
            }
        }
    }

    private void CloseWindows()
    {
        foreach (var window in new Control?[] { _menu, _menuBehind, _weaponWindow, _forecast, _castle, _town, _sheet, _list, _saves, _controls, _endTurnNotice })
        {
            Close(window);
        }

        (_menu, _menuBehind, _weaponWindow, _forecast) = (null, null, null, null);
        (_castle, _town, _sheet, _list, _saves, _controls) = (null, null, null, null, null, null);
        (_clickMenu, _endTurnNotice) = (null, null);
        _map.Units.HideGhost();
    }

    private static void Close(Control? window)
    {
        window?.QueueFree();
        window?.Hide();
    }

    private void Enter(BattleStep step, Action goBack)
    {
        (Step, _goBack) = (step, goBack);
        if (step != BattleStep.Busy)
        {
            (_followsPlayback, _seen) = (false, null);
        }

        // After losing, the end of the game covers it.
        var isOnMap = step is BattleStep.Free or BattleStep.Looking or BattleStep.Moving
            || (step == BattleStep.Over && State.Outcome == BattleOutcome.Won);
        _map.Cursor.IsHeld = !isOnMap;
        _map.Camera.IsHeld = !isOnMap;
        _map.Cursor.Visible = step != BattleStep.Busy;
        _map.Cursor.IsSelecting = step is BattleStep.Moving or BattleStep.Menu or BattleStep.Forecast && _choices is not null;
        _map.Panel.IsHeld = !isOnMap;
        _map.Terrain.IsHeld = !isOnMap;
        ShowDanger();
        ShowTalks();
        if (isOnMap || step is BattleStep.EndingTurn or BattleStep.Over)
        {
            // Not while something is shown, because whoever acted inside the castle is still there.
            this.Audio()?.LeaveCastle();
        }
    }

    /// <summary>Whether the map is in sight with a danger zone that the player can show or hide.</summary>
    private bool HasDanger => _settings.ShowsDanger && (_danger ?? _seen) is not null
        && Step is BattleStep.Free or BattleStep.Looking or BattleStep.Moving or BattleStep.Menu or BattleStep.Forecast or BattleStep.Busy;

    /// <summary>The numbers of the marked enemies in the battle.</summary>
    public IReadOnlyCollection<int> MarkedIds => _marks.UnitIds;

    /// <summary>On an enemy, marks it or takes its mark away. Anywhere else, shows or hides the zone of all of them.</summary>
    /// <param name="tile">Where the player points, or null if it is out of the map.</param>
    private void PressDanger(Vector2I? tile)
    {
        if (tile is { } place && EnemyToMark(place) is { } enemy)
        {
            _marks = _marks.Switch(State, enemy.Id);
            this.Sound("menu-switch");
            ShowDanger();
        }
        else
        {
            SwitchDanger();
        }
    }

    /// <summary>Returns the enemy on a tile, if the player has the cursor to point at it.</summary>
    private BattleUnit? EnemyToMark(Vector2I tile) =>
        HasDanger && Step is BattleStep.Free or BattleStep.Looking or BattleStep.Moving
        && State.UnitAt(TileOf(tile)) is { } unit && EnemyMarks.CanMark(State, unit)
            ? unit
            : null;

    private void ClearMarks()
    {
        _marks = EnemyMarks.None;
        ShowDanger();
    }

    private void SwitchDanger()
    {
        if (HasDanger)
        {
            _wantsDanger = !_wantsDanger;
            this.Sound("menu-switch");
            ShowDanger(isSwitched: true);
        }
    }

    /// <summary>
    /// Until the player is given something to do on the map again, the zone goes with what is shown there, and the talks are hidden.
    /// </summary>
    /// <param name="battle">The one whose zone is on the map now, or null if there is none and it has to stay so.</param>
    private void FollowPlayback(BattleState? battle)
    {
        (_danger, _seen, _followsPlayback) = (null, battle, battle is not null);
        ShowTalks();
    }

    /// <param name="isSwitched">Whether the player has just asked for it or against it.</param>
    private void ShowDanger(bool isSwitched = false)
    {
        // Turning the option on never shows it: the button does.
        _wantsDanger &= _settings.ShowsDanger;
        var battle = _danger ?? _seen;
        ShowMarks(battle);
        var isShown = _wantsDanger && battle is not null;
        if (battle is null || !_settings.ShowsDanger || (isShown && !_map.Danger.IsShown && !isSwitched))
        {
            _map.Danger.Cut(isShown);
        }
        else
        {
            _map.Danger.Fade(isShown);
        }

        // Also while it fades away.
        if (battle is not null && (isShown || _map.Danger.Visible) && !ReferenceEquals(battle, _measuredDanger))
        {
            _measuredDanger = battle;
            _map.Danger.ShowTiles(_session.DangerIn(battle, _marks, _marks.IsEmpty ? NoTiles : _map.MarkedDanger.Tiles));
        }
    }

    /// <summary>The marked enemies and their zone are on the map whenever that of all of them could be, even if it is hidden.</summary>
    /// <param name="battle">The one on the map, or null if it is not in sight.</param>
    private void ShowMarks(BattleState? battle)
    {
        if (!_settings.ShowsDanger)
        {
            _marks = EnemyMarks.None;
        }

        if (battle is not null && !_marks.IsEmpty && _measuredMarks != (battle, _marks))
        {
            _marks = _marks.In(battle);
            _measuredMarks = (battle, _marks);
            _map.MarkedDanger.ShowTiles(_session.DangerIn(battle, _marks));
        }

        var isShown = battle is not null && !_marks.IsEmpty;
        // It does not fade, because each mark changes it at once.
        _map.MarkedDanger.Cut(isShown);
        _map.Marked.UnitIds = isShown ? _marks.UnitIds : [];
        _map.Danger.LeaveTo(isShown ? _map.MarkedDanger.Tiles : NoTiles);
    }

    private void ShowTalks()
    {
        _map.Talks.IsShown = _settings.ShowsTalks && _danger is not null;
        if (_map.Talks.IsShown && !ReferenceEquals(State, _talking))
        {
            _talking = State;
            _map.Talks.ShowTalks(State, _session.Talks);
        }
    }

    /// <summary>Says with whom a unit can talk, for its panel.</summary>
    private string TalkOf(int unitId)
    {
        string[] names =
        [
            .. from talk in _map.Talks.Talks
               where _map.Talks.IsShown && talk.TalkerId == unitId
               select Names.Of(State.Unit(talk.ListenerId)),
        ];
        return names.Length > 0 ? $"Can talk to {string.Join(", ", names)}" : "";
    }

    /// <summary>Whether the map shows the battle as it would be with what the unit is doing, also when it guards from inside.</summary>
    private bool IsPlacingUnit => _danger is not null && !ReferenceEquals(_danger, State);

    /// <summary>The unit to which the player is paying attention: the one chosen, or the one under the cursor.</summary>
    private int? FocusedUnit => Step switch
    {
        BattleStep.Free => State.UnitAt(CursorTile)?.Id,
        BattleStep.Looking or BattleStep.Moving or BattleStep.Forecast => _unitId,
        // It is also busy while the unit walks to where its menu opens.
        BattleStep.Menu or BattleStep.Busy when _choices is not null || IsPlacingUnit => _unitId,
        _ => null,
    };

    private static Tile TileOf(Vector2I tile) => new(tile.X, tile.Y);

    private static Vector2I VectorOf(Tile tile) => new(tile.X, tile.Y);
}
