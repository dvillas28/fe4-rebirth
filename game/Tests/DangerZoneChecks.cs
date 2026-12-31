using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;
using Fe4.Game.Map;
using Fe4.Game.Menus;
using Fe4.Game.Play;
using Godot;

namespace Fe4.Game.Tests;

/// <summary>The option that shows where the enemies can attack.</summary>
public partial class InputCheck
{
    // Looks at each frame once all the nodes have been processed, as the player sees it.
    private Action? _afterFrame;

    private DangerOverlay Danger => _map.Danger;

    public override void _Process(double delta) => _afterFrame?.Invoke();

    private static void UseDangerZone(bool isOn)
    {
        var settings = GameSettings.Load();
        settings.ShowsDanger = isOn;
        settings.Save();
    }

    private static IReadOnlySet<Tile> DangerIn(BattleState state) => DangerZone.Of(
        state,
        TerrainData.Load(Path.Combine(DataFolder, "terrain.json")),
        HolyBloodData.Load(Path.Combine(DataFolder, "holy-blood.json")));

    /// <summary>Checks that the zone on the map is that of a battle.</summary>
    private void CheckDangerIs(BattleState state, string where) =>
        Check(Danger.IsShown && Danger.Tiles.Count > 0 && Danger.Tiles.SetEquals(DangerIn(state)), $"The zone {where}");

    private static IReadOnlySet<Tile> DangerIn(BattleState state, IEnumerable<int> ids)
    {
        var (terrain, holyBlood) = (
            TerrainData.Load(Path.Combine(DataFolder, "terrain.json")), HolyBloodData.Load(Path.Combine(DataFolder, "holy-blood.json")));
        return ids.Where(id => state.Units.Any(unit => unit.Id == id))
            .SelectMany(id => DangerZone.Of(state, id, terrain, holyBlood)).ToHashSet();
    }

    /// <summary>Checks who is marked, and that they have their sign and their zone on the map.</summary>
    private void CheckMarked(BattleState state, int[] ids, string where)
    {
        Check(_map.Battle.MarkedIds.SequenceEqual(ids.Order()), $"The marked ones {where} are {string.Join(", ", _map.Battle.MarkedIds)}");
        Check(_map.MarkedDanger is { IsShown: true, Visible: true, Modulate.A: 1 } && _map.MarkedDanger.Tiles.SetEquals(DangerIn(state, ids)), $"The zone of the marked ones {where}");
        Check(_map.Marked.Visible && ids.All(id => _map.Marked.SignOf(id) is not null), $"The signs {where}");
    }

    private void CheckNothingMarked(string where) =>
        Check(!_map.MarkedDanger.IsShown && !_map.MarkedDanger.Visible && !_map.Marked.Visible, $"There are marks {where}");

    /// <summary>Uses the button of the danger zone on a tile.</summary>
    private async Task PressDangerOn(Device device, Vector2I tile)
    {
        if (device is Mouse mouse)
        {
            await mouse.Point(tile);
            await mouse.Click(ScreenPosition(tile), MouseButton.Middle);
        }
        else
        {
            await PointAt(tile);
            await PressDangerButton(device);
        }
    }

    private async Task PressDangerButton(Device device)
    {
        if (device is Mouse mouse)
        {
            // Away from the menus, wherever the enemies have taken the camera.
            await mouse.Click(GetViewport().GetVisibleRect().Size * new Vector2(0.1f, 0.9f), MouseButton.Middle);
        }
        else
        {
            await Tap(device is Keyboard ? PhysicalKey(Key.F) : new InputEventJoypadButton { ButtonIndex = JoyButton.Back });
        }
    }

    private async Task CheckDangerZone(Device device)
    {
        // It is off until the player asks for it, and then its button does nothing.
        await OpenGame();
        var start = _map.Battle.State;
        await PressDangerButton(device);
        Check(!Danger.IsShown && !Danger.Visible);
        await device.Choose(Sigurd);
        await PressDangerButton(device);
        Check(!Danger.IsShown && !Danger.Visible && _map.Battle.Step == BattleStep.Moving);
        await device.Back();

        // Turning it on does not show it: its button does.
        await device.OpenMapMenu();
        await device.ChooseOption("Options");
        await device.ChooseOption("Danger zone");
        Check(MenuText == OptionsText(danger: "On", hint: OptionsMenu.DangerHint) && GameSettings.Load().ShowsDanger);
        Check(!Danger.IsShown);
        await PressDangerButton(device);
        CheckDangerIs(start, "with the options open");
        await PressDangerButton(device);
        await device.Back();
        await device.Back();
        await Seconds(0.3);
        Check(!Danger.IsShown && !Danger.Visible);
        await PressDangerButton(device);
        await Seconds(0.3);
        Check(Danger.Visible && Danger.Modulate.A == 1);
        CheckDangerIs(start, "at the beginning");
        // Below the range of a unit and its route, the units and the cursor.
        Check(Danger.GetIndex() < _map.Range.GetIndex() && Danger.GetIndex() < _map.Units.GetIndex() && Danger.GetIndex() < _map.Cursor.GetIndex());
        Check(Danger.ZIndex == 0);

        await PressDangerButton(device);
        await Seconds(0.3);
        Check(!Danger.IsShown && !Danger.Visible && _map.Battle.Step == BattleStep.Free);
        // It stays hidden with whatever the player does next.
        await device.Choose(Barbarian);
        Check(!Danger.IsShown && _map.Battle.Step == BattleStep.Looking && _map.Range.HasRange);
        await PressDangerOn(device, new Vector2I(56, 15));
        CheckDangerIs(start, "with the range of an enemy");
        Check(_map.Battle.Step == BattleStep.Looking && _map.Range.HasRange);
        await device.Back();

        // With a unit chosen, it no longer closes the way. Then it closes the one where it goes.
        await device.Choose(Sigurd);
        CheckDangerIs(start.WithUnits(start.Units.Where(unit => unit.Id != 0)), "while choosing where to go");
        await PressDangerButton(device);
        Check(!Danger.IsShown && _map.Battle.Step == BattleStep.Moving && _map.Range.HasRange);
        await PressDangerButton(device);
        await device.Choose(new Vector2I(53, 13));
        await UntilReady();
        Check(_map.Battle.Step == BattleStep.Menu);
        var moved = start.With(start.Unit(0) with { Position = new Tile(53, 13) });
        Check(!DangerIn(moved).SetEquals(DangerIn(start)), "Moving there changes nothing, so it does not tell which zone is shown");
        CheckDangerIs(moved, "with the menu of the unit");
        await device.Back();
        await device.Choose(Barbarian);
        Check(_map.Battle.Step == BattleStep.Forecast && Danger.IsShown);
        await device.Back();
        await device.Back();
        CheckDangerIs(start, "after canceling");
        Check(ReferenceEquals(start, _map.Battle.State));

        // It stays in the fight, and goes with what changes.
        await device.Choose(Sigurd);
        await device.Choose(Barbarian);
        await device.Confirm(Barbarian);
        await WatchZone(start);
        var after = _map.Battle.State;
        Check(_map.Battle.Step == BattleStep.Moving && after.UnitAt(new Tile(51, 14)) is null);
        CheckDangerIs(after.WithUnits(after.Units.Where(unit => unit.Id != 0)), "in the second move");
        await device.Choose(new Vector2I(52, 13));
        await UntilReady();
        await device.ChooseOption("Wait");
        await UntilReady();
        CheckDangerIs(_map.Battle.State, "after an action");
        Check(!DangerIn(_map.Battle.State).SetEquals(DangerIn(start)));

        // In the turn of the enemies it stays, and goes with each of them.
        after = _map.Battle.State;
        await device.OpenMapMenu();
        await device.ChooseOption("End turn");
        await WatchZone(after);
        Check(_map.Battle.State.Turn == 2);
        Check(_map.Battle.State.Units.Count(unit => after.AllUnits.Any(old => old.Id == unit.Id && old.Position != unit.Position)) > 5);
        CheckDangerIs(_map.Battle.State, "in the next turn");

        // The option turns it off, and turning it on again leaves it hidden.
        await device.OpenMapMenu();
        await device.ChooseOption("Options");
        var fading = 0;
        _afterFrame = () => fading += Danger.Visible && !Danger.IsShown ? 1 : 0;
        await device.ChooseOption("Danger zone");
        _afterFrame = null;
        Check(fading == 0, $"Turning the option off leaves the zone for {fading} frames");
        Check(!Danger.IsShown && !Danger.Visible && !GameSettings.Load().ShowsDanger);
        await device.ChooseOption("Danger zone");
        Check(!Danger.IsShown && GameSettings.Load().ShowsDanger);
        await device.Back();
        await device.Back();

        // Hidden, it stays hidden, and the button works in the turn of the enemies too.
        await device.OpenMapMenu();
        await device.ChooseOption("End turn");
        await UntilReadyWithoutDanger();
        Check(_map.Battle.State.Turn == 3);
        await device.OpenMapMenu();
        await device.ChooseOption("End turn");
        await UntilWalking();
        await PressDangerButton(device);
        Check(Danger.IsShown && _map.Battle.Step == BattleStep.Busy);
        await PressDangerButton(device);
        Check(!Danger.IsShown && _map.Battle.Step == BattleStep.Busy);
        await PressDangerButton(device);
        Check(Danger.IsShown && _map.Battle.Step == BattleStep.Busy);
        // While the button shows it, it comes little by little.
        await Seconds(0.3);
        await WatchZone(_map.Battle.State);
        CheckDangerIs(_map.Battle.State, "in the turn after showing it");
        DeleteSettings();
    }

    /// <summary>Waits until an enemy walks.</summary>
    private async Task UntilWalking()
    {
        bool IsWalking() => _map.Battle.State.ActiveArmy != ChapterData.PlayerArmy
            && _map.Units.GetChildren().OfType<MapUnit>().Any(unit => unit.IsWalking);
        for (var i = 0; !IsWalking() && i < 6000; i++)
        {
            Scene.SkipEvent();
            await Frames(1);
        }

        Check(IsWalking() && !Scene.IsInEvent);
    }

    /// <summary>
    /// Waits while an order or the turn of the enemies is shown, and checks in every frame that the zone is there, without flickering, and that it is that of
    /// the units as the map has them. In the events there is none.
    /// </summary>
    /// <param name="before">The battle before that, or before what is shown now.</param>
    /// <param name="first">What to do once every frame is being looked at.</param>
    /// <param name="isSwitching">Whether the player shows and hides it all the time. Then it only has to be right while it is seen.</param>
    private async Task WatchZone(BattleState before, Func<Task>? first = null, bool isSwitching = false)
    {
        var (missing, inEvents, changes, frames) = (0, 0, 0, 0);
        var stale = new List<string>();
        var last = "";
        var zone = Danger.Tiles;
        var after = _map.Battle.State;
        _afterFrame = Look;
        if (first is not null)
        {
            await first();
        }

        for (; _map.Battle.Step == BattleStep.Busy && frames < 9000; frames++)
        {
            Scene.SkipEvent();
            await Frames(1);
            if (isSwitching && frames % 12 == 0)
            {
                await Tap(PhysicalKey(Key.F));
            }
        }

        _afterFrame = null;
        Check(frames is > 50 and < 9000 && changes > 0, $"{changes} changes in {frames} frames");
        Check(missing == 0 && inEvents == 0, $"The zone is missing in {missing} frames of {frames}, and there in {inEvents} of the events");
        Check(stale.Count == 0, $"The zone is not that of the map in the frames {string.Join(", ", stale)} of {frames}");
        await Frames(2);

        void Look()
        {
            if (Scene.IsInEvent)
            {
                inEvents += Danger.IsShown || Danger.Visible ? 1 : 0;
                return;
            }

            if (isSwitching && !Danger.Visible)
            {
                last = "";
                return;
            }

            missing += isSwitching || Danger is { IsShown: true, Visible: true, Modulate.A: 1 } ? 0 : 1;
            // While one walks, it is still where it was.
            var nodes = _map.Units.GetChildren().OfType<MapUnit>().Where(node => !node.IsQueuedForDeletion()).ToArray();
            var places = string.Join(" ", nodes.Select(node => $"{node.Unit.Id}:{node.Tile}"));
            if (places == last && ReferenceEquals(zone, Danger.Tiles))
            {
                return;
            }

            changes += places != last ? 1 : 0;
            (last, zone) = (places, Danger.Tiles);
            if (!ReferenceEquals(after, _map.Battle.State))
            {
                (before, after) = (after, _map.Battle.State);
            }

            // The map does not say who has each castle, which may already have changed in the battle or not.
            // Nor who is chosen, who closes no way until it stops.
            var units = nodes.Where(node => !(node.IsWalking && node.Unit.Army == ChapterData.PlayerArmy)).Select(node => node.Unit with { Position = TileOf(node.Tile) }).ToArray();
            if (!zone.SetEquals(DangerIn(after.WithUnits(units))) && !zone.SetEquals(DangerIn(before.WithUnits(units))))
            {
                stale.Add($"{frames}");
            }
        }
    }

    /// <summary>With the option on from before, a new game and a saved one begin without the zone.</summary>
    private async Task CheckDangerZoneStartsHidden()
    {
        UseDangerZone(true);
        await OpenGame();
        await Seconds(0.3);
        Check(!Danger.IsShown && !Danger.Visible);
        var keyboard = new Keyboard(this);
        await PressDangerButton(keyboard);
        CheckDangerIs(_map.Battle.State, "in a new game");
        await keyboard.OpenMapMenu();
        await keyboard.ChooseOption("Save");
        await keyboard.ChooseSlot(1);
        await UntilReady();

        await OpenTitle();
        await keyboard.ChooseInTitle("Continue");
        _map = Screens.Map!;
        await Seconds(0.3);
        Check(_map.Battle.Step == BattleStep.Free && !Danger.IsShown && !Danger.Visible);
        await PressDangerButton(keyboard);
        CheckDangerIs(_map.Battle.State, "in a saved game");
        DeleteSettings();
        DeleteSaves();
    }

    /// <summary>What an event shows covers the zone, and its button is then the one that skips the event.</summary>
    private async Task CheckDangerZoneInEvents(Device device)
    {
        UseDangerZone(true);
        await OpenGameToWatch();
        var keyboard = new Keyboard(this);
        Check(Scene.IsInEvent && !Scene.IsSkipping && !Danger.IsShown);
        await PressToSkip();
        await UntilReady();
        Check(!Danger.IsShown, "Skipping an event has shown the zone");
        await PressDangerButton(device);
        var before = _map.Battle.State;
        await keyboard.OpenMapMenu();
        await keyboard.ChooseOption("End turn");
        var frames = 0;
        for (; !Scene.IsInEvent && frames < 6000; frames++)
        {
            await Frames(1);
        }

        // From its first frame.
        Check(Scene.IsInEvent && !Danger.IsShown && !Danger.Visible, "The zone in an event of the turn of the enemies");
        await Seconds(0.3);
        Check(Scene.IsInEvent && !Scene.IsSkipping && !Danger.Visible);
        await WatchZone(before, PressToSkip);
        CheckDangerIs(_map.Battle.State, "after skipping an event with its button");
        DeleteSettings();

        // The wheel does not skip. Nothing else does it here, so that the check is of the button.
        async Task PressToSkip()
        {
            await PressDangerButton(device);
            Check((Scene.IsSkipping || !Scene.IsInEvent) == device is not Mouse, $"Whether {device.GetType().Name} skips the event");
        }
    }

    /// <summary>Waits as <see cref="UntilReady"/> does, and checks that the zone is hidden meanwhile.</summary>
    private async Task UntilReadyWithoutDanger()
    {
        var (seen, frames) = (0, 0);
        for (; _map.Battle.Step == BattleStep.Busy && frames < 6000; frames++)
        {
            seen += Danger.IsShown || Danger.Visible ? 1 : 0;
            Scene.SkipEvent();
            await Frames(1);
        }

        Check(frames > 5 && seen == 0, $"The zone is seen in {seen} frames of {frames}");
        await Frames(2);
    }

    /// <summary>It is not over the castle, in its two views, nor in the town or an event.</summary>
    private async Task CheckDangerZoneElsewhere()
    {
        var keyboard = new Keyboard(this);
        foreach (var view in Enum.GetValues<CastleView>())
        {
            UseDangerZone(true);
            var settings = GameSettings.Load();
            settings.CastleView = view;
            settings.Save();
            await OpenGame();
            Restart(_map.Battle.State.With(Home(_map.Battle.State.Unit(1))));
            await PressDangerButton(keyboard);
            await Seconds(0.3);
            var (opened, seen) = (0, 0);
            _afterFrame = () =>
            {
                opened += _map.Battle.Step == BattleStep.Free ? 0 : 1;
                seen += _map.Battle.Step != BattleStep.Free && Danger.Visible ? 1 : 0;
            };
            await keyboard.Choose(HomeGate);
            _afterFrame = null;
            Check(opened > 0 && seen == 0 && !Danger.IsShown, $"The zone in {seen} of the first {opened} frames of the castle, {view}");
            await Tap(PhysicalKey(Key.F));
            Check(!Danger.IsShown);
            await keyboard.Accept();
            Check(!Danger.IsShown, $"The zone with the commands of the castle, {view}");
            if (view == CastleView.Full)
            {
                await keyboard.ChooseCommand("Guard");
            }

            await keyboard.Back();
            await keyboard.Back();
            Check(_map.Battle.Step == BattleStep.Free && Danger is { Visible: true, Modulate.A: 1 });
            // The button that did nothing in the castle has not hidden it either.
            CheckDangerIs(_map.Battle.State, $"after the castle, {view}");
        }

        // Whoever takes the place of the guard is shown there before confirming it.
        await OpenGame();
        var state = _map.Battle.State;
        // With an enemy near enough for it to close the way.
        var foe = state.UnitAt(TileOf(Barbarian))!;
        Restart(state.WithUnits(state.Units.Where(unit => unit.Id != ArdenId).Select(unit => unit.Id == foe.Id ? unit with { Position = new Tile(59, 13) } : unit)));
        await PressDangerButton(keyboard);
        await keyboard.Choose(NoishStart);
        // Here it does matter that who is chosen no longer closes the way.
        var near = _map.Battle.State;
        var without = near.WithUnits(near.Units.Where(unit => unit.Id != 1));
        Check(!DangerIn(without).SetEquals(DangerIn(near)), "Choosing changes nothing, so it does not tell which zone is shown");
        CheckDangerIs(without, "with Noish chosen");
        await keyboard.Choose(HomeGate);
        await UntilReady();
        await keyboard.ChooseOption("Guard");
        Check(_map.Battle.Step == BattleStep.Menu);
        var guarding = _map.Battle.State.With(_map.Battle.State.Unit(1) with { Position = TileOf(Post) });
        Check(!DangerIn(guarding).SetEquals(DangerIn(_map.Battle.State)), "Guarding changes nothing, so it does not tell which zone is shown");
        CheckDangerIs(guarding, "while guarding");
        DeleteSettings();
    }

    /// <summary>What is shown of those inside a castle does not bring the zone.</summary>
    private async Task CheckDangerZoneInsideCastle()
    {
        var keyboard = new Keyboard(this);
        foreach (var view in Enum.GetValues<CastleView>())
        {
            UseDangerZone(true);
            var settings = GameSettings.Load();
            settings.CastleView = view;
            settings.Save();
            await OpenGame();
            var state = WithEthlyn(_map.Battle.State);
            var hurt = Home(state.Unit(0)) with { HasActed = true, Hp = 5 };
            Restart(OnlyLeft(state, 2).With(hurt).With(Home(state.Unit(2))));
            await PressDangerButton(keyboard);
            CheckDangerIs(_map.Battle.State, $"before healing inside, {view}");
            await keyboard.Choose(HomeGate);
            await keyboard.Accept();
            if (view == CastleView.Full)
            {
                await keyboard.ChooseCommand("Staff");
            }
            else
            {
                await keyboard.ChooseOption("Staff");
            }

            await keyboard.ChooseOption("Heal");
            await keyboard.Accept();
            await UntilReadyWithoutDanger();
            Check(_map.Battle.State.Unit(0).Hp > 5 && !Danger.IsShown, $"The zone after healing inside, {view}");
        }

        DeleteSettings();
    }

    /// <summary>What happens is the same, with its random numbers, with the zone and without it.</summary>
    private async Task CheckDangerZoneChangesNothing()
    {
        List<string> turns = [];
        foreach (var isOn in new[] { false, true })
        {
            UseDangerZone(isOn);
            await OpenGame();
            var keyboard = new Keyboard(this);
            await PressDangerButton(keyboard);
            await keyboard.Choose(Sigurd);
            await keyboard.Choose(Barbarian);
            await keyboard.Accept();
            await UntilReady();
            await keyboard.Choose(new Vector2I(52, 13));
            await UntilReady();
            await keyboard.ChooseOption("Wait");
            await UntilReady();
            Check(Danger.IsShown == isOn);
            await EndTurn(keyboard);
            turns.Add(Everything());
        }

        Check(turns[0] == turns[1]);
        DeleteSettings();
    }

    /// <summary>Dragging with the wheel moves the map, and does not count as its click.</summary>
    private async Task CheckDangerZoneWithDrags()
    {
        UseDangerZone(true);
        await OpenGame();
        await PressDangerButton(new Keyboard(this));
        var center = GetViewport().GetVisibleRect().Size / 2;
        await MoveMouse(center, Vector2.One);
        var left = Frame.Left;
        await Press(MouseButton.Middle, center, true);
        await MoveMouse(center + new Vector2(90, 0), new Vector2(90, 0));
        await Press(MouseButton.Middle, center + new Vector2(90, 0), false);
        Check(Frame.Left < left && Danger.IsShown);
        await Press(MouseButton.Middle, center, true);
        Check(Danger.IsShown);
        await Press(MouseButton.Middle, center, false);
        Check(!Danger.IsShown && _map.Battle.Step == BattleStep.Free);

        // While the enemies play the map is held, but it is not a click either.
        var keyboard = new Keyboard(this);
        await PressDangerButton(keyboard);
        await keyboard.OpenMapMenu();
        await keyboard.ChooseOption("End turn");
        await UntilWalking();
        await Press(MouseButton.Middle, center, true);
        await MoveMouse(center + new Vector2(90, 0), new Vector2(90, 0));
        await Press(MouseButton.Middle, center + new Vector2(90, 0), false);
        Check(Danger.IsShown && _map.Battle.Step == BattleStep.Busy, "Dragging with the wheel in the turn of the enemies");
        await Press(MouseButton.Middle, center, true);
        await Press(MouseButton.Middle, center, false);
        Check(!Danger.IsShown && _map.Battle.Step == BattleStep.Busy);
        await UntilReady();
        DeleteSettings();
    }

    /// <summary>While its button makes it come and go, it is still that of the units as they are.</summary>
    private async Task CheckDangerZoneWhileSwitching()
    {
        UseDangerZone(true);
        await OpenGame();
        var keyboard = new Keyboard(this);
        var before = _map.Battle.State;
        await keyboard.OpenMapMenu();
        await keyboard.ChooseOption("End turn");
        // So that it takes the frames that the player sees.
        Engine.TimeScale = 1;
        await WatchZone(before, isSwitching: true);
        Engine.TimeScale = 4;
        DeleteSettings();
    }

    /// <summary>Whoever goes out of the castle to attack leaves the gate free until it stops.</summary>
    private async Task CheckDangerZoneInSortie()
    {
        UseDangerZone(true);
        await OpenGame();
        var keyboard = new Keyboard(this);
        var state = _map.Battle.State;
        var foe = state.UnitAt(TileOf(Barbarian))! with { Position = new Tile(57, 13) };
        Restart(state.With(foe).With(Home(state.Unit(0))));
        await PressDangerButton(keyboard);
        await keyboard.Choose(HomeGate);
        await keyboard.Accept();
        await keyboard.ChooseCommand("Sortie");
        var start = _map.Battle.State;
        var without = start.WithAllUnits(start.AllUnits.Where(unit => unit.Id != 0));
        CheckDangerIs(without, "before going out");
        Check(!DangerIn(without).SetEquals(DangerIn(start.With(start.Unit(0) with { InsideCastle = null }))), "The gate changes nothing");
        await keyboard.Choose(new Vector2I(57, 13));
        // Slowly, because the way is so short that it would end before looking at it.
        Engine.TimeScale = 0.5;
        await keyboard.Accept();
        Check(_map.Units.Of(0).IsWalking);
        await WatchZone(start);
        Engine.TimeScale = 4;
        Check(_map.Battle.State.Unit(0).InsideCastle is null);
        DeleteSettings();
    }

    /// <summary>The same button marks the enemy under the cursor, to see only its zone.</summary>
    private async Task CheckMarkedEnemies(Device device)
    {
        var empty = new Vector2I(56, 15);
        // With the option off, it marks nobody.
        await OpenGame();
        var start = _map.Battle.State;
        var first = start.UnitAt(TileOf(Barbarian))!.Id;
        var other = start.Units.Where(unit => unit.Army == 1 && unit.Id != first)
            .MaxBy(unit => DangerIn(start, [unit.Id]).Except(DangerIn(start, [first])).Count() - 3 * Math.Abs(unit.Position.X - 51))!;
        var second = other.Id;
        await PressDangerOn(device, Barbarian);
        CheckNothingMarked("with the option off");
        Check(_map.Battle.MarkedIds.Count == 0);

        await device.OpenMapMenu();
        await device.ChooseOption("Options");
        await device.ChooseOption("Danger zone");
        await device.Back();
        await device.Back();
        CheckNothingMarked("before marking");
        await PressDangerOn(device, Barbarian);
        CheckMarked(start, [first], "with one");
        Check(!Danger.IsShown && _map.Battle.Step == BattleStep.Free);
        Check(_map.MarkedDanger.GetIndex() < _map.Range.GetIndex() && _map.MarkedDanger.GetIndex() > Danger.GetIndex());
        Check(_map.Marked.ZIndex > _map.Cursor.ZIndex, "The cursor covers the signs");
        await PressDangerOn(device, VectorOf(other.Position));
        CheckMarked(start, [first, second], "with two");
        // The player's are not marked: there it is the button of all of them.
        await PressDangerOn(device, Sigurd);
        CheckMarked(start, [first, second], "with all the zone");
        CheckDangerIs(start, "with two marked");
        await PressDangerOn(device, empty);
        await Seconds(0.3);
        Check(!Danger.IsShown && !Danger.Visible);
        CheckMarked(start, [first, second], "after hiding the rest");

        // Looking at one of them neither marks it nor takes its mark, and the button works there too.
        await device.Choose(Barbarian);
        Check(_map.Battle.Step == BattleStep.Looking && _map.Range.HasRange);
        CheckMarked(start, [first, second], "with a range");
        await PressDangerOn(device, Barbarian);
        CheckMarked(start, [second], "after taking a mark");
        await PressDangerOn(device, Barbarian);
        CheckMarked(start, [first, second], "after marking it again");
        Check(_map.Battle.Step == BattleStep.Looking);
        await device.Back();

        // With a unit chosen, the zone is what they reach without it.
        await device.Choose(Sigurd);
        CheckMarked(start.WithUnits(start.Units.Where(unit => unit.Id != 0)), [first, second], "while choosing where to go");
        await PressDangerOn(device, Barbarian);
        CheckMarked(start.WithUnits(start.Units.Where(unit => unit.Id != 0)), [second], "while choosing, without one");
        await PressDangerOn(device, Barbarian);
        Check(_map.Battle.Step == BattleStep.Moving);

        // The marks go with the fight. Who falls loses its own, and in the forecast the button is that of all of them.
        await device.Choose(Barbarian);
        Check(_map.Battle.Step == BattleStep.Forecast);
        await PressDangerButton(device);
        Check(Danger.IsShown && _map.Battle.MarkedIds.Count == 2);
        await PressDangerButton(device);
        await device.Confirm(Barbarian);
        await WatchMarked([first, second]);
        var after = _map.Battle.State;
        Check(after.UnitAt(TileOf(Barbarian)) is null && _map.Battle.Step == BattleStep.Moving);
        CheckMarked(after.WithUnits(after.Units.Where(unit => unit.Id != 0)), [second], "after the other one fell");
        await device.Choose(new Vector2I(52, 13));
        await UntilReady();
        await device.ChooseOption("Wait");
        await UntilReady();

        // They stay in the turn of the enemies and in the next one.
        var third = _map.Battle.State.Units.First(unit => unit.Army == 1 && unit.Id != second).Id;
        await PressDangerOn(device, VectorOf(_map.Battle.State.Unit(third).Position));
        await device.OpenMapMenu();
        await device.ChooseOption("End turn");
        await WatchMarked([second, third]);
        after = _map.Battle.State;
        Check(after.Turn == 2 && !Danger.IsShown);
        int[] left = [.. new[] { second, third }.Order().Where(id => after.Units.Any(unit => unit.Id == id))];
        Check(left.Length > 0);
        CheckMarked(after, left, "in the next turn");

        // The menu takes all of them away at once, and only has that while there are some.
        await device.OpenMapMenu();
        Check(MenuText.Contains("Clear marks"));
        await device.ChooseOption("Clear marks");
        Check(_map.Battle.Step == BattleStep.Free && _map.Battle.MarkedIds.Count == 0);
        CheckNothingMarked("after clearing them");
        await device.OpenMapMenu();
        Check(!MenuText.Contains("Clear marks"));
        await device.Back();

        // So does turning the option off, and they do not come back.
        await PressDangerOn(device, VectorOf(after.Unit(left[0]).Position));
        CheckMarked(after, [left[0]], "before turning it off");
        await device.OpenMapMenu();
        await device.ChooseOption("Options");
        await device.ChooseOption("Danger zone");
        CheckNothingMarked("with the option off again");
        await device.ChooseOption("Danger zone");
        await device.Back();
        await device.Back();
        CheckNothingMarked("after turning it on again");
        Check(_map.Battle.MarkedIds.Count == 0);
        DeleteSettings();
    }

    /// <summary>
    /// Waits while something is shown, and checks in every frame that the marked ones still on the map have their sign and that their
    /// zone is that of the units as they are drawn, each time that one of them or the zone changes. In the events there is neither.
    /// </summary>
    private async Task WatchMarked(int[] ids)
    {
        var (frames, looked, wrong, inEvents) = (0, 0, new List<string>(), 0);
        var before = _map.Battle.State;
        var after = before;
        var last = "";
        IReadOnlySet<Tile>? zone = null;
        _afterFrame = Look;
        for (; _map.Battle.Step == BattleStep.Busy && frames < 9000; frames++)
        {
            Scene.SkipEvent();
            await Frames(1);
        }

        _afterFrame = null;
        Check(frames is > 50 and < 9000 && looked > 0 && inEvents == 0, $"{looked} looks in {frames} frames, {inEvents} in events");
        Check(wrong.Count == 0, $"The marks are wrong in {wrong.Count} frames: {string.Join(", ", wrong.Take(5))}");
        await Frames(2);

        void Look()
        {
            if (Scene.IsInEvent)
            {
                inEvents += _map.MarkedDanger.Visible || _map.Marked.Visible ? 1 : 0;
                return;
            }

            if (!ReferenceEquals(after, _map.Battle.State))
            {
                (before, after) = (after, _map.Battle.State);
            }

            var nodes = _map.Units.GetChildren().OfType<MapUnit>().Where(node => !node.IsQueuedForDeletion()).ToArray();
            int[] here = [.. ids.Where(id => nodes.Any(node => node.Unit.Id == id))];
            if (here.Length == 0)
            {
                wrong.AddRange(_map.Marked.Visible ? [$"{frames} with nobody"] : []);
                return;
            }

            if (!_map.Marked.Visible || !_map.MarkedDanger.Visible || here.Any(id => _map.Marked.SignOf(id) is null))
            {
                wrong.Add($"{frames} without a sign");
                return;
            }

            // Neither the units nor the zone have changed since the last time that they were compared.
            var places = string.Join(" ", nodes.Select(node => $"{node.Unit.Id}:{node.Tile}"));
            if (places == last && ReferenceEquals(zone, _map.MarkedDanger.Tiles))
            {
                return;
            }

            (last, zone, looked) = (places, _map.MarkedDanger.Tiles, looked + 1);
            var units = nodes.Where(node => !(node.IsWalking && node.Unit.Army == ChapterData.PlayerArmy))
                .Select(node => node.Unit with { Position = TileOf(node.Tile) }).ToArray();
            if (!_map.MarkedDanger.Tiles.SetEquals(DangerIn(after.WithUnits(units), here))
                && !_map.MarkedDanger.Tiles.SetEquals(DangerIn(before.WithUnits(units), here)))
            {
                wrong.Add($"{frames} with another zone");
            }
        }
    }

    /// <summary>The marks are hidden with the castle and the events, and come back. A new game and a saved one have none.</summary>
    private async Task CheckMarkedEnemiesElsewhere()
    {
        UseDangerZone(true);
        await OpenGame();
        var keyboard = new Keyboard(this);
        var state = _map.Battle.State;
        Restart(state.With(Home(state.Unit(1))));
        state = _map.Battle.State;
        var foe = state.UnitAt(TileOf(Barbarian))!;
        await PressDangerOn(keyboard, Barbarian);
        var seen = 0;
        await PointAt(HomeGate);
        _afterFrame = () => seen += _map.Battle.Step != BattleStep.Free && (_map.Marked.Visible || _map.MarkedDanger.Visible) ? 1 : 0;
        await keyboard.Choose(HomeGate);
        _afterFrame = null;
        Check(_map.Battle.Step == BattleStep.Castle && seen == 0, $"The marks in {seen} frames of the castle");
        CheckNothingMarked("in the castle");
        await keyboard.Back();
        CheckMarked(state, [foe.Id], "after the castle");

        // Asleep, it keeps the mark and has no zone. On another side, it is no longer an enemy.
        Restart(state.With(foe with { Status = UnitStatus.Sleep, StatusTurnsLeft = 2 }));
        CheckMarked(_map.Battle.State, [foe.Id], "with it asleep");
        Check(_map.MarkedDanger.Tiles.Count == 0);
        Restart(state);
        CheckMarked(state, [foe.Id], "awake again");
        Restart(state.With(foe with { Army = ChapterData.PlayerArmy }));
        CheckNothingMarked("with it on the side of the player");
        Restart(state);
        CheckNothingMarked("after it came back");

        await PressDangerOn(keyboard, Barbarian);
        await keyboard.OpenMapMenu();
        await keyboard.ChooseOption("Save");
        await keyboard.ChooseSlot(1);
        await UntilReady();
        CheckMarked(_map.Battle.State, [foe.Id], "after saving");
        await OpenTitle();
        await keyboard.ChooseInTitle("Continue");
        _map = Screens.Map!;
        await Seconds(0.3);
        CheckNothingMarked("in a saved game");
        DeleteSettings();
        DeleteSaves();
    }

    /// <summary>The sign goes to another corner if a balloon of the talks is in its place.</summary>
    private async Task CheckMarkedEnemiesNextToTalks()
    {
        UseDangerZone(true);
        UseTalkMarkers(true);
        await OpenGame();
        var keyboard = new Keyboard(this);
        await EndTurn(keyboard);
        await EndTurn(keyboard);
        var state = _map.Battle.State;
        var foe = state.Units.First(unit => unit.Army == 1);
        var moved = 0;
        foreach (var talker in new[] { 10, 14, 6, 17 }.Select(UnitOfCharacter).ToArray())
        {
            for (var i = 0; i < 9; i++)
            {
                var place = new Tile(talker.Position.X + i % 3 - 1, talker.Position.Y + i / 3 - 1);
                if (state.UnitAt(place) is not null)
                {
                    continue;
                }

                Restart(state.With(foe with { Position = place }));
                await Seconds(0.3);
                if (_map.Battle.MarkedIds.Count == 0)
                {
                    await PressDangerOn(keyboard, VectorOf(place));
                }

                await PointAt(VectorOf(talker.Position));
                var sign = _map.Marked.SignOf(foe.Id)!.Value;
                Check(Marks.Visible && Marks.Places.Count >= 4 && !Marks.Places.Any(sign.Intersects), $"The sign at {place} is with a balloon");
                moved += sign.Position != VectorOf(place) * MapFrame.TileSize + new Vector2I(-3, -4) ? 1 : 0;
            }
        }

        Check(moved > 0, "No balloon was in the way, so this checks nothing");
        DeleteSettings();
    }

    /// <summary>Marking with the wheel leaves the map where it is, so the mouse goes on over the same enemy.</summary>
    private async Task CheckMarkingLeavesTheCamera()
    {
        UseDangerZone(true);
        await OpenGame();
        var foe = _map.Battle.State.UnitAt(TileOf(Barbarian))!.Id;
        var mouse = new Mouse(this);
        await mouse.Point(Barbarian);
        // Until the enemy is in the second row, nearer to the edge than where the cursor takes the camera.
        _map.Camera.Pan(new Vector2(0, (Barbarian.Y - 1) * MapFrame.TileSize - (float)Frame.Top));
        await Frames(2);
        var (top, place) = (Frame.Top, ScreenPosition(Barbarian));
        await MoveMouse(place, Vector2.One);
        await mouse.Click(place, MouseButton.Middle);
        Check(_map.Battle.MarkedIds.SequenceEqual([foe]) && Frame.Top == top, $"Marking moves the camera from {top} to {Frame.Top}");
        await mouse.Click(place, MouseButton.Middle);
        Check(_map.Battle.MarkedIds.Count == 0 && !Danger.IsShown && Frame.Top == top);
        DeleteSettings();
    }

    /// <summary>What happens is the same with everybody marked as with nobody, hurrying it all.</summary>
    private async Task CheckMarkedEnemiesChangeNothing()
    {
        List<string> turns = [];
        foreach (var isMarked in new[] { false, true })
        {
            UseDangerZone(true);
            await OpenGame();
            var keyboard = new Keyboard(this);
            var foes = _map.Battle.State.Units.Where(unit => unit.Army == 1).ToArray();
            foreach (var foe in isMarked ? foes : [])
            {
                await PressDangerOn(keyboard, VectorOf(foe.Position));
            }

            Check(_map.Battle.MarkedIds.Count == (isMarked ? foes.Length : 0));
            await keyboard.OpenMapMenu();
            await keyboard.ChooseOption("End turn");
            while (_map.Battle.Step == BattleStep.Busy)
            {
                Scene.SkipEvent();
                await keyboard.Accept();
            }

            await UntilReady();
            turns.Add(Everything());
            Check(_map.Marked.Visible == isMarked);
        }

        Check(turns[0] == turns[1]);
        DeleteSettings();
    }
}
