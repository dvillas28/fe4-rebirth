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
    private const int EndDelay = 2;

    private bool _hasSeenEndTurnNotice;

    private bool IsEndingTurn => _map.Battle.Step == BattleStep.EndingTurn;

    private static void UseAutoEndTurn(bool isOn, int delay = EndDelay)
    {
        var settings = GameSettings.Load();
        (settings.EndsTurnAlone, settings.EndDelay) = (isOn, delay);
        settings.Save();
    }

    /// <summary>Opens the game and notes whether the notice is ever there, even for an instant.</summary>
    private async Task OpenGameToEndTurn(int delay)
    {
        UseAutoEndTurn(true, delay);
        await OpenGame();
        _hasSeenEndTurnNotice = false;
        _map.Interface.ChildEnteredTree += node => _hasSeenEndTurnNotice |= node is EndTurnNotice;
    }

    /// <summary>Nobody is left to act: the notice tells it, or the next turn has begun without it.</summary>
    private void CheckEnds(int delay, int turn = 1)
    {
        if (delay == 0)
        {
            Check(!_hasSeenEndTurnNotice && _map.Battle.Step == BattleStep.Free);
            Check(_map.Battle.State.Turn == turn + 1 && _map.Battle.State.ActiveArmy == ChapterData.PlayerArmy);
        }
        else
        {
            Check(IsEndingTurn && _hasSeenEndTurnNotice && _map.Battle.State.Turn == turn);
        }
    }

    /// <summary>In the options, goes on until the end of the turn is that.</summary>
    private async Task ChooseEndOfTurn(Device device, string value)
    {
        for (var i = 0; i < 5 && !MenuText.Contains($"Auto end turn|‹|{value}|›"); i++)
        {
            await device.ChooseOption("Auto end turn");
        }

        Check(MenuText == OptionsText(autoEnd: value));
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
        await ChooseEndOfTurn(device, "After 2 s");
        Check(GameSettings.Load() is { EndsTurnAlone: true, EndDelay: EndDelay });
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
    /// <param name="presses">How many times before the pause, about six in a second. The pause has to fit after them.</param>
    private async Task CheckAutoEndTurnIsSeen(int delay, int presses)
    {
        UseAutoEndTurn(true, delay);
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

                for (var i = 0; i < presses; i++)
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
        DeleteSettings();
    }

    /// <summary>
    /// Only Arden can act, and he guards. After he acts the turn ends, but the next one waits for an order. It is late enough for nobody
    /// else to come.
    /// </summary>
    private async Task CheckAutoEndTurnOnce(int delay)
    {
        await OpenGameToEndTurn(delay);
        var keyboard = new Keyboard(this);
        var state = _map.Battle.State;
        Restart(state.WithUnits(state.Units.Select(unit => unit.Army == ChapterData.PlayerArmy && unit.Id != ArdenId
            ? unit with { Status = UnitStatus.Sleep, StatusTurnsLeft = 5 } : unit)).WithPhase(20, ChapterData.PlayerArmy));
        await keyboard.Choose(Post);
        await keyboard.ChooseOption("Wait");
        await UntilReady();
        CheckEnds(delay, 20);
        await Seconds(1.5 * delay);
        await UntilReady();
        Check(!TurnEnd.IsAnyoneLeft(_map.Battle.State));
        await Seconds(2 * EndDelay);
        Check(_map.Battle.Step == BattleStep.Free && _map.Battle.State.Turn == 21, "A turn without orders waits after one that had them");
        DeleteSettings();
    }

    /// <summary>The next turn is the same, with its random numbers, whoever ends this one and however long it waits.</summary>
    private async Task CheckAutoEndTurnIsTheSame()
    {
        List<string> turns = [];
        foreach (var delay in new int?[] { null, 0, 1, 2, GameSettings.LongestEndDelay })
        {
            UseAutoEndTurn(delay is not null, delay ?? EndDelay);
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
            Check(IsEndingTurn == delay is > 0);
            if (delay is null)
            {
                await EndTurn(keyboard);
            }
            else if (delay > 0)
            {
                await Seconds(delay.Value);
                await UntilReady();
            }

            Check(_map.Battle.State.Turn == 2);
            turns.Add(Everything());
        }

        Check(turns.Distinct().Count() == 1);
        DeleteSettings();
    }

    /// <summary>It waits for the second move after a fight, with the two ways to attack.</summary>
    private async Task CheckAutoEndTurnWaits(int delay)
    {
        foreach (var isClassic in new[] { false, true })
        {
            await OpenGameToEndTurn(delay);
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
            CheckEnds(delay);
        }

        DeleteSettings();
    }

    /// <summary>Whoever is inside can still act, and healing there leaves the castle open.</summary>
    private async Task CheckAutoEndTurnInCastle(int delay)
    {
        foreach (var view in Enum.GetValues<CastleView>())
        {
            var settings = GameSettings.Load();
            settings.CastleView = view;
            settings.Save();
            await OpenGameToEndTurn(delay);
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
            await UntilReady();
            CheckEnds(delay);
        }

        DeleteSettings();
    }

    /// <summary>It comes after the event that the last order starts, and what it gives.</summary>
    private async Task CheckAutoEndTurnAfterEvent(int delay)
    {
        await OpenGameToEndTurn(delay);
        var keyboard = new Keyboard(this);
        var state = _map.Battle.State;
        var village = new Tile(28, 30);
        // Only Sigurd finds an event there. It is late enough for the phase of the enemies, who are not there, to have none.
        Restart(OnlyLeft(state, 0).WithUnits(OnlyLeft(state, 0).Units.Where(unit => unit.Army == ChapterData.PlayerArmy)
            .Select(unit => unit.Id == 0 ? unit with { Position = village with { Y = village.Y - 1 } } : unit)).WithPhase(20, ChapterData.PlayerArmy));
        await keyboard.Choose(new Vector2I(28, 29));
        await keyboard.Choose(VectorOf(village));
        await UntilReady();
        await keyboard.ChooseOption("Visit");
        var (hasSeenEvent, hasSeenGift) = (false, false);
        for (var i = 0; _map.Battle.Step == BattleStep.Busy && i < 400; i++)
        {
            hasSeenEvent |= Scene.IsInEvent;
            Check(!_map.Interface.GetChildren().OfType<EndTurnNotice>().Any());
            // Nor does the turn end before the event and what it gives are over. A window that closes is there until the frame ends.
            var isTelling = _map.Interface.GetChildren().OfType<MessageWindow>().Any(window => !window.IsQueuedForDeletion());
            hasSeenGift |= isTelling;
            Check(!(Scene.IsInEvent || isTelling) || _map.Battle.State is { Turn: 20, ActiveArmy: ChapterData.PlayerArmy });
            Scene.SkipEvent();
            await Seconds(0.1);
        }

        await Frames(2);
        Check(hasSeenEvent && hasSeenGift);
        Check(TextOf<MessageWindow>().Length == 0, $"{_map.Battle.Step}: {TextOf<MessageWindow>()}");
        CheckEnds(delay, 20);
        DeleteSettings();
    }

    /// <summary>A turn in which nobody can act does not go by before the player sees it, nor after loading it.</summary>
    private async Task CheckAutoEndTurnWithoutOrders(int delay)
    {
        UseAutoEndTurn(true, delay);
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
        await ChooseEndOfTurn(keyboard, "Off");
        Check(!GameSettings.Load().EndsTurnAlone);
        await ChooseEndOfTurn(keyboard, delay == 0 ? "At once" : $"After {delay} s");
        Check(GameSettings.Load().EndsTurnAlone && GameSettings.Load().EndDelay == delay);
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

    /// <summary>Every value of the option, on and back, on the map and in the title.</summary>
    private async Task CheckEndDelayOption(Device device)
    {
        (string Text, bool IsOn, int Delay)[] values =
            [("At once", true, 0), ("After 1 s", true, 1), ("After 2 s", true, 2), ("After 3 s", true, 3), ("Off", false, 3)];
        await OpenTitle();
        await device.ChooseInTitle("Options");
        await CheckValues(device.ChooseInTitle, () => Screens.Title!.Menu);
        await OpenGame();
        await device.OpenMapMenu();
        await device.ChooseOption("Options");
        await CheckValues(device.ChooseOption, () => OpenedMenu);
        DeleteSettings();

        async Task CheckValues(Func<string, Task> choose, Func<ChoiceMenu> menu)
        {
            DeleteSettings();
            Check(TextIn(menu()) == OptionsText());
            foreach (var value in values)
            {
                await choose("Auto end turn");
                CheckValue(menu(), value);
            }

            foreach (var value in values.Reverse().Skip(1))
            {
                await device.Change(menu(), isNext: false);
                CheckValue(menu(), value);
            }

            await device.Change(menu(), isNext: false);
            CheckValue(menu(), values[^1] with { Delay = 0 });
        }

        void CheckValue(ChoiceMenu menu, (string Text, bool IsOn, int Delay) value) => Check(
            TextIn(menu) == OptionsText(autoEnd: value.Text)
                && GameSettings.Load() is var saved && (saved.EndsTurnAlone, saved.EndDelay) == (value.IsOn, value.Delay),
            $"{value}: {TextIn(menu)}");
    }

    /// <summary>The notice lasts what was chosen, and there is time to answer it.</summary>
    private async Task CheckEndDelay(Device device)
    {
        foreach (var delay in new[] { 1, 2, GameSettings.LongestEndDelay })
        {
            // Whether the notice went away well before its time, because the turn also ends if nobody hurries it.
            var wasCut = false;
            await Begin(delay - 0.2);
            CheckEnds(delay);
            await Seconds(0.4);
            Check(!IsEndingTurn, $"It does not last more than {delay} s");
            await UntilReady();
            Check(_map.Battle.State.Turn == 2);

            await Begin(0.6);
            await device.Back();
            Check(_map.Battle.Step == BattleStep.Free, $"It can be canceled in {delay} s");
            await Seconds(2 * delay);
            Check(_map.Battle.Step == BattleStep.Free && _map.Battle.State.Turn == 1);

            // The mouse only cancels.
            if (device is not Mouse)
            {
                await Begin(0.4);
                await device.Hurry();
                Check(_map.Battle.Step == BattleStep.Busy && wasCut, $"It can be hurried in {delay} s");
                await UntilReady();
                Check(_map.Battle.State.Turn == 2);
            }

            // Goes on until some seconds after the notice appears, because the last order takes a while to return.
            async Task Begin(double seconds)
            {
                await OpenGameToEndTurn(delay);
                var hasPassed = false;
                wasCut = false;
                _map.Interface.ChildEnteredTree += node =>
                {
                    if (node is EndTurnNotice)
                    {
                        GetTree().CreateTimer(seconds).Timeout += () => hasPassed = true;
                        var isAlmostOver = false;
                        GetTree().CreateTimer(delay - 0.1).Timeout += () => isAlmostOver = true;
                        node.TreeExiting += () => wasCut = !isAlmostOver;
                    }
                };
                Restart(OnlyLeft(_map.Battle.State, 1));
                await ActWithNoish(device);
                for (var i = 0; !hasPassed && i < 200; i++)
                {
                    await Frames(1);
                }

                Check(hasPassed && IsEndingTurn);
            }
        }

        DeleteSettings();
    }

    /// <summary>Without a wait, the last order ends the turn.</summary>
    private async Task CheckEndAtOnce(Device device)
    {
        await OpenGameToEndTurn(0);
        Restart(OnlyLeft(_map.Battle.State, 1));
        await ActWithNoish(device);
        CheckEnds(0);
        DeleteSettings();
    }

    /// <summary>What is chosen when nobody is left counts once the menus are closed, unless the player has kept the turn.</summary>
    private async Task CheckEndDelayChanges(Device device)
    {
        // The game has read the options, so what the player chooses there is what turns it off.
        await OpenGameToEndTurn(EndDelay);
        await Choose("Off");
        var start = _map.Battle.State;
        Restart(OnlyLeft(start, 1));
        await ActWithNoish(device);
        Check(_map.Battle.Step == BattleStep.Free);
        // Passing by the others does nothing.
        await Choose("After 3 s", "Off");
        await Seconds(1);
        Check(_map.Battle.Step == BattleStep.Free && !_hasSeenEndTurnNotice && _map.Battle.State.Turn == 1);
        await Choose("At once");
        await UntilReady();
        CheckEnds(0);

        await OpenGameToEndTurn(GameSettings.LongestEndDelay);
        Restart(OnlyLeft(start, 1));
        await ActWithNoish(device);
        await Seconds(0.5);
        await device.Back();
        foreach (var value in new[] { "Off", "At once", "After 1 s" })
        {
            await Choose(value);
            await Seconds(1.5);
            Check(_map.Battle.Step == BattleStep.Free && _map.Battle.State.Turn == 1, $"The turn that the player kept, with {value}");
        }

        await EndTurn(device);
        DeleteSettings();

        async Task Choose(params string[] values)
        {
            await device.OpenMapMenu();
            await device.ChooseOption("Options");
            foreach (var value in values)
            {
                await ChooseEndOfTurn(device, value);
            }

            await Seconds(0.5);
            Check(_map.Battle.Step == BattleStep.Menu && _map.Battle.State.Turn == 1);
            await device.Back();
            await device.Back();
        }
    }
}
