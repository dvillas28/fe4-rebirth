using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;
using Fe4.Game.Map;
using Fe4.Game.Play;
using Godot;

namespace Fe4.Game.Tests;

/// <summary>The option that shows where the enemies can attack.</summary>
public partial class InputCheck
{
    private DangerOverlay Danger => _map.Danger;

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

    private async Task PressDangerButton(Device device)
    {
        if (device is Mouse mouse)
        {
            await mouse.Click(ScreenPosition(new Vector2I(56, 15)), MouseButton.Middle);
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

        // It comes as soon as it is turned on, behind the menu.
        await device.OpenMapMenu();
        await device.ChooseOption("Options");
        await device.ChooseOption("Danger zone");
        Check(MenuText == OptionsText(danger: "On") && GameSettings.Load().ShowsDanger);
        CheckDangerIs(start, "with the options open");
        await device.Back();
        await device.Back();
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
        await PressDangerButton(device);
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

        // It is gone in the fight, and comes back with what changed.
        await device.Choose(Sigurd);
        await device.Choose(Barbarian);
        await device.Confirm(Barbarian);
        await UntilReadyWithoutDanger();
        var after = _map.Battle.State;
        Check(_map.Battle.Step == BattleStep.Moving && after.UnitAt(new Tile(51, 14)) is null);
        CheckDangerIs(after.WithUnits(after.Units.Where(unit => unit.Id != 0)), "in the second move");
        await device.Choose(new Vector2I(52, 13));
        await UntilReady();
        await device.ChooseOption("Wait");
        await UntilReady();
        CheckDangerIs(_map.Battle.State, "after an action");
        Check(!DangerIn(_map.Battle.State).SetEquals(DangerIn(start)));

        // Nor is it there in the turn of the enemies.
        await device.OpenMapMenu();
        await device.ChooseOption("End turn");
        await UntilReadyWithoutDanger();
        Check(_map.Battle.State.Turn == 2);
        CheckDangerIs(_map.Battle.State, "in the next turn");

        // The option turns it off, and on again even if the button had hidden it.
        await PressDangerButton(device);
        await device.OpenMapMenu();
        await device.ChooseOption("Options");
        await device.ChooseOption("Danger zone");
        Check(!Danger.IsShown && !GameSettings.Load().ShowsDanger);
        await device.ChooseOption("Danger zone");
        Check(Danger.IsShown);
        DeleteSettings();
    }

    /// <summary>Waits as <see cref="UntilReady"/> does, and checks that the zone is hidden meanwhile.</summary>
    private Task UntilReadyWithoutDanger() => UntilReadyWithout(() => Danger.IsShown, "The zone");

    private async Task UntilReadyWithout(Func<bool> isShown, string what)
    {
        var (seen, frames) = (0, 0);
        for (; _map.Battle.Step == BattleStep.Busy && frames < 6000; frames++)
        {
            seen += isShown() ? 1 : 0;
            Scene.SkipEvent();
            await Frames(1);
        }

        Check(frames > 5 && seen == 0, $"{what} is seen in {seen} frames of {frames}");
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
            await keyboard.Choose(HomeGate);
            Check(!Danger.IsShown, $"The zone in the castle, {view}");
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
            Check(_map.Battle.Step == BattleStep.Free);
            // The button that did nothing in the castle has not hidden it either.
            CheckDangerIs(_map.Battle.State, $"after the castle, {view}");
        }

        // Whoever takes the place of the guard is shown there before confirming it.
        await OpenGame();
        var state = _map.Battle.State;
        // With an enemy near enough for it to close the way.
        var foe = state.UnitAt(TileOf(Barbarian))!;
        Restart(state.WithUnits(state.Units.Where(unit => unit.Id != ArdenId).Select(unit => unit.Id == foe.Id ? unit with { Position = new Tile(59, 13) } : unit)));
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

    /// <summary>What happens is the same, with its random numbers, with the zone and without it.</summary>
    private async Task CheckDangerZoneChangesNothing()
    {
        List<string> turns = [];
        foreach (var isOn in new[] { false, true })
        {
            UseDangerZone(isOn);
            await OpenGame();
            var keyboard = new Keyboard(this);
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
        DeleteSettings();
    }
}
