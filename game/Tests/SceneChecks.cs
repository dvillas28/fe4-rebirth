using System.Text.Json;
using Fe4.Core;
using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;
using Fe4.Game.Map;
using Fe4.Game.Play;
using Godot;

namespace Fe4.Game.Tests;

/// <summary>The part of the checks that watches the events of the chapter.</summary>
public partial class InputCheck
{
    // Those of the opening, of the first turns and of what is told below.
    private const int TalksOfEvents = 32;

    private ScenePlayer Scene => _map.Battle.Playback.Scene;

    /// <summary>Every conversation of the prologue, in both languages, has to be seen whole before the player goes on.</summary>
    private void CheckConversationsFit()
    {
        var conversations = DialogueData.Load(Path.Combine(DataFolder, "chapters", "prologue-dialogue.json")).Conversations;
        var events = ChapterEvents.Load(
            Path.Combine(DataFolder, "chapters", "prologue-events.json"),
            ChapterData.Load(Path.Combine(DataFolder, "chapters", "prologue.json")));
        var names = events.Opening.OfType<ShowCastleName>().Select(name => name.Text).ToHashSet();
        Check(conversations.Count == 40 && names.Count == 2 && events.HomeLines.Length == 2);
        // What a couple says at home is seen together.
        var atHome = events.HomeLines.SelectMany(lines => new[] { lines.Greeting, lines.Reply }).ToHashSet();
        var meetings = events.HomeLines.Zip(events.HomeLines.Reverse()).Select(pair =>
        {
            var (greeting, reply) = (conversations[pair.First.Greeting], conversations[pair.Second.Reply]);
            return KeyValuePair.Create(
                pair.First.Greeting,
                new Conversation([.. greeting.Japanese, .. reply.Japanese], [.. greeting.English!, .. reply.English!]));
        });
        foreach (var (number, conversation) in conversations
            .Where(entry => !names.Contains(entry.Key) && !atHome.Contains(entry.Key)).Concat(meetings))
        {
            foreach (var cues in new[] { conversation.Japanese, conversation.English! })
            {
                var font = LabelText.FontFor(string.Concat(cues.OfType<DialogueText>().Select(text => text.Text)), DialogueSide.FontSize);
                foreach (var isHurried in new[] { false, true })
                {
                    var pages = PagesOf(new DialogueScript(cues, 3), isHurried);
                    var lines = pages.SelectMany(page => page).Where(line => line.Length > 0).ToHashSet();
                    var missing = LinesOf(cues).FirstOrDefault(line => !lines.Contains(line));
                    Check(missing is null, $"conversation {number} loses \"{missing}\"");
                    var widest = lines.MaxBy(line => WidthOf(font, line))!;
                    Check(
                        WidthOf(font, widest) <= DialogueSide.TextWidth,
                        $"conversation {number} does not fit: \"{widest}\" takes {WidthOf(font, widest)}");
                    Check(lines.All(line => LabelText.LineFor(font, line).All(letter => font.HasChar(letter))), $"conversation {number} has unknown letters");
                }
            }
        }

        static float WidthOf(Font font, string line) => font.GetStringSize(LabelText.LineFor(font, line), fontSize: DialogueSide.FontSize).X;

        // What both boxes have each time that it waits for the player.
        static List<IReadOnlyList<string>> PagesOf(DialogueScript script, bool isHurried)
        {
            var pages = new List<IReadOnlyList<string>>();
            while (!script.IsOver)
            {
                if (script.IsWaiting)
                {
                    pages.Add([.. script.Left.Lines, .. script.Right.Lines]);
                    script.Accept();
                }

                if (isHurried)
                {
                    script.Accept();
                }
                else
                {
                    script.Tick();
                }
            }

            return pages;
        }

        // Each line as the script has it.
        static List<string> LinesOf(IEnumerable<DialogueCue> cues)
        {
            var lines = new List<string> { "" };
            foreach (var cue in cues)
            {
                if (cue is DialogueText text)
                {
                    lines[^1] += text.Text;
                }
                else if (cue is DialogueCommand command && LetterGaps.Of(command.Action) is { } gap)
                {
                    lines[^1] += gap;
                }
                else if (cue is not DialoguePause)
                {
                    lines.Add("");
                }
            }

            return [.. lines.Where(line => line.Length > 0)];
        }
    }

    /// <summary>Goes on with a conversation, and leaves one and then the whole event.</summary>
    private async Task CheckSceneInput(SceneInput input)
    {
        await OpenGameToWatch();
        Check(Screens.Sound.Song == "chapter-intro");
        Check(_map.Battle.Step == BattleStep.Busy && Scene.IsInEvent && Scene.Darkness > 0);
        Check(_map.Battle.State.Units.Any(unit => Scene.IsHidden(unit.Id)));
        var first = await UntilTalking(null);
        await UntilWaiting(first, isWaiting: false);
        for (var i = 0; i < 60 && !Screens.Sound.Letters.Playing; i++)
        {
            await Frames(1);
        }

        Check(Screens.Sound.Letters.Playing, "A conversation without the sound of its letters");

        // Once shows the rest of the text, and twice goes on.
        await input.Accept();
        Check(first.IsWaiting && first.Left.Lines.Concat(first.Right.Lines).Any(line => line.Length > 0));
        var page = string.Join("|", first.Left.Lines.Concat(first.Right.Lines));
        await Seconds(1);
        Check(first.IsWaiting && page == string.Join("|", first.Left.Lines.Concat(first.Right.Lines)));
        await input.Accept();
        Check(!first.IsWaiting || page != string.Join("|", first.Left.Lines.Concat(first.Right.Lines)));

        await input.SkipConversation();
        Check(first.IsOver && Scene.IsInEvent && !Scene.IsSkipping);
        var second = await UntilTalking(first);
        Check(!second.IsOver && _map.Battle.Step == BattleStep.Busy);
        await input.SkipEvent();
        Check(second.IsOver && !Scene.IsInEvent);
        // The turn is still announced.
        await Seconds(1.5);
        Check(_map.Battle.Step == BattleStep.Free);
        Check(Screens.Sound.Song == "prologue" && !Screens.Sound.IsWalking);
        CheckThatNothingIsLeft();
        CheckThatTheMapIsRight();

        // Nothing more happens with the event over.
        await input.SkipEvent();
        Check(_map.Battle.Step == BattleStep.Free && !Scene.IsSkipping);
    }

    /// <summary>Watches the events of the prologue, and then skips them. Both have to leave the game the same.</summary>
    private async Task CheckSkippedEvents()
    {
        var (watched, talks) = await PlayEvents(isWatching: true);
        var (skipped, _) = await PlayEvents(isWatching: false);
        Check(talks == TalksOfEvents, $"{talks} conversations were seen");
        Check(watched.Count == skipped.Count);
        foreach (var ((name, one), (_, other)) in watched.Zip(skipped))
        {
            Check(one == other, $"skipping \"{name}\" does not leave the same: {Difference(one, other)}");
        }

        GD.Print($"{watched.Count} moments are the same after watching and after skipping, with {talks} conversations.");

        static string Difference(string one, string other)
        {
            var place = Math.Max(0, one.Zip(other).TakeWhile(pair => pair.First == pair.Second).Count() - 40);
            return $"{one[place..Math.Min(one.Length, place + 120)]} / {other[place..Math.Min(other.Length, place + 120)]}";
        }
    }

    /// <summary>Returns how the game is after each event, and how many conversations were seen.</summary>
    private async Task<(List<(string Name, string Game)> Moments, int Talks)> PlayEvents(bool isWatching)
    {
        await OpenGameToWatch();
        var moments = new List<(string, string)>();
        var save = "";
        var (heardPrecombat, heardWalkers) = (false, false);
        var seen = new HashSet<DialogueScript>();
        await Watch(() => _map.Battle.Step != BattleStep.Busy);
        Keep("opening");
        for (var turn = 2; turn <= 3; turn++)
        {
            await Tap(PhysicalKey(Key.M));
            await new Keyboard(this).ChooseOption("End turn");
            await Watch(() => _map.Battle.Step != BattleStep.Busy);
            Check(_map.Battle.State.Turn == turn);
            Keep($"turn {turn}");
        }

        // The rest needs more than a few turns, so it is told that it happened.
        var data = GameData.Load(DataFolder);
        var chapter = ChapterData.Load(Path.Combine(DataFolder, "chapters", "prologue.json"));
        var holyBlood = HolyBloodData.Load(Path.Combine(DataFolder, "holy-blood.json"));
        var runner = new EventRunner(
            ChapterEvents.Load(Path.Combine(DataFolder, "chapters", "prologue-events.json"), chapter),
            chapter,
            new BattleSetup(data, holyBlood),
            TerrainData.Load(Path.Combine(DataFolder, "terrain.json")),
            holyBlood,
            data.Items);
        Occurrence[] occurrences =
        [
            new CharactersTalked(17, 1),
            new CharactersTalked(10, 1),
            new CharactersTalked(14, 1),
            new CharactersTalked(6, 1),
            new VillageVisited(1, 3),
            new VillageVisited(1, 4),
            new VillageVisited(1, 5),
            new VillageVisited(1, 6),
            new VillageVisited(1, 7),
            new HomeCastleEntered(1, 0),
            new CharactersFought(0, 1, 1, 64),
            new CharactersFought(0, 7, 1, 64),
            new CharactersFought(0, 1, 1, 65),
            new CastleSeized(0, 1),
            new PhaseBegan(5, 1),
            new PhaseBegan(5, 3),
            new CharactersTalked(1, 260),
            new CharacterLost(6, 0),
            new CharacterLost(5, 0),
            new CastleSeized(0, 2),
        ];
        var state = _map.Battle.State;
        foreach (var happened in occurrences)
        {
            var events = new List<BattleEvent>();
            var after = runner.Tell(state, happened, events);
            Check(events.Count > 0, $"nothing happens with {happened}");
            // As in the battle, the result is there before it is shown.
            _map.Battle.Restart(after);
            var show = _map.Battle.Playback.Show(events, state, after);
            await Watch(() => show.IsCompleted);
            await show;
            var before = save;
            Keep(happened.ToString());
            // Some only have something to say.
            Check(save == before == ReferenceEquals(state, after), $"what is compared does not tell what {happened} changes");
            state = after;
        }

        // Only the last one, which wins the chapter, is not compared as a saved game.
        Check(state.Outcome == BattleOutcome.Won && save == nameof(BattleOutcome.Won));
        Check(moments.Count(moment => moment.Item2.EndsWith(save)) == 1);

        if (isWatching)
        {
            Check(heardPrecombat && heardWalkers);
        }

        return (moments, seen.Count);

        async Task Watch(Func<bool> isDone)
        {
            for (var i = 0; !isDone(); i++)
            {
                if (i == 40_000)
                {
                    throw new InvalidOperationException("An event does not end.");
                }

                heardWalkers |= Scene.WalkerCount > 0 && Screens.Sound.IsWalking;
                if (Scene.Conversation is { } script)
                {
                    heardPrecombat |= Screens.Sound.Song == "precombat" && Screens.Sound.Music.Playing;
                    seen.Add(script);
                    if (script.IsWaiting)
                    {
                        Scene.Accept();
                    }
                }

                if (!isWatching)
                {
                    Scene.SkipEvent();
                }

                if (!Scene.IsInEvent)
                {
                    _map.Battle.Playback.Hurry();
                }

                await Frames(1);
            }

            await Frames(2);
        }

        void Keep(string name)
        {
            CheckThatNothingIsLeft();
            CheckThatTheMapIsRight();
            var now = _map.Battle.State;
            // A battle that is over cannot be saved.
            save = now.CanSave ? JsonSerializer.Serialize(_map.Battle.Save()) : now.Outcome.ToString();
            Check(!Screens.Sound.IsWalking);
            // A jingle may go on after what it is about.
            var isQuiet = Screens.Sound.IsQuiet && !Screens.Sound.Jingles.Playing;
            moments.Add((name, $"{Screens.Sound.Song} {isQuiet}\n{DescribeMap()}\n{save}"));
        }
    }

    /// <summary>Who has something to say says it from the menu.</summary>
    private async Task CheckTalks(Device device)
    {
        await OpenGame();
        await EndTurn(device);
        await EndTurn(device);
        var state = _map.Battle.State;
        var (sigurd, quan) = (state.Unit(0), state.Units.Single(unit => unit.Character.Id == 6));
        Check(quan.TalkTargetId == sigurd.Character.Id);
        Tile[] around =
        [
            .. new Tile[] { new(-1, 0), new(1, 0), new(0, 1), new(0, -1) }
                .Select(step => new Tile(sigurd.Position.X + step.X, sigurd.Position.Y + step.Y))
                .Where(tile => state.UnitAt(tile) is null),
        ];
        Restart(state.With(quan with { Position = around[0] }));
        await device.Choose(VectorOf(around[0]));
        await device.Choose(VectorOf(around[0]));
        await UntilReady();
        // As in the original, right before waiting.
        Check(MenuText.Contains("Talk|Wait"));
        await device.ChooseOption("Talk");
        Check(MenuText == "Sigurd" && _map.Cursor.Tile == VectorOf(sigurd.Position));
        await device.Back();
        Check(MenuText.Contains("Talk|Wait") && _map.Cursor.Tile == VectorOf(around[0]));
        await device.ChooseOption("Talk");
        await device.ChooseOption("Sigurd");
        var script = await UntilTalking(null);
        Check(script.Left.IsOpen && _map.Battle.Step == BattleStep.Busy);
        await UntilReady();
        CheckThatNothingIsLeft();
        Check(_map.Battle.State.Unit(quan.Id) is { TalkTargetId: null });

        // What the chapter waits for goes first.
        var priest = new BattleSetup(GameData.Load(DataFolder), HolyBloodData.Load(Path.Combine(DataFolder, "holy-blood.json")))
            .Create(state.NextUnitId, new UnitPlacement(260, around[0].X, around[0].Y, 3, IsLeader: true, Ai: null, Formation: null));
        var guest = state.WithArrival(priest);
        _map.Units.Add(priest, Allegiance.Neutral);
        Restart(guest);
        await device.Choose(VectorOf(sigurd.Position));
        await device.Choose(VectorOf(sigurd.Position));
        await UntilReady();
        Check(MenuText.StartsWith("Talk|"));
        await device.ChooseOption("Talk");
        await device.ChooseOption(Names.Of(priest));
        await UntilReady();
        Check(_map.Battle.State.AllUnits.All(unit => unit.Character.Id != 260));
        Check(_map.Battle.State.Unit(sigurd.Id).Inventory.Length == sigurd.Inventory.Length + 1);
    }

    /// <summary>Who arrives home talks with who it loves, once. Skipping it leaves the same.</summary>
    private async Task CheckMeetingAtHome(Device device, SceneInput input)
    {
        const int Meeting = 5;
        var games = new List<string>();
        foreach (var isSkipping in new[] { false, true })
        {
            await OpenGame();
            await EndTurn(device);
            await EndTurn(device);
            var (quan, ethlyn) = (UnitOf(6), UnitOf(17));
            await GoHome(ethlyn);
            await UntilReady();
            Check(!_map.Battle.State.LastingEvents.Contains(Meeting));

            await GoHome(quan);
            var script = await UntilTalking(null);
            Check((script.Left.IsOpen, script.Left.Portrait) == (true, 6) && (script.Right.IsOpen, script.Right.Portrait) == (true, 17));
            if (isSkipping)
            {
                await input.SkipEvent();
                Check(script.IsOver);
            }
            else
            {
                await UntilWaiting(script, isWaiting: true);
                Check(script.IsWaiting && !script.IsOver);
                Check(script.Said.Select(turn => turn.Portrait).SequenceEqual([6, 17]));
                Check(script.Active == script.Right && script.Left.Lines[0].Length > 0 && script.Right.Lines[0].Length > 0);
                await input.Accept();
                Check(script.IsOver && !Scene.IsSkipping);
            }

            // It has to end by itself, so nothing here may skip it.
            for (var i = 0; i < 1000 && _map.Battle.Step == BattleStep.Busy; i++)
            {
                await Frames(1);
            }

            Check(_map.Battle.Step == BattleStep.Free, "the meeting at home does not end");
            CheckThatNothingIsLeft();
            CheckThatTheMapIsRight();
            Check(_map.Battle.State.LastingEvents.Contains(Meeting) && _map.Battle.State.UnitsInside.Length == 2);
            // It cannot be saved until the next turn.
            await EndTurn(device);
            games.Add($"{DescribeMap()}\n{JsonSerializer.Serialize(_map.Battle.Save())}");
        }

        Check(games[0] == games[1], "skipping the meeting at home does not leave the same");

        BattleUnit UnitOf(int character) => _map.Battle.State.Units.Single(unit => unit.Character.Id == character);

        async Task GoHome(BattleUnit unit)
        {
            await device.Choose(VectorOf(unit.Position));
            await device.Choose(HomeGate);
            await UntilReady();
            await device.ChooseOption("Enter");
        }
    }

    /// <summary>The scenes leave no windows, sprites or darkness.</summary>
    private void CheckThatNothingIsLeft()
    {
        Check(Scene.Conversation is null && Scene.WalkerCount == 0 && Scene.Darkness == 0 && !Scene.IsInEvent);
        Check(Scene.Layer.GetChildren().All(child => child is not (DialogueView or MessageWindow)));
        Check(Scene.Layer.GetChildren().OfType<SkipButtons>().All(buttons => !buttons.Visible));
    }

    /// <summary>Tells all that the player can see on the map.</summary>
    private string DescribeMap()
    {
        var units = _map.Units.GetChildren().OfType<MapUnit>().OrderBy(unit => unit.Unit.Id)
            .Select(unit => $"{unit.Unit.Id} {unit.Unit.Character.Id} {unit.Tile} {unit.Position} {unit.Visible} {unit.IsGray} {unit.IsWalking}");
        var tiles = _map.View.GetUsedCells().OrderBy(cell => cell.Y).ThenBy(cell => cell.X).Select(cell => $"{_map.View.GetCellSourceId(cell)}{_map.View.GetCellAtlasCoords(cell)}");
        return string.Join(
            "\n",
            $"camera {Frame.Left} {Frame.Top} {Frame.Zoom}, cursor {_map.Cursor.Tile}",
            string.Join("\n", units),
            string.Concat(tiles));
    }

    private async Task<DialogueScript> UntilTalking(DialogueScript? before)
    {
        for (var i = 0; i < 10_000; i++)
        {
            if (Scene.Conversation is { } script && script != before)
            {
                return script;
            }

            await Frames(1);
        }

        throw new InvalidOperationException("No conversation begins.");
    }

    private async Task UntilWaiting(DialogueScript script, bool isWaiting)
    {
        // Some letters have to be there.
        for (var i = 0; i < 2000 && (script.IsWaiting != isWaiting || script.Active.Lines[0].Length < 3); i++)
        {
            await Frames(1);
        }
    }

    /// <summary>One way to go on with an event.</summary>
    private sealed record SceneInput(Func<Task> Accept, Func<Task> SkipConversation, Func<Task> SkipEvent);

    private SceneInput[] SceneInputs()
    {
        var mouse = new Mouse(this);
        return
        [
            new SceneInput(() => mouse.Click(new Vector2(640, 360), MouseButton.Left), () => ClickButton("Skip"), () => ClickButton("Skip event")),
            new SceneInput(
                () => Tap(PhysicalKey(Key.Enter)), () => Tap(PhysicalKey(Key.M)), () => Tap(PhysicalKey(Key.F))),
            new SceneInput(
                () => Tap(new InputEventJoypadButton { ButtonIndex = JoyButton.A }),
                () => Tap(new InputEventJoypadButton { ButtonIndex = JoyButton.Start }),
                () => Tap(new InputEventJoypadButton { ButtonIndex = JoyButton.Back })),
        ];

        // Once the event is over there is no button to press.
        Task ClickButton(string text) => LabelsIn(Scene.Layer).SingleOrDefault(label => label.Text == text && label.IsVisibleInTree()) is { } label
            ? mouse.Click(label.GetGlobalRect().GetCenter(), MouseButton.Left)
            : Task.CompletedTask;
    }
}
