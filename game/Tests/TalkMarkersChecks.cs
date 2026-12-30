using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Game.Map;
using Fe4.Game.Play;
using Godot;

namespace Fe4.Game.Tests;

/// <summary>The option that marks who can talk with whom.</summary>
public partial class InputCheck
{
    private TalkMarks Marks => _map.Talks;

    private static void UseTalkMarkers(bool isOn)
    {
        var settings = GameSettings.Load();
        settings.ShowsTalks = isOn;
        settings.Save();
    }

    private BattleUnit UnitOfCharacter(int character) => _map.Battle.State.AllUnits.Single(unit => unit.Character.Id == character);

    /// <summary>Checks who has a mark, by character: with an asterisk if it is gold, and then those with an arrow.</summary>
    private void CheckMarks(string expected, string where)
    {
        var state = _map.Battle.State;
        var balloons = Marks.Balloons.Select(balloon => $"{state.Unit(balloon.UnitId).Character.Id}{(balloon.IsGold ? "*" : "")}");
        var marks = $"{string.Join(" ", balloons)} > {string.Join(" ", Marks.Arrows.Select(id => state.Unit(id).Character.Id))}";
        Check(Marks.IsShown && marks == expected, $"The marks {where} are {marks}, and not {expected}");
    }

    private async Task PointAt(Vector2I tile)
    {
        _map.Camera.ReleaseMouse();
        _map.Cursor.PlaceAt(tile);
        await Frames(3);
    }

    private async Task CheckTalkMarkers(Device device)
    {
        var empty = new Vector2I(56, 15);
        // It is off until the player asks for it.
        await OpenGame();
        await EndTurn(device);
        await EndTurn(device);
        var (azel, quan) = (VectorOf(UnitOfCharacter(10).Position), VectorOf(UnitOfCharacter(6).Position));
        await PointAt(azel);
        Check(!Marks.IsShown && !Marks.Visible && PanelText.StartsWith("Azel|") && !PanelText.Contains("talk"));

        await device.OpenMapMenu();
        await device.ChooseOption("Options");
        await device.ChooseOption("Talk markers");
        Check(MenuText == OptionsText(talks: "On") && GameSettings.Load().ShowsTalks);
        await device.Back();
        await device.Back();
        await PointAt(empty);
        await Seconds(0.3);
        Check(Marks.Visible && Marks.Modulate.A == 1);
        CheckMarks("10 14 6 17 > ", "with nobody under the cursor");
        // Over the units, and below the cursor and the bars.
        Check(Marks.ZIndex == 1 && Marks.GetIndex() > _map.Units.GetIndex() && _map.Cursor.ZIndex > Marks.ZIndex);

        await PointAt(azel);
        CheckMarks("14 6 17 10* > 1", "with the cursor on Azel");
        Check(PanelText.EndsWith("|Can talk to Sigurd"));
        // Only the others can start, so nothing points at anybody.
        await PointAt(Sigurd);
        CheckMarks("10* 14* 6* 17* > ", "with the cursor on Sigurd");
        Check(PanelText.StartsWith("Sigurd|") && !PanelText.Contains("talk"));

        // Once chosen, wherever the cursor goes.
        await device.Choose(quan);
        await PointAt(empty);
        CheckMarks("10 14 17 6* > 1", "with Quan chosen");
        await device.Back();
        CheckMarks("10 14 6 17 > ", "after canceling");

        // The mark goes with whoever walks, and is gone while they talk and after that.
        var (state, sigurd) = (_map.Battle.State, _map.Battle.State.Unit(0));
        var free = new Tile[] { new(0, 1), new(-1, 0), new(1, 0) }
            .Select(step => new Tile(sigurd.Position.X + step.X, sigurd.Position.Y + step.Y)).First(tile => state.UnitAt(tile) is null);
        var talker = UnitOfCharacter(6).Id;
        await device.Choose(quan);
        await device.Choose(VectorOf(free));
        await UntilReady();
        CheckMarks("10 14 17 6* > 1", "with the menu of Quan");
        Check(Marks.BalloonOf(talker) is { } balloon && balloon.Position == VectorOf(free) * MapFrame.TileSize + new Vector2I(9, -18));
        await device.ChooseOption("Talk");
        await device.ChooseOption("Sigurd");
        await UntilTalking(null);
        await Seconds(0.3);
        Check(_map.Battle.Step == BattleStep.Busy && !Marks.IsShown && !Marks.Visible);
        await UntilReady();
        await PointAt(VectorOf(free));
        CheckMarks("10 14 17 > ", "after talking");
        Check(PanelText.StartsWith("Quan|") && !PanelText.Contains("talk"));

        // Who falls takes theirs away.
        Restart(_map.Battle.State.WithUnits(_map.Battle.State.Units.Where(unit => unit.Character.Id != 10)));
        CheckMarks("14 17 > ", "without Azel");

        await device.OpenMapMenu();
        await CheckWithoutMarks(() => device.ChooseOption("End turn"), "The turn of the others");
        Check(Marks.IsShown);
        await device.OpenMapMenu();
        await device.ChooseOption("Options");
        await device.ChooseOption("Talk markers");
        Check(!Marks.IsShown && !GameSettings.Load().ShowsTalks);
        DeleteSettings();
    }

    /// <summary>
    /// Does something and waits until the player can go on, looking at every frame meanwhile in which the game is busy, from the
    /// first one.
    /// </summary>
    /// <returns>How many frames it saw.</returns>
    private async Task<int> WatchWhileBusy(Func<Task> action, Action look)
    {
        var frames = 0;
        GetTree().ProcessFrame += Look;
        try
        {
            await action();
            await UntilReady();
        }
        finally
        {
            GetTree().ProcessFrame -= Look;
        }

        return frames;

        void Look()
        {
            if (_map.Battle.Step == BattleStep.Busy)
            {
                frames++;
                look();
            }
        }
    }

    /// <summary>Checks that the marks go away as soon as an order is given, and do not come back until the player can go on.</summary>
    private async Task CheckWithoutMarks(Func<Task> order, string what)
    {
        var (fading, isGone, seen) = (0, false, 0);
        var frames = await WatchWhileBusy(order, () =>
        {
            isGone |= !Marks.Visible;
            // They take a moment to go, but only once.
            seen += Marks.IsShown || (Marks.Visible && (isGone || ++fading > 10)) ? 1 : 0;
        });
        Check(frames > 5 && isGone && seen == 0, $"{what} has marks in {seen} frames of {frames}");
    }

    private async Task CheckTalkMarkersInAFight()
    {
        UseTalkMarkers(true);
        await OpenGame();
        Restart(_map.Battle.State.With(_map.Battle.State.Unit(1) with { TalkTargetId = 1 }));
        await Seconds(0.3);
        Check(Marks.Visible);
        var keyboard = new Keyboard(this);

        // Whoever walks to where its menu opens is still the one chosen.
        await keyboard.Choose(NoishStart);
        var frames = await WatchWhileBusy(() => keyboard.Choose(new Vector2I(54, 13)), () =>
        {
            Check(Marks.Visible);
            CheckMarks("2* > 1", "while who is chosen walks");
        });
        Check(frames > 5, $"The walk was seen in {frames} frames");
        await keyboard.Back();
        await keyboard.Back();
        await keyboard.Choose(Sigurd);
        await keyboard.Choose(Barbarian);
        Check(_map.Battle.Step == BattleStep.Forecast);
        CheckMarks("2* > ", "with the forecast");
        await CheckWithoutMarks(() => keyboard.Confirm(Barbarian), "The fight");
        CheckMarks("2* > ", "in the second move");
        DeleteSettings();
    }

    /// <summary>One that the chapter has, with somebody of another army.</summary>
    private async Task CheckTalkMarkersOfTheChapter()
    {
        UseTalkMarkers(true);
        await OpenGame();
        CheckMarks(" > ", "at the beginning");
        var tile = new Vector2I(56, 14);
        var guest = new BattleSetup(GameData.Load(DataFolder), HolyBloodData.Load(Path.Combine(DataFolder, "holy-blood.json")))
            .Create(_map.Battle.State.NextUnitId, new UnitPlacement(260, tile.X, tile.Y, 3, IsLeader: true, Ai: null, Formation: null));
        _map.Units.Add(guest, Allegiance.Neutral);
        Restart(_map.Battle.State.WithArrival(guest));
        await PointAt(Sigurd);
        CheckMarks("1* > 260", "with the cursor on who can start");
        Check(PanelText.EndsWith($"|Can talk to {Names.Of(guest)}"));
        // The player cannot start from the other side, whether they look at it or choose it.
        await PointAt(tile);
        CheckMarks("1* > ", "with the cursor on the other");
        await new Keyboard(this).Choose(tile);
        Check(_map.Battle.Step == BattleStep.Looking);
        await PointAt(new Vector2I(56, 16));
        CheckMarks("1* > ", "with the range of the other");
        await new Keyboard(this).Back();

        // Two inside the same castle have their balloons in the same place, and the last one is in front.
        var state = _map.Battle.State;
        Restart(state.With(Home(state.Unit(0))).With(Home(state.Unit(1)) with { TalkTargetId = 1 }));
        await PointAt(tile);
        CheckMarks("2 1* > ", "with two inside and the cursor on the other");
        Check(Marks.BalloonOf(0) == Marks.BalloonOf(1));
        DeleteSettings();
    }

    /// <summary>Whoever is inside has the mark over the castle, which is not seen with the castle open.</summary>
    private async Task CheckTalkMarkersInTheCastle()
    {
        UseTalkMarkers(true);
        await OpenGame();
        var keyboard = new Keyboard(this);
        var state = _map.Battle.State;
        // Noish wants to talk to Sigurd.
        state = state.With(state.Unit(1) with { TalkTargetId = 1 });
        Restart(state.With(Home(state.Unit(0))));
        await PointAt(NoishStart);
        CheckMarks("2* > 1", "with who listens inside");
        var castle = state.Locations.Single(place => place.Id == 0);
        var corner = new Vector2I(castle.X, castle.Y) * MapFrame.TileSize;
        Check(Marks.ArrowOf(0) is { } arrow && new Rect2I(corner - new Vector2I(0, 16), 16, 32).Encloses(arrow));

        Restart(state.With(Home(state.Unit(1))));
        await PointAt(Sigurd);
        CheckMarks("2* > ", "with who talks inside");
        Check(Marks.BalloonOf(1) is { } balloon && balloon.Position == corner + new Vector2I(9, -12));
        foreach (var view in Enum.GetValues<CastleView>())
        {
            var settings = GameSettings.Load();
            settings.CastleView = view;
            settings.Save();
            await OpenGame();
            state = _map.Battle.State;
            // With two weapons, to choose between them later.
            var noish = state.Unit(1);
            Restart(state.With(Home(noish with { TalkTargetId = 1, Inventory = noish.Inventory.Add(noish.Inventory[0]) })));
            Check(Marks.IsShown);
            await keyboard.Choose(HomeGate);
            Check(!Marks.IsShown, $"The marks in the castle, {view}");
            await keyboard.Back();
            Check(_map.Battle.Step == BattleStep.Free && Marks.IsShown, $"The marks after the castle, {view}");

            // Whoever takes the place of the guard from inside is shown there before confirming it.
            state = _map.Battle.State;
            Restart(state.WithAllUnits(state.AllUnits.Where(unit => unit.Id != ArdenId)));
            await keyboard.Choose(HomeGate);
            await keyboard.Accept();
            await (view == CastleView.Full ? keyboard.ChooseCommand("Guard") : keyboard.ChooseOption("Guard"));
            await PointAt(new Vector2I(56, 15));
            Check(_map.Battle.Step == BattleStep.Menu, $"The step while guarding, {view}: {_map.Battle.Step}");
            CheckMarks("2* > 1", $"while guarding from inside, {view}");
            await keyboard.ChooseOption("Equip");
            CheckMarks("2* > 1", $"with the weapons of who guards, {view}");
        }

        DeleteSettings();
    }

    /// <summary>In the first row and the last column, they stay on the map.</summary>
    private async Task CheckTalkMarkersAtTheEdges()
    {
        UseTalkMarkers(true);
        await OpenGame();
        var state = _map.Battle.State;
        var map = new Rect2I(0, 0, state.Map.Width * MapFrame.TileSize, state.Map.Height * MapFrame.TileSize);
        Restart(state.With(state.Unit(1) with { TalkTargetId = 1, Position = new Tile(state.Map.Width - 1, 0) })
            .With(state.Unit(0) with { Position = new Tile(0, 0) }));
        Check(Marks.BalloonOf(1) is { } balloon && map.Encloses(balloon) && balloon.End.X == map.End.X && balloon.Position.Y == 0);
        Check(Marks.ArrowOf(0) is { } arrow && map.Encloses(arrow) && arrow.Position.Y == 0);
        await Frames(2);
        DeleteSettings();
    }

    /// <summary>What happens is the same, with its random numbers, with the marks and without them.</summary>
    private async Task CheckTalkMarkersChangeNothing()
    {
        List<string> turns = [];
        foreach (var isOn in new[] { false, true })
        {
            UseTalkMarkers(isOn);
            await OpenGame();
            var keyboard = new Keyboard(this);
            await EndTurn(keyboard);
            await PointAt(VectorOf(UnitOfCharacter(10).Position));
            Check(Marks.IsShown == isOn && Marks.Arrows.Any() == isOn);
            await EndTurn(keyboard);
            turns.Add(Everything());
        }

        Check(turns[0] == turns[1]);
        DeleteSettings();
    }
}
