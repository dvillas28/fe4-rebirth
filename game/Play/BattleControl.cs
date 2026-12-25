using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;
using Fe4.Game.Map;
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

    /// <summary>To choose where the unit goes, or whom it attacks.</summary>
    Moving,

    /// <summary>To choose from a menu.</summary>
    Menu,

    /// <summary>To confirm the attack.</summary>
    Forecast,

    /// <summary>Nothing any more: the battle has ended.</summary>
    Over,
}

/// <summary>Turns what the player does into orders. The rules decide everything else.</summary>
/// <remarks>
/// There are two ways to attack, and both are always there. The original's: choose a tile, and then attack, the weapon
/// and the target from menus. The modern one: choose the enemy right away, and the unit goes to the nearest tile.
/// </remarks>
public partial class BattleControl : Node
{
    private MapScreen _map = null!;
    private BattleSession _session = null!;
    private GameSettings _settings = null!;

    private int _unitId;
    private UnitChoices? _choices;
    private Tile _destination;
    private Vector2I? _routeEnd;

    // The attacks among which the player chooses in the forecast, and whether they are on the same target.
    private IReadOnlyList<AttackChoice> _attacks = [];
    private int _attack;
    private bool _isDirect;

    private ChoiceMenu? _menu;
    private WeaponWindow? _weaponWindow;
    private ForecastWindow? _forecast;
    private Action _goBack = () => { };

    public BattleStep Step { get; private set; } = BattleStep.Busy;

    public BattlePlayback Playback { get; } = new();

    public BattleState State => _session.State;

    private BattleUnit Unit => State.Unit(_unitId);

    private Tile CursorTile => TileOf(_map.Cursor.Tile);

    public void Start(MapScreen map, BattleSession session, GameSettings settings)
    {
        (_map, _session, _settings) = (map, session, settings);
        AddChild(Playback);
        Playback.Start(map, session);
        _map.Camera.Clicked += Click;
        var before = State;
        Run(() => ShowEvents(_session.Begin(), before, Release));
    }

    public override void _Input(InputEvent @event)
    {
        // The map may have failed to open.
        if (_session is null)
        {
            return;
        }

        Action? action = @event.IsActionPressed("accept") ? Accept
            : @event.IsActionPressed("cancel") ? Cancel
            : @event.IsActionPressed("open_menu") ? OpenMapMenuIfFree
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

        var x = Pressed("cursor_left", "cursor_right");
        var y = Pressed("cursor_up", "cursor_down");
        if (Step == BattleStep.Menu && y != 0)
        {
            _menu!.Move(y);
        }
        else if (Step == BattleStep.Forecast && (x != 0 || y != 0))
        {
            // As in the original, right and down go to the next one.
            ChangeAttack(x != 0 ? x : y);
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
                Release();
                break;
            case BattleStep.Moving:
                GoTo(CursorTile);
                break;
            case BattleStep.Menu:
                _menu!.Choose();
                break;
            case BattleStep.Forecast:
                Attack();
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
            default:
                _goBack();
                break;
        }
    }

    /// <summary>The windows take the clicks that fall on them, so this is on the map.</summary>
    private void Click(Vector2I tile)
    {
        switch (Step)
        {
            case BattleStep.Menu:
                _goBack();
                break;
            case BattleStep.Forecast:
                ClickInForecast(TileOf(tile));
                break;
            case BattleStep.Busy:
                Playback.Hurry();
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
        Enter(State.Outcome == BattleOutcome.Undecided ? BattleStep.Free : BattleStep.Over, () => { });
    }

    private void Choose(Tile tile)
    {
        if (State.UnitAt(tile) is not { } unit)
        {
            OpenMapMenu();
        }
        else if (UnitChoices.CanAct(State, unit))
        {
            StartMoving(unit.Id);
        }
        else if (unit.Army != State.ActiveArmy && unit.Status != UnitStatus.Sleep)
        {
            var range = _session.RangeOf(unit.Id);
            _map.Range.ShowRange(range, range.CanStopAt, State.Map.Width, State.Map.Height);
            Enter(BattleStep.Looking, Release);
        }
    }

    private void StartMoving(int unitId)
    {
        CloseWindows();
        _unitId = unitId;
        _choices = _session.ChoicesOf(unitId);
        _destination = Unit.Position;
        _map.Units.Of(unitId).PlaceAt(VectorOf(Unit.Position));
        _map.Cursor.PlaceAt(VectorOf(Unit.Position));
        if (!_choices.Range.CanMove)
        {
            // As in the original, it does not ask where to go. After attacking, it cannot be undone either.
            _map.Range.Clear();
            OpenUnitMenu();
            return;
        }

        _map.Range.ShowRange(_choices.Range, _choices.CanEndAt, State.Map.Width, State.Map.Height);
        _routeEnd = null;
        Enter(BattleStep.Moving, IsInCanto ? StayInPlace : Release);
    }

    /// <summary>Whether the unit has attacked and is making its second move, which it must finish.</summary>
    private bool IsInCanto => Unit.CantoMovement is not null;

    private void StayInPlace() => GoTo(Unit.Position);

    private void ShowRoute()
    {
        if (_map.Cursor.Tile == _routeEnd)
        {
            return;
        }

        _routeEnd = _map.Cursor.Tile;
        var end = _choices!.CanEndAt(CursorTile) ? CursorTile : AttacksOn(CursorTile).FirstOrDefault()?.Destination;
        ShowRouteTo(end);
    }

    private void ShowRouteTo(Tile? end) =>
        _map.Range.ShowRoute(end is { } tile ? [Unit.Position, .. _choices!.Range.PathTo(tile)] : []);

    private IReadOnlyList<AttackChoice> AttacksOn(Tile tile) =>
        State.UnitAt(tile) is { } target && target.Id != _unitId ? _choices!.AttacksOn(target.Id) : [];

    private void GoTo(Tile tile)
    {
        if (_choices!.CanEndAt(tile))
        {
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
            OpenForecast(attacks, 0, isDirect: true, () => StartMoving(_unitId));
        }
    }

    private void OpenUnitMenu()
    {
        var attacks = _choices!.AttacksFrom(_destination);
        List<Choice> choices = [];
        foreach (var (name, isAssault) in new[] { ("Assault", true), ("Attack", false) })
        {
            var some = attacks.Where(attack => attack.IsAssault == isAssault).ToArray();
            if (some.Length > 0)
            {
                choices.Add(new Choice(name, () => OpenWeapons(some)));
            }
        }

        choices.Add(new Choice("Wait", () => Send(new WaitOrder(_unitId, _destination))));
        OpenMenu(new ChoiceMenu(choices), VectorOf(_destination), UndoMove, attacks);
    }

    private void UndoMove()
    {
        if (_choices!.Range.CanMove)
        {
            StartMoving(_unitId);
        }
        else if (!IsInCanto)
        {
            Release();
        }
    }

    private void OpenWeapons(IReadOnlyList<AttackChoice> attacks)
    {
        var slots = attacks.Select(attack => attack.Slot).Distinct().ToArray();
        var menu = new ChoiceMenu(
        [
            .. slots.Select(slot => new Choice(
                Names.Of(Unit.Inventory[slot].Item),
                () => OpenForecast([.. attacks.Where(attack => attack.Slot == slot)], 0, isDirect: false, OpenUnitMenu),
                Unit.Inventory[slot].UsesLeft?.ToString())),
        ]);
        OpenMenu(menu, VectorOf(_destination), OpenUnitMenu, attacks);

        var there = _session.With(_unitId, _destination);
        var numbers = slots.Select(slot => _session.Forecaster.WeaponNumbersOf(there, _unitId, slot)).ToArray();
        var window = new WeaponWindow { CustomMinimumSize = new Vector2(menu.Size.X, 0) };
        _weaponWindow = window;
        _map.Interface.AddChild(window);
        menu.Changed += ShowNumbers;
        ShowNumbers();
        // Below the menu, or above if there is no room.
        var below = menu.Position + new Vector2(0, menu.Size.Y + 8);
        var height = window.GetCombinedMinimumSize().Y;
        var fits = below.Y + height + GameWindow.EdgeDistance <= window.GetViewportRect().Size.Y;
        window.PlaceAt(fits ? below : menu.Position - new Vector2(0, height + 8));

        void ShowNumbers() => window.Show(numbers[menu.Selected], numbers[0]);
    }

    /// <param name="attacks">The ones to choose from.</param>
    /// <param name="isDirect">
    /// Whether they are on the same target with other weapons. If not, they are with the same weapon on other targets.
    /// </param>
    private void OpenForecast(IReadOnlyList<AttackChoice> attacks, int attack, bool isDirect, Action goBack)
    {
        CloseWindows();
        (_attacks, _isDirect) = (attacks, isDirect);
        _forecast = new ForecastWindow(Attack, () => _goBack(), ChangeAttack);
        _map.Interface.AddChild(_forecast);
        Enter(BattleStep.Forecast, goBack);
        ShowAttack(attack);
    }

    private void ChangeAttack(int step)
    {
        if (_attacks.Count > 1)
        {
            ShowAttack(Mathf.PosMod(_attack + step, _attacks.Count));
        }
    }

    private void ShowAttack(int index)
    {
        _attack = index;
        var attack = _attacks[index];
        var target = VectorOf(State.Unit(attack.TargetId).Position);
        _map.Cursor.PlaceAt(target);
        if (_isDirect)
        {
            ShowRouteTo(attack.Destination);
            _map.Units.HideGhost();
            if (attack.Destination != Unit.Position)
            {
                _map.Units.ShowGhost(_unitId, VectorOf(attack.Destination));
            }
        }

        var there = _session.With(_unitId, attack.Destination);
        var screen = _forecast!.GetViewportRect().Size;
        _forecast.Show(
            _session.ForecastOf(_unitId, attack),
            there.Unit(_unitId),
            there.Unit(attack.TargetId),
            _settings,
            canChangeWeapon: _isDirect && _attacks.Count > 1,
            isTargetOnLeft: _map.PlaceOf(target).GetCenter().X < screen.X / 2);
    }

    /// <summary>A second click on the target attacks. One on another target changes to it, and one elsewhere goes back.</summary>
    private void ClickInForecast(Tile tile)
    {
        var target = State.UnitAt(tile)?.Id;
        if (target == _attacks[_attack].TargetId)
        {
            Attack();
        }
        else if (_attacks.ToList().FindIndex(attack => attack.TargetId == target) is >= 0 and var other)
        {
            ShowAttack(other);
        }
        else if (_isDirect && AttacksOn(tile) is { Count: > 0 } attacks)
        {
            OpenForecast(attacks, 0, isDirect: true, _goBack);
        }
        else
        {
            _goBack();
        }
    }

    private void Attack()
    {
        var attack = _attacks[_attack];
        Send(new AttackOrder(_unitId, attack.Destination, attack.Slot, attack.TargetId, attack.IsAssault));
    }

    private void OpenMapMenuIfFree()
    {
        if (Step == BattleStep.Free)
        {
            OpenMapMenu();
        }
    }

    private void OpenMapMenu()
    {
        var tile = _map.Cursor.Tile;
        // In the original's order. It also has the units, the items, the data, the skills and saving.
        OpenMenu(
            new ChoiceMenu([new Choice("Options", () => OpenOptions(tile, 0)), new Choice("End turn", EndTurn)]),
            tile,
            Release);
    }

    private void OpenOptions(Vector2I tile, int selected)
    {
        var menu = new ChoiceMenu(
            [
                new Choice(
                    "Forecast",
                    () => Change(() => _settings.ForecastPlace =
                        _settings.ForecastPlace == ForecastPlace.Side ? ForecastPlace.Bottom : ForecastPlace.Side),
                    _settings.ForecastPlace == ForecastPlace.Side ? "At the side" : "At the bottom"),
                new Choice(
                    "Damage and HP left",
                    () => Change(() => _settings.ShowsOutcome = !_settings.ShowsOutcome),
                    _settings.ShowsOutcome ? "On" : "Off"),
            ],
            selected);
        OpenMenu(menu, tile, OpenMapMenu);

        void Change(Action change)
        {
            change();
            _settings.Save();
            OpenOptions(tile, _menu!.Selected);
        }
    }

    private void EndTurn() => Run(async () =>
    {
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

        Release();
    });

    private void Send(Order order) => Run(async () =>
    {
        var before = State;
        await ShowEvents(_session.Execute(order), before, () =>
        {
            if (State.Units.FirstOrDefault(unit => unit.CantoMovement is not null) is { } unit)
            {
                StartMoving(unit.Id);
            }
            else
            {
                Release();
            }
        });
    });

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
    private void OpenMenu(ChoiceMenu menu, Vector2I tile, Action goBack, IReadOnlyList<AttackChoice>? attacks = null)
    {
        CloseWindows();
        _menu = menu;
        _map.Interface.AddChild(menu);
        var targets = (attacks ?? []).Select(attack => attack.TargetId).Distinct();
        menu.PlaceBeside(
            _map.PlaceOf(tile), [.. targets.Select(id => _map.PlaceOf(VectorOf(State.Unit(id).Position)))]);
        Enter(BattleStep.Menu, goBack);
    }

    private void CloseWindows()
    {
        foreach (var window in new Control?[] { _menu, _weaponWindow, _forecast })
        {
            window?.QueueFree();
            window?.Hide();
        }

        (_menu, _weaponWindow, _forecast) = (null, null, null);
        _map.Units.HideGhost();
    }

    private void Enter(BattleStep step, Action goBack)
    {
        (Step, _goBack) = (step, goBack);
        var isOnMap = step is BattleStep.Free or BattleStep.Looking or BattleStep.Moving or BattleStep.Over;
        _map.Cursor.IsHeld = !isOnMap;
        _map.Camera.IsHeld = !isOnMap;
        _map.Cursor.Visible = step != BattleStep.Busy;
        _map.Cursor.IsSelecting = step is BattleStep.Moving or BattleStep.Menu or BattleStep.Forecast && _choices is not null;
        _map.Panel.IsHeld = !isOnMap;
    }

    private static Tile TileOf(Vector2I tile) => new(tile.X, tile.Y);

    private static Vector2I VectorOf(Tile tile) => new(tile.X, tile.Y);
}
