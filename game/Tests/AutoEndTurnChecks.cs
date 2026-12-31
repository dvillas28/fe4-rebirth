using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;
using Fe4.Game.Play;
using Godot;

namespace Fe4.Game.Tests;

/// <summary>The option that ends the turn once nobody is left to act.</summary>
public partial class InputCheck
{
    private static readonly Vector2I NoishStart = new(59, 12);
    private static readonly Vector2I NoishEnd = new(58, 13);

    // What the option waits at first, in seconds.
    private const double EndDelay = 2;

    private bool IsEndingTurn => _map.Battle.Step == BattleStep.EndingTurn;

    private static void UseAutoEndTurn(bool isOn, int delay = 2)
    {
        var settings = GameSettings.Load();
        (settings.EndsTurnAlone, settings.EndDelay) = (isOn, delay);
        settings.Save();
    }

    /// <summary>Everybody of the player has acted but some, and Arden, who guards the castle.</summary>
    private static BattleState OnlyLeft(BattleState state, params int[] ids) => state.WithUnits(state.Units.Select(unit =>
        unit.Army == ChapterData.PlayerArmy && unit.Id != ArdenId && !ids.Contains(unit.Id) ? unit with { HasActed = true } : unit));

    /// <summary>Noish takes a step and waits.</summary>
    private async Task ActWithNoish(Device device)
    {
        await device.Choose(NoishStart);
        await device.Choose(NoishEnd);
        await UntilReady();
        await device.ChooseOption("Wait");
        await UntilReady();
    }

    private async Task CheckAutoEndTurn(Device device)
    {
        // It is off until the player asks for it.
        await OpenGame();
        var start = _map.Battle.State;
        Restart(OnlyLeft(start, 1));
        await ActWithNoish(device);
        var acted = _map.Battle.State;
        await Seconds(2 * EndDelay);
        Check(_map.Battle.Step == BattleStep.Free && ReferenceEquals(_map.Battle.State, acted));

        // Turning it on when nobody is left counts too, but only once the menus are closed.
        await device.OpenMapMenu();
        await device.ChooseOption("Options");
        await device.ChooseOption("Auto end turn");
        Check(MenuText == OptionsText(autoEnd: "On") && GameSettings.Load().EndsTurnAlone);
        await Seconds(2 * EndDelay);
        Check(_map.Battle.Step == BattleStep.Menu);
        await device.Back();
        Check(MenuText.StartsWith(MapMenu));
        await device.Back();
        Check(IsEndingTurn && TextOf<EndTurnNotice>() == "Ending turn…|Cancel" && ReferenceEquals(_map.Battle.State, acted));

        // The player cancels, and then only the menu ends it.
        await Seconds(0.5);
        await device.Back();
        Check(_map.Battle.Step == BattleStep.Free && TextOf<EndTurnNotice>().Length == 0);
        await Seconds(2 * EndDelay);
        await device.OpenMapMenu();
        await device.Back();
        Check(_map.Battle.Step == BattleStep.Free && ReferenceEquals(_map.Battle.State, acted));
        // Also after the guard, who did not count, acts.
        await device.Choose(Post);
        await device.ChooseOption("Wait");
        await UntilReady();
        Check(_map.Battle.Step == BattleStep.Free && _map.Battle.State.Unit(ArdenId).HasActed);
        await EndTurn(device);
        Check(_map.Battle.Step == BattleStep.Free);

        // The next time it comes by itself. The game is another one, because the turn brought units that this one would bring again.
        await OpenGame();
        Restart(OnlyLeft(start, 1));
        await ActWithNoish(device);
        Check(IsEndingTurn && !_map.Battle.State.Unit(ArdenId).HasActed);
        await Seconds(EndDelay / 2);
        Check(IsEndingTurn);
        await Seconds(EndDelay);
        Check(_map.Battle.Step == BattleStep.Busy && TextOf<EndTurnNotice>().Length == 0);
        await UntilReady();
        Check(_map.Battle.Step == BattleStep.Free && _map.Battle.State is { Turn: 2, ActiveArmy: ChapterData.PlayerArmy });

        // The button that accepts does not wait. A click does not accept: it cancels, on the map or on the button.
        await OpenGame();
        Restart(OnlyLeft(start, 1));
        await ActWithNoish(device);
        if (device is Mouse mouse)
        {
            await Seconds(0.5);
            await mouse.Choose(new Vector2I(56, 15));
            Check(_map.Battle.Step == BattleStep.Free && _map.Battle.State.Turn == 1);
            Restart(OnlyLeft(start, 1));
            await ActWithNoish(device);
            // The button does not need the pause.
            var cancel = LabelsIn(_map.Interface).Single(label => label.IsVisibleInTree() && label.Text == "Cancel");
            await mouse.Click(cancel.GetGlobalRect().GetCenter(), MouseButton.Left);
            Check(_map.Battle.Step == BattleStep.Free && _map.Battle.State.Turn == 1);
        }
        else
        {
            await Seconds(0.5);
            await device.Hurry();
            Check(_map.Battle.Step == BattleStep.Busy);
            await UntilReady();
            Check(_map.Battle.State.Turn == 2);
        }

        DeleteSettings();
    }

    /// <summary>
    /// Whoever presses many times to hurry what the last order did does not answer the notice, with any button, until the first pause.
    /// If there is none, the turn ends in its time.
    /// </summary>
    private async Task CheckAutoEndTurnIsSeen()
    {
        UseAutoEndTurn(true);
        var (keyboard, mouse) = (new Keyboard(this), new Mouse(this));
        (Func<Task> Press, BattleStep After)[] buttons =
        [
            (() => Press(PhysicalKey(Key.Enter)), BattleStep.Busy),
            (() => Press(PhysicalKey(Key.Escape)), BattleStep.Free),
            (() => Press(new InputEventJoypadButton { ButtonIndex = JoyButton.A }), BattleStep.Busy),
            (() => Press(new InputEventJoypadButton { ButtonIndex = JoyButton.B }), BattleStep.Free),
            (() => mouse.Click(new Vector2(640, 400), MouseButton.Left), BattleStep.Free),
            (() => mouse.Click(new Vector2(640, 400), MouseButton.Right), BattleStep.Free),
        ];
        foreach (var (press, after) in buttons)
        {
            foreach (var hasPause in new[] { true, false })
            {
                await OpenGame();
                Restart(OnlyLeft(_map.Battle.State, 1));
                await keyboard.Choose(NoishStart);
                await keyboard.Choose(NoishEnd);
                await UntilReady();
                Check(_map.Battle.Step == BattleStep.Menu && OpenedMenu.SelectedText == "Wait");
                // Each press takes some frames, which have to be short.
                Engine.TimeScale = 1;
                await Press(PhysicalKey(Key.Enter));
                for (var i = 0; !IsEndingTurn && i < 200; i++)
                {
                    await Frames(1);
                }

                // Six or so in a second.
                for (var i = 0; i < 6; i++)
                {
                    await press();
                    Check(IsEndingTurn && _map.Battle.State.Turn == 1);
                    await Seconds(0.1);
                }

                if (hasPause)
                {
                    await Seconds(0.4);
                    Check(IsEndingTurn);
                    await press();
                    Check(_map.Battle.Step == after);
                }
                else
                {
                    for (var i = 0; IsEndingTurn && i < 12; i++)
                    {
                        await press();
                        await Seconds(0.1);
                    }

                    Check(_map.Battle.Step == BattleStep.Busy);
                }

                Engine.TimeScale = 4;
                await UntilReady();
            }
        }

        DeleteSettings();

        async Task Press(InputEvent button)
        {
            await Send(button, true);
            await Send(button, false);
        }
    }

    /// <summary>Each turn starts anew: what the player did or canceled in the one before does not count.</summary>
    private async Task CheckAutoEndTurnInNextTurns()
    {
        UseAutoEndTurn(true);
        await OpenGame();
        var keyboard = new Keyboard(this);
        Restart(OnlyLeft(_map.Battle.State, 1));
        await ActWithNoish(keyboard);
        await Seconds(0.5);
        await keyboard.Back();
        Check(_map.Battle.Step == BattleStep.Free);
        await EndTurn(keyboard);
        // Everybody waits where they are. Whoever guards does nothing.
        foreach (var unit in _map.Battle.State.Units.Where(unit => unit.Army == ChapterData.PlayerArmy && unit.Id != ArdenId).ToArray())
        {
            Check(_map.Battle.Step == BattleStep.Free);
            await keyboard.Choose(VectorOf(unit.Position));
            await keyboard.Choose(VectorOf(unit.Position));
            await UntilReady();
            await keyboard.ChooseOption("Wait");
            await UntilReady();
        }

        Check(IsEndingTurn && _map.Battle.State.Turn == 2, "The notice comes in the turn after one that the player kept");

        // Only Arden can act, and he guards. After he acts the turn ends, but the next one waits for an order. It is late enough for
        // nobody else to come.
        await OpenGame();
        var state = _map.Battle.State;
        Restart(state.WithUnits(state.Units.Select(unit => unit.Army == ChapterData.PlayerArmy && unit.Id != ArdenId
            ? unit with { Status = UnitStatus.Sleep, StatusTurnsLeft = 5 } : unit)).WithPhase(20, ChapterData.PlayerArmy));
        await keyboard.Choose(Post);
        await keyboard.ChooseOption("Wait");
        await UntilReady();
        Check(IsEndingTurn);
        await Seconds(1.5 * EndDelay);
        await UntilReady();
        Check(!TurnEnd.IsAnyoneLeft(_map.Battle.State));
        await Seconds(2 * EndDelay);
        Check(_map.Battle.Step == BattleStep.Free && _map.Battle.State.Turn == 21, "A turn without orders waits after one that had them");
        DeleteSettings();
    }

    /// <summary>The next turn is the same, with its random numbers, whoever ends this one.</summary>
    private async Task CheckAutoEndTurnIsTheSame()
    {
        List<string> turns = [];
        foreach (var isOn in new[] { false, true })
        {
            UseAutoEndTurn(isOn);
            await OpenGame();
            var keyboard = new Keyboard(this);
            Restart(OnlyLeft(_map.Battle.State, 0, 1));
            await keyboard.Choose(Sigurd);
            await keyboard.Choose(Barbarian);
            await keyboard.Accept();
            await UntilReady();
            await keyboard.Choose(new Vector2I(52, 13));
            await UntilReady();
            await keyboard.ChooseOption("Wait");
            await UntilReady();
            await ActWithNoish(keyboard);
            Check(IsEndingTurn == isOn);
            if (isOn)
            {
                await Seconds(0.5);
                await keyboard.Accept();
                await UntilReady();
            }
            else
            {
                await EndTurn(keyboard);
            }

            Check(_map.Battle.State.Turn == 2);
            turns.Add(Everything());
        }

        Check(turns[0] == turns[1]);
        DeleteSettings();
    }

    /// <summary>It waits for the second move after a fight, with the two ways to attack.</summary>
    private async Task CheckAutoEndTurnWaits()
    {
        UseAutoEndTurn(true);
        foreach (var isClassic in new[] { false, true })
        {
            await OpenGame();
            var keyboard = new Keyboard(this);
            Restart(OnlyLeft(_map.Battle.State, 0));
            await keyboard.Choose(Sigurd);
            if (isClassic)
            {
                await keyboard.Choose(new Vector2I(51, 13));
                await UntilReady();
                await keyboard.ChooseOption("Attack");
                await keyboard.ChooseOption("Steel sword");
            }
            else
            {
                await keyboard.Choose(Barbarian);
            }

            Check(_map.Battle.Step == BattleStep.Forecast);
            await keyboard.Accept();
            // Neither while the fight is shown.
            await UntilReady();
            Check(_map.Battle.Step == BattleStep.Moving && _map.Battle.State.Unit(0).CantoMovement is not null);
            await Seconds(2 * EndDelay);
            Check(_map.Battle.Step == BattleStep.Moving && _map.Battle.State.Turn == 1);
            await keyboard.Choose(new Vector2I(52, 13));
            await UntilReady();
            await Seconds(2 * EndDelay);
            Check(_map.Battle.Step == BattleStep.Menu);
            await keyboard.ChooseOption("Wait");
            await UntilReady();
            Check(IsEndingTurn);
        }

        DeleteSettings();
    }

    /// <summary>Whoever is inside can still act, and healing there leaves the castle open.</summary>
    private async Task CheckAutoEndTurnInCastle()
    {
        foreach (var view in Enum.GetValues<CastleView>())
        {
            UseAutoEndTurn(true);
            var settings = GameSettings.Load();
            settings.CastleView = view;
            settings.Save();
            await OpenGame();
            var keyboard = new Keyboard(this);
            var state = WithEthlyn(_map.Battle.State);
            var hurt = Home(state.Unit(0)) with { HasActed = true, Hp = 5 };
            Restart(OnlyLeft(state, 1, 2).With(hurt).With(Home(state.Unit(2))));
            await ActWithNoish(keyboard);
            await Seconds(2 * EndDelay);
            Check(_map.Battle.Step == BattleStep.Free && _map.Battle.State.Turn == 1);

            // The castle opens on her, because she is the only one who can act.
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
            await UntilReady();
            var isOpen = view == CastleView.Full ? BattleStep.Castle : BattleStep.Menu;
            Check(_map.Battle.State.Unit(2).HasActed && _map.Battle.Step == isOpen, $"{view}: {_map.Battle.Step}, {MenuText}");
            await Seconds(2 * EndDelay);
            Check(_map.Battle.Step == isOpen && _map.Battle.State.Turn == 1);
            await keyboard.Back();
            Check(IsEndingTurn);
        }

        DeleteSettings();
    }

    /// <summary>It comes after the event that the last order starts, and what it gives.</summary>
    private async Task CheckAutoEndTurnAfterEvent()
    {
        UseAutoEndTurn(true);
        await OpenGame();
        var keyboard = new Keyboard(this);
        var state = _map.Battle.State;
        var village = new Tile(28, 30);
        // Only Sigurd finds an event there.
        Restart(OnlyLeft(state, 0).WithUnits(OnlyLeft(state, 0).Units.Where(unit => unit.Army == ChapterData.PlayerArmy)
            .Select(unit => unit.Id == 0 ? unit with { Position = village with { Y = village.Y - 1 } } : unit)));
        await keyboard.Choose(new Vector2I(28, 29));
        await keyboard.Choose(VectorOf(village));
        await UntilReady();
        await keyboard.ChooseOption("Visit");
        var hasSeenEvent = false;
        for (var i = 0; _map.Battle.Step == BattleStep.Busy && i < 400; i++)
        {
            hasSeenEvent |= Scene.IsInEvent;
            Check(!_map.Interface.GetChildren().OfType<EndTurnNotice>().Any());
            Scene.SkipEvent();
            await Seconds(0.1);
        }

        await Frames(2);
        Check(hasSeenEvent);
        Check(IsEndingTurn && TextOf<MessageWindow>().Length == 0, $"{_map.Battle.Step}: {TextOf<MessageWindow>()}");
        DeleteSettings();
    }

    /// <summary>A turn in which nobody can act does not go by before the player sees it, nor after loading it.</summary>
    private async Task CheckAutoEndTurnWithoutOrders()
    {
        UseAutoEndTurn(true);
        await OpenGame();
        var keyboard = new Keyboard(this);
        var state = _map.Battle.State;
        Restart(state.WithUnits(state.Units.Select(unit =>
            unit.Army == ChapterData.PlayerArmy ? unit with { Status = UnitStatus.Sleep, StatusTurnsLeft = 5 } : unit)));
        await CheckNothingEnds();
        await keyboard.OpenMapMenu();
        await keyboard.ChooseOption("Save");
        await keyboard.ChooseSlot(1);
        await UntilReady();
        await CheckNothingEnds();

        await OpenTitle();
        await keyboard.ChooseInTitle("Continue");
        await GoToBattle();
        Check(_map.Battle.State.Units.Where(unit => unit.Army == ChapterData.PlayerArmy).All(unit => unit.Status == UnitStatus.Sleep));
        await CheckNothingEnds();
        // Nor if it is turned on then.
        await keyboard.OpenMapMenu();
        await keyboard.ChooseOption("Options");
        await keyboard.ChooseOption("Auto end turn");
        Check(!GameSettings.Load().EndsTurnAlone);
        await keyboard.ChooseOption("Auto end turn");
        Check(GameSettings.Load().EndsTurnAlone);
        await keyboard.Back();
        await keyboard.Back();
        await CheckNothingEnds();

        // Nor does the turn after one that the player ends.
        await EndTurn(keyboard);
        await CheckNothingEnds();
        DeleteSettings();

        async Task CheckNothingEnds()
        {
            var turn = _map.Battle.State.Turn;
            await keyboard.OpenMapMenu();
            await keyboard.Back();
            await Seconds(2 * EndDelay);
            Check(_map.Battle.Step == BattleStep.Free && _map.Battle.State.Turn == turn);
        }
    }
}
