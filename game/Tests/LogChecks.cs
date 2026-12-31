using Fe4.Core.Data;
using Fe4.Game.Map;
using Fe4.Game.Menus;
using Fe4.Game.Play;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Tests;

/// <summary>What was said in an event, to read it again.</summary>
public partial class InputCheck
{
    // Of the first event. In them there are letters, walks, the camera, the darkness and a picture.
    private const int FramesOfEvent = 1500;

    private LogWindow Log => Scene.Log!.Window;

    private int LogPlace => Log.List.ScrollVertical;

    private static Dictionary<int, Conversation> TextsOfEvents =>
        DialogueData.Load(Path.Combine(DataFolder, "chapters", "prologue-dialogue.json")).Conversations.ToDictionary();

    private IEnumerable<PixelPanel> EventButtons =>
        Scene.Layer.GetChildren().OfType<SkipButtons>().Single().FindChildren("*", "PanelContainer", true, false).Cast<PixelPanel>();

    private bool HasLogButton => EventButtons.Any(button => LabelsIn(button).Single().Text == "Log" && button.IsVisibleInTree());

    private void UseLog(TextFont? font = null, LetterColor letters = LetterColor.White)
    {
        DeleteSettings();
        var settings = GameSettings.Load();
        (settings.HasConversationLog, settings.Letters) = (true, letters);
        settings.Font = font ?? settings.Font;
        settings.Save();
    }

    /// <summary>In both languages, it has each line that is said, in order and with who says it, and never one that is still to come.</summary>
    private void CheckLogSaysAll()
    {
        var turns = 0;
        foreach (var (number, conversation) in TextsOfEvents)
        {
            foreach (var cues in new[] { conversation.Japanese, conversation.English! })
            {
                var expected = TurnsOf(cues);
                foreach (var isHurried in new[] { false, true })
                {
                    var script = new DialogueScript(cues, 2);
                    var all = string.Concat(expected.SelectMany(turn => turn.Lines).Select(LetterGaps.Without));
                    while (!script.IsOver)
                    {
                        if (isHurried || script.IsWaiting)
                        {
                            script.Accept();
                        }

                        script.Tick();
                        // What is on the screen was said, and what was said is the beginning of all.
                        var said = string.Concat(script.Said.SelectMany(turn => turn.Lines).Select(LetterGaps.Without));
                        Check(all.StartsWith(said, StringComparison.Ordinal), $"{number} says what is still to come: {said}");
                        var written = script.Active.Lines.LastOrDefault(line => !string.IsNullOrWhiteSpace(line));
                        Check(
                            written is null || script.Said.Any(turn => turn.Lines.Contains(written)),
                            $"{number} does not have \"{written}\", which is on the screen");
                    }

                    var found = script.Said.Where(turn => turn.Lines.Any()).ToArray();
                    Check(
                        found.Length == expected.Count && found.Zip(expected).All(pair =>
                            pair.First.Portrait == pair.Second.Portrait && pair.First.Lines.SequenceEqual(pair.Second.Lines)),
                        $"{number} is not whole");
                    turns += found.Length;
                }
            }
        }

        Check(turns > 200, $"There are only {turns} turns");

        // Read apart from the script of the game.
        static List<(int? Portrait, List<string> Lines)> TurnsOf(IEnumerable<DialogueCue> cues)
        {
            var turns = new List<(int? Portrait, bool IsLeft, List<string> Lines)>();
            var faces = new Dictionary<bool, int?> { [true] = null, [false] = null };
            var (isLeft, line) = (true, "");
            foreach (var cue in cues)
            {
                if (cue is DialogueText text)
                {
                    line += text.Text;
                }
                else if (cue is DialogueCommand command && LetterGaps.Of(command.Action) is { } gap)
                {
                    line += gap;
                }
                else if (cue is not (DialoguePause or DialogueCommand { Action: DialogueAction.WaitForInput }))
                {
                    EndLine();
                    switch (cue)
                    {
                        case LoadPortrait portrait:
                            faces[isLeft] = portrait.Id;
                            break;
                        case DialogueCommand { Action: DialogueAction.UnloadPortrait }:
                            faces[isLeft] = null;
                            break;
                        case DialogueCommand { Action: DialogueAction.SelectLeft }:
                            isLeft = true;
                            break;
                        case DialogueCommand { Action: DialogueAction.SelectRight }:
                            isLeft = false;
                            break;
                    }
                }
            }

            EndLine();
            return [.. turns.Select(turn => (turn.Portrait, turn.Lines))];

            void EndLine()
            {
                if (!string.IsNullOrWhiteSpace(line))
                {
                    if (turns.Count == 0 || turns[^1].IsLeft != isLeft || turns[^1].Portrait != faces[isLeft])
                    {
                        turns.Add((faces[isLeft], isLeft, []));
                    }

                    turns[^1].Lines.Add(line);
                }

                line = "";
            }
        }
    }

    /// <summary>Without the option there is no button, and its keys do nothing.</summary>
    private async Task CheckLogOff(LogInput input)
    {
        DeleteSettings();
        await OpenGameToWatch();
        var script = await UntilTalking(null);
        await UntilWaiting(script, isWaiting: true);
        // The mouth goes on for a moment.
        await Seconds(1);
        var before = DescribeEvent();
        Check(!HasLogButton && !Scene.CanOpenLog && EventButtons.Count(button => button.IsVisibleInTree()) == 2);
        await input.Open();
        Check(Scene.Log is null && !GetTree().Paused && before == DescribeEvent());
        Scene.SkipEvent();
        await UntilReady();
    }

    /// <summary>Opens it in the middle of a line, goes through all of it and closes it, with one device.</summary>
    private async Task CheckLog(LogInput input)
    {
        UseLog();
        await OpenGameToWatch();
        var first = await UntilTalking(null);
        await input.Scene.SkipConversation();
        Check(first.IsOver);
        var script = await UntilTalking(first);
        // Enough to fill more than the window.
        for (var i = 0; i < 9; i++)
        {
            await UntilWaiting(script, isWaiting: true);
            script.Accept();
            await Frames(1);
        }

        for (var i = 0; i < 600 && (script.IsWaiting || script.Active.Lines.All(line => line.Length < 3)); i++)
        {
            await Frames(1);
        }

        Check(!script.IsWaiting && !script.IsOver && HasLogButton);
        foreach (var close in input.Close)
        {
            // The mouse and the keys take some frames, in which the event goes on.
            await input.Open();
            Check(Scene.Log is not null && GetTree().Paused && !HasLogButton);
            var before = DescribeEvent();
            var said = TextIn(Log);
            Check(said.StartsWith("Conversation log|Back|") && said.Contains("|Sigurd|") && said.Contains("|Noish|"));
            Check(
                said.EndsWith(LabelText.LineFor(ThemeDB.FallbackFont, script.Said[^1].Lines.Last())),
                "It does not end with what was said last");
            await Frames(3);
            CheckStyled(Log, "the log of an event");
            Check(Log.LastPlace > Log.List.Size.Y && LogPlace == Log.LastPlace, $"It opens at {LogPlace} of {Log.LastPlace}");

            // What leaves the conversation or goes on with it does nothing here, whatever the device is.
            foreach (var other in SceneInputs().Skip(1))
            {
                await other.Accept();
                await other.SkipConversation();
                await other.SkipEvent();
            }

            await new Mouse(this).Click(new Vector2(640, 360), MouseButton.Left);
            await new Mouse(this).Click(new Vector2(1250, 45), MouseButton.Left);
            Scene.SkipEvent();
            Scene.SkipConversation();
            Check(Scene.Log is not null && before == DescribeEvent() && LogPlace == Log.LastPlace);

            var place = LogPlace;
            await input.Move(-1);
            Check(LogPlace < place, "It does not go up");
            for (var i = 0; i < 100 && LogPlace > 0; i++)
            {
                await input.Move(-1);
            }

            Check(LogPlace == 0);
            await input.Move(1);
            Check(LogPlace > 0, "It does not go down");
            for (var i = 0; i < 100 && LogPlace < Log.LastPlace; i++)
            {
                await input.Move(1);
            }

            Check(LogPlace == Log.LastPlace);
            if (input.Page is { } page)
            {
                await page(-1);
                Check(LogPlace < Log.LastPlace && LogPlace > Log.LastPlace - Log.List.Size.Y, "A page skips something");
                await page(1);
                Check(LogPlace == Log.LastPlace);
            }

            before = DescribeEvent();
            string? after = null;
            Scene.Layer.ChildExitingTree += See;
            await close();
            Scene.Layer.ChildExitingTree -= See;
            Check(after == before, $"Closing it changes the event: {before} / {after}");
            Check(Scene.Log is null && !GetTree().Paused && Scene.IsInEvent && !Scene.IsSkipping && !script.IsOver && HasLogButton);

            void See(Node child) => after ??= DescribeEvent();
        }

        Scene.SkipEvent();
        await UntilReady();
        Check(!Scene.CanOpenLog && !HasLogButton);
        CheckThatNothingIsLeft();
        await Tap(PhysicalKey(Key.H));
        Check(Scene.Log is null && _map.Battle.Step == BattleStep.Free);
    }

    /// <summary>It is turned on from the menu of the map, and it is there in the next event.</summary>
    private async Task CheckLogOption()
    {
        DeleteSettings();
        await OpenGame();
        foreach (var device in Devices)
        {
            await device.OpenMapMenu();
            await device.ChooseOption("Options");
            await device.ChooseOption("Conversation log");
            Check(MenuText == OptionsText(log: "On", hint: OptionsMenu.LogHint) && GameSettings.Load().HasConversationLog);
            await device.ChooseOption("Conversation log");
            Check(MenuText == OptionsText(hint: OptionsMenu.LogHint) && !GameSettings.Load().HasConversationLog);
            await device.Back();
            await device.Back();
        }

        await Devices[1].OpenMapMenu();
        await Devices[1].ChooseOption("Options");
        await Devices[1].ChooseOption("Conversation log");
        await Devices[1].Back();
        await Devices[1].ChooseOption("End turn");
        var script = await UntilTalking(null);
        await UntilWaiting(script, isWaiting: true);
        await Tap(PhysicalKey(Key.H));
        // Only this event, and not the one that began the chapter.
        Check(Scene.Log is not null && Log.List.GetChild(0).GetChildCount() == script.Said.Count(turn => turn.Lines.Any()));
        await Tap(PhysicalKey(Key.H));
        Scene.SkipEvent();
        await UntilReady();
    }

    /// <summary>Frame by frame, an event is the same if the player opens it many times and if they do not.</summary>
    private async Task CheckLogStopsTheEvent()
    {
        var scale = Engine.TimeScale;
        Engine.TimeScale = 1;
        var whole = await Watch(isReading: false);
        var read = await Watch(isReading: true);
        Engine.TimeScale = scale;
        var same = whole.Zip(read).TakeWhile(pair => pair.First == pair.Second).Count();
        Check(same == FramesOfEvent, same < FramesOfEvent ? $"It changes in the frame {same}: {whole[same]} / {read[same]}" : "");
        Check(whole.Distinct().Count() > FramesOfEvent / 3, "Almost nothing happens in the event");

        async Task<List<string>> Watch(bool isReading)
        {
            UseLog();
            await OpenGameToWatch();
            var frames = new List<string>();
            for (var i = 0; frames.Count < FramesOfEvent; i++)
            {
                if (isReading && i % 37 == 0)
                {
                    // Longer than most waits of the event.
                    Scene.OpenLog();
                    var before = DescribeEvent();
                    await Frames(i % 5 * 20 + 1);
                    Check(before == DescribeEvent(), "The event goes on with it open");
                    PressLog();
                    Check(Scene.Log is null);
                }

                await Frames(1);
                frames.Add(DescribeEvent());
                if (i % 90 == 89)
                {
                    Scene.Accept();
                }
            }

            Scene.SkipEvent();
            await UntilReady();
            return frames;
        }

        // At once, without the frames that a made-up key takes.
        void PressLog() => GetViewport().PushInput(new InputEventAction { Action = "conversation_log", Pressed = true });
    }

    /// <summary>The music, the letters and the steps stop, and go on from the same place. Only the menus are heard.</summary>
    private async Task CheckLogStopsTheSound()
    {
        UseLog();
        await OpenGameToWatch();
        await UntilTalking(null);
        var music = Screens.Sound.Music;
        await UntilHeard(() => music.Playing && music.GetPlaybackPosition() > 0);
        var began = Listen();
        await Tap(PhysicalKey(Key.H));
        CheckSounds(began, "menu-open");
        // Those already in the mixer may still go.
        OS.DelayMsec(200);
        await Frames(2);
        var place = music.GetPlaybackPosition();
        for (var i = 0; i < 10; i++)
        {
            OS.DelayMsec(50);
            await Frames(1);
        }

        Check(Mathf.IsEqualApprox(music.GetPlaybackPosition(), place, 0.02f), $"The music goes on from {place} to {music.GetPlaybackPosition()}");
        await Tap(PhysicalKey(Key.H));
        Check(began.SequenceEqual(["menu-open", "cancel"]));
        await UntilHeard(() => music.GetPlaybackPosition() > place + 0.1f);
        Check(music.Playing && music.GetPlaybackPosition() < place + 5, "The music does not go on from where it was");
        Scene.SkipEvent();
        await UntilReady();

        async Task UntilHeard(Func<bool> isHeard)
        {
            for (var i = 0; i < 200 && !isHeard(); i++)
            {
                OS.DelayMsec(10);
                await Frames(1);
            }
        }
    }

    /// <summary>Before anybody speaks, it says so. The button is already there, so that it does not move the others later.</summary>
    private async Task CheckLogWithoutWords()
    {
        UseLog();
        await OpenGameToWatch();
        Check(Scene.IsInEvent && Scene.Conversation is null && HasLogButton);
        await Tap(PhysicalKey(Key.H));
        Check(TextIn(Log) == "Conversation log|Back|Nobody has said anything yet.");
        CheckStyled(Log, "an empty log");
        await Tap(PhysicalKey(Key.H));
        Check(Scene.Log is null);
        Scene.SkipEvent();
        await UntilReady();
    }

    /// <summary>In every size, language and color, each conversation is inside the window, and its button is not over those of the event.</summary>
    private async Task CheckLogFits()
    {
        var names = new HashSet<string>();
        foreach (var size in StyleSizes.Append(new(640, 360)))
        {
            GetWindow().Size = size;
            foreach (var letters in Enum.GetValues<LetterColor>())
            {
                UseLog(letters: letters);
                await OpenGameToWatch();
                await UntilTalking(null);
                var buttons = EventButtons.Select(button => button.GetGlobalRect()).ToArray();
                foreach (var isJapanese in new[] { false, true })
                {
                    var said = TextsOfEvents.Values.Select(talk =>
                    {
                        var script = new DialogueScript(isJapanese ? talk.Japanese : talk.English!, 1);
                        while (!script.IsOver)
                        {
                            script.Accept();
                        }

                        return script.Said;
                    }).ToArray();
                    var start = Time.GetTicksMsec();
                    var log = new ConversationLog(said, NameOf, Path.Combine(DataFolder, "portraits"), () => { });
                    Scene.Layer.AddChild(log);
                    await Frames(3);
                    // Two hundred turns. It took 8 seconds while it measured them with another font.
                    Check(Time.GetTicksMsec() - start < 3000, $"It takes {Time.GetTicksMsec() - start} ms to open with {(isJapanese ? "Japanese" : "English")}");
                    var where = $"{size}, {letters}, {(isJapanese ? "Japanese" : "English")}";
                    // As CheckStyled, which would take too long with all of them.
                    var paper = log.Window.GetGlobalRect();
                    var list = log.Window.List.GetGlobalRect().GrowSide(Side.Right, -log.Window.List.GetVScrollBar().Size.X);
                    Check(GetViewport().GetVisibleRect().Encloses(paper) && paper.Encloses(list), $"The window takes {paper} in {where}");
                    foreach (var label in LabelsIn(log.Window.List))
                    {
                        var text = label.GetGlobalRect();
                        Check(
                            text.Position.X >= list.Position.X && text.End.X <= list.End.X && label.Size.X >= label.GetMinimumSize().X && label.Size.Y >= label.GetMinimumSize().Y,
                            $"\"{label.Text}\" takes {text}, out of {list}, in {where}");
                    }

                    CheckFonts(log, where);
                    var back = LabelsIn(log).Single(label => label.Text == "Back").GetParent<Control>().GetGlobalRect();
                    Check(buttons.Length == 3 && !buttons.Any(button => back.Intersects(button)), $"Back is over a button of the event in {where}");
                    Check(log.Window.List.ScrollVertical == log.Window.LastPlace && log.Window.LastPlace > 0, $"It is not at the end in {where}");
                    Check(log.Window.List.GetHScrollBar().MaxValue <= log.Window.List.Size.X, $"A line is too long in {where}");
                    names.UnionWith(said.SelectMany(turns => turns).Select(turn => turn.Portrait).OfType<int>().Select(NameOf).OfType<string>());
                    Check(said.SelectMany(turns => turns).All(turn => turn.Portrait is not { } portrait || NameOf(portrait) is not null));
                    // Another size of the window leaves it at the end.
                    GetWindow().Size = new Vector2I(1000, 700);
                    await Frames(3);
                    Check(log.Window.List.ScrollVertical == log.Window.LastPlace, $"It is not at the end after {where}");
                    GetWindow().Size = size;
                    await Frames(2);
                    log.Free();
                }

                Scene.SkipEvent();
                await UntilReady();
            }
        }

        Check(names.IsSupersetOf(["Sigurd", "Oifey", "Aideen", "Arvis", "Messenger", "Villager"]), string.Join(" ", names));

        string? NameOf(int portrait) => Scene.NameOf(portrait);
    }

    /// <summary>If the game goes away with it open, the next one does not stop. And then the game closes with it open.</summary>
    private async Task CheckLogGoesAway()
    {
        for (var i = 0; i < 2; i++)
        {
            UseLog();
            await OpenGameToWatch();
            Check(!GetTree().Paused);
            await UntilTalking(null);
            Scene.OpenLog();
            Check(GetTree().Paused);
            await Frames(5);
        }
    }

    /// <summary>All that an event shows and what it is about to do.</summary>
    private string DescribeEvent() => string.Join(
        ' ',
        Scene.IsInEvent,
        Scene.IsSkipping,
        Scene.Darkness,
        Frame.Left,
        Frame.Top,
        Screens.Sound.Song,
        Scene.Conversation is { } script ? $"{script.IsWaiting} {string.Join('/', script.Left.Lines)} {script.Left.Scrolled} {script.Left.Mouth} {string.Join('/', script.Right.Lines)} {script.Right.Scrolled} {script.Right.Mouth}" : "",
        string.Join(' ', Scene.Layer.GetChildren().OfType<DialogueView>().Select(view => view.Modulate.A)),
        string.Join(' ', _map.Units.GetChildren().OfType<MapUnit>().Select(unit => $"{unit.Position} {unit.Visible}")));

    /// <summary>One way to open it, to go through it and to close it.</summary>
    /// <param name="Move">Up with -1, and down with 1.</param>
    /// <param name="Page">The same, a page at once. Null if the device has no way.</param>
    /// <param name="Close">All that it has.</param>
    private sealed record LogInput(SceneInput Scene, Func<Task> Open, Func<int, Task> Move, Func<int, Task>? Page, params Func<Task>[] Close);

    private LogInput[] LogInputs()
    {
        var mouse = new Mouse(this);
        var middle = new Vector2(640, 360);
        var scenes = SceneInputs();
        return
        [
            new LogInput(
                scenes[0],
                () => Click("Log"),
                step => mouse.Click(middle, step < 0 ? MouseButton.WheelUp : MouseButton.WheelDown),
                Page: null,
                () => Click("Back"),
                () => mouse.Click(middle, MouseButton.Right)),
            new LogInput(
                scenes[1],
                () => Tap(PhysicalKey(Key.H)),
                step => Hold(PhysicalKey(step < 0 ? Key.Up : Key.Down), 0.5),
                step => Tap(PhysicalKey(step < 0 ? Key.Q : Key.E)),
                () => Tap(PhysicalKey(Key.H)),
                () => Tap(PhysicalKey(Key.Escape))),
            new LogInput(
                scenes[2],
                () => Tap(new InputEventJoypadButton { ButtonIndex = JoyButton.Y }),
                async step =>
                {
                    await Tilt(JoyAxis.LeftY, step);
                    await Seconds(0.5);
                    await Tilt(JoyAxis.LeftY, 0);
                },
                step => Tap(new InputEventJoypadButton { ButtonIndex = step < 0 ? JoyButton.LeftShoulder : JoyButton.RightShoulder }),
                () => Tap(new InputEventJoypadButton { ButtonIndex = JoyButton.Y }),
                () => Tap(new InputEventJoypadButton { ButtonIndex = JoyButton.B })),
        ];

        // With the option off there is no button to press.
        Task Click(string text) => LabelsIn(Scene.Layer).SingleOrDefault(label => label.Text == text && label.IsVisibleInTree()) is { } label
            ? mouse.Click(label.GetGlobalRect().GetCenter(), MouseButton.Left)
            : mouse.Click(new Vector2(1250, 700), MouseButton.Middle);
    }
}
