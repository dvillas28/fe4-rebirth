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

    /// <summary>Every conversation of the prologue as the events show it, in both languages, with the faces that are there from the start, if any.</summary>
    private static List<(string Name, IReadOnlyList<DialogueCue> Cues, (int Left, int Right)? Present)> TextsOfEvents(params ReadOnlySpan<bool> languages)
    {
        var texts = DialogueData.Load(Path.Combine(DataFolder, "chapters", "prologue-dialogue.json")).Conversations;
        var events = ChapterEvents.Load(
            Path.Combine(DataFolder, "chapters", "prologue-events.json"), ChapterData.Load(Path.Combine(DataFolder, "chapters", "prologue.json")));
        var castles = events.Opening.OfType<ShowCastleName>().Select(name => name.Text);
        var atHome = events.HomeLines.SelectMany(lines => new[] { lines.Greeting, lines.Reply });
        var alone = texts.Keys.Except(castles).Except(atHome).ToArray();
        var all = new List<(string, IReadOnlyList<DialogueCue>, (int, int)?)>();
        foreach (var isJapanese in languages)
        {
            all.AddRange(alone.Select(number => ($"{number}", CuesOf(number), ((int, int)?)null)));
            // Who arrives greets, and who waits replies.
            all.AddRange(events.HomeLines.Zip(events.HomeLines.Reverse()).Select(pair => (
                $"{pair.First.CharacterId} at home",
                (IReadOnlyList<DialogueCue>)[.. CuesOf(pair.First.Greeting), .. CuesOf(pair.Second.Reply)],
                ((int, int)?)(pair.First.CharacterId, pair.Second.CharacterId))));

            IReadOnlyList<DialogueCue> CuesOf(int number) => isJapanese ? texts[number].Japanese : texts[number].English!;
        }

        return all;
    }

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
        foreach (var (name, cues, present) in TextsOfEvents(false, true))
        {
            var expected = TurnsOf(cues, present);
            var all = TextOf(expected.SelectMany(turn => turn.Lines));
            foreach (var isHurried in new[] { false, true })
            {
                var script = new DialogueScript(cues, 2, present);
                var before = "";
                while (!script.IsOver)
                {
                    if (isHurried || script.IsWaiting)
                    {
                        script.Accept();
                    }
                    else
                    {
                        script.Tick();
                    }

                    var said = TextOf(script.Said.SelectMany(turn => turn.Lines));
                    Check(all.StartsWith(said, StringComparison.Ordinal), $"{name} does not say it in order: {said}");
                    // The script tells when it writes a letter in a box, and the log has to have it in the same frame.
                    Check(isHurried || said != before == script.IsLetterHeard, $"{name} has \"{said}\", but a letter {(script.IsLetterHeard ? "was" : "was not")} written");
                    if (said != before || script.IsWaiting)
                    {
                        // It ends where the box of who speaks ends, neither before nor after, and gets there letter by letter.
                        var written = TextOf([script.Active.Lines.Last(line => !string.IsNullOrWhiteSpace(line))]);
                        Check(TextOf([script.Said[^1].Lines.Last()]) == written, $"{name} ends in {script.Said[^1].Lines.Last()}, and its box in {written}");
                        Check(isHurried || said.Length <= before.Length + 1, $"{name} says more than one letter at once: {said}");
                    }

                    before = said;
                }

                var found = script.Said.Where(turn => turn.Lines.Any()).ToArray();
                Check(
                    found.Length == expected.Count && found.Zip(expected).All(pair =>
                        pair.First.Portrait == pair.Second.Portrait && pair.First.Lines.SequenceEqual(pair.Second.Lines)),
                    $"{name} is not whole");
                turns += found.Length;
            }
        }

        Check(turns > 200, $"There are only {turns} turns");

        static string TextOf(IEnumerable<string> lines) => string.Concat(lines.Select(LetterGaps.Without));

        // Read apart from the script of the game.
        static List<(int? Portrait, List<string> Lines)> TurnsOf(IEnumerable<DialogueCue> cues, (int Left, int Right)? present)
        {
            var turns = new List<(int? Portrait, bool IsLeft, List<string> Lines)>();
            var faces = new Dictionary<bool, int?> { [true] = present?.Left, [false] = present?.Right };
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
            Check(Scene.Log is not null && GetTree().Paused && HasLogButton && EventButtons.Count(button => button.IsVisibleInTree()) == 1);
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
        // All the ways that there are.
        Action[] closings =
        [
            .. new[] { Key.H, Key.Escape, Key.Backspace, Key.X }.Select(key => (Action)(() => Push(PhysicalKey(key)))),
            .. new[] { JoyButton.Y, JoyButton.B }.Select(button => (Action)(() => Push(new InputEventJoypadButton { ButtonIndex = button }))),
            () => Push(new InputEventMouseButton { ButtonIndex = MouseButton.Right, Position = new Vector2(640, 360) }),
            () => Click("Back"),
            () => Click("Log"),
        ];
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
            var times = 0;
            for (var i = 0; frames.Count < FramesOfEvent; i++)
            {
                if (isReading && i % 37 == 0)
                {
                    // Longer than most waits of the event.
                    Scene.OpenLog();
                    var before = DescribeEvent();
                    await Frames(i % 5 * 20 + 1);
                    Check(before == DescribeEvent(), "The event goes on with it open");
                    closings[times++ % closings.Length]();
                    Check(Scene.Log is null && before == DescribeEvent(), "Closing it changes the event");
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

        // At once, without the frames that a made-up key takes, so that whatever it did to the event would be seen in the next one.
        void Push(InputEvent input)
        {
            foreach (var isPressed in new[] { true, false })
            {
                var copy = (InputEvent)input.Duplicate();
                copy.Set("pressed", isPressed);
                GetViewport().PushInput(copy, inLocalCoords: true);
            }
        }

        void Click(string text) => Push(new InputEventMouseButton
        {
            ButtonIndex = MouseButton.Left,
            Position = LabelsIn(Scene.Layer).Single(label => label.Text == text && label.IsVisibleInTree()).GetGlobalRect().GetCenter(),
        });
    }

    /// <summary>The music, the letters, the steps and the effects stop, and go on from the same place. Only the menus are heard.</summary>
    private async Task CheckLogStopsTheSound()
    {
        var scale = Engine.TimeScale;
        Engine.TimeScale = 1;
        UseLog();
        await OpenGameToWatch();
        await CheckSilence("a letter", () => Screens.Sound.Letters.Playing);
        for (var i = 0; !Screens.Sound.IsWalking && i < 20_000; i++)
        {
            Scene.Accept();
            await Frames(1);
        }

        await CheckSilence("a walk", () => Screens.Sound.IsWalking);
        Screens.Sound.Play("edain-event");
        // So that it would be known if it started again.
        await RealTime(450);
        await CheckSilence("an effect", () => Screens.Sound.IsHeard("edain-event"));
        Engine.TimeScale = scale;
        Scene.SkipEvent();
        await UntilReady();

        async Task CheckSilence(string what, Func<bool> isHeard)
        {
            for (var i = 0; !isHeard() && i < 3000; i++)
            {
                await Frames(1);
            }

            Check(isHeard(), $"{what} is not heard");
            var voices = Screens.Sound.GetChildren().OfType<AudioStreamPlayer>().Where(voice => voice.Playing && voice != Screens.Sound.Menus).ToArray();
            Check(voices.Length >= 2 && voices.Contains(Screens.Sound.Music), $"With {what} there are only {voices.Length} sounds");
            var began = Listen();
            var places = PlacesOf(voices);
            Scene.OpenLog();
            // Before any time passes, because a letter would soon end by itself. Godot says that a stopped voice does not play.
            Check(voices.All(voice => !voice.Playing), $"The sounds do not stop at once with {what}");
            // Longer than a letter or a step.
            await RealTime(1000);
            Check(voices.All(voice => !voice.Playing), $"The sounds go on under {what}");
            GetViewport().PushInput(new InputEventAction { Action = "conversation_log", Pressed = true });
            // At once, and only what was already in the mixer has gone. That can be all of a letter, so they are not compared.
            var after = PlacesOf(voices);
            Check(
                Enumerable.Range(0, voices.Length).Where(i => voices[i].Stream.GetLength() > 0.3)
                    .All(i => voices[i].Playing && Math.Abs(after[i] - places[i]) < 0.3f),
                $"With {what}, the sounds were at {string.Join(' ', places)}, and are at {string.Join(' ', after)}");
            CheckSounds(began, "menu-open cancel");
            Screens.Sound.Began -= began.Add;
            var music = Screens.Sound.Music;
            var place = music.GetPlaybackPosition();
            await RealTime(400);
            Check(music.Playing && music.GetPlaybackPosition() > place + 0.1f, $"The music stays at {place} after {what}");
            // A short one may have ended.
            Check(voices.Zip(after).All(pair => !pair.First.Playing || pair.First.GetPlaybackPosition() != pair.Second), $"A sound stays stopped after {what}");
        }

        static float[] PlacesOf(AudioStreamPlayer[] voices) => [.. voices.Select(voice => voice.GetPlaybackPosition())];

        // The mixer does not know of the frames.
        async Task RealTime(ulong milliseconds)
        {
            for (var end = Time.GetTicksMsec() + milliseconds; Time.GetTicksMsec() < end;)
            {
                OS.DelayMsec(10);
                await Frames(1);
            }
        }
    }

    /// <summary>What was hurried just before opening it does not go on until it closes, also in a fight of the event.</summary>
    private async Task CheckLogAfterHurrying()
    {
        UseLog();
        await OpenGameToWatch();
        while (Scene.IsInEvent || _map.Battle.Step == BattleStep.Busy)
        {
            Scene.SkipEvent();
            await Frames(1);
        }

        await Tap(PhysicalKey(Key.M));
        await new Keyboard(this).ChooseOption("End turn");
        var scale = Engine.TimeScale;
        Engine.TimeScale = 1;
        var (times, fights) = (0, 0);
        for (var i = 0; _map.Battle.Step == BattleStep.Busy; i++)
        {
            if (Scene.CanOpenLog && i % 7 == 0)
            {
                _map.Battle.Playback.Hurry();
                Scene.OpenLog();
                var before = Describe();
                await Frames(5);
                Check(before == Describe(), $"The event goes on after hurrying: {before} / {Describe()}");
                await Tap(PhysicalKey(Key.H));
                times++;
                fights += _map.Interface.GetChildren().OfType<HpWindow>().Any() ? 1 : 0;
            }

            await Frames(1);
        }

        Engine.TimeScale = scale;
        Check(times > 20 && fights > 0, $"It was opened {times} times, {fights} of them in a fight");

        string Describe() => $"{DescribeEvent()} {Scene.Conversation?.GetHashCode()} {_map.Interface.GetChildCount()} {string.Join('|', _map.Interface.GetChildren().OfType<HpWindow>().Select(TextIn))}";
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

    /// <summary>In every size, language and color, each conversation is inside the window, and does not cover the buttons of the event.</summary>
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
                    var said = TextsOfEvents(isJapanese).Select(talk =>
                    {
                        var script = new DialogueScript(talk.Cues, 1, talk.Present);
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
                    // All of the prologue. It took 8 seconds while it measured them with another font.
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
                    Check(buttons.Length == 3 && !buttons.Any(button => paper.Intersects(button)), $"The window is over a button of the event in {where}");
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
                () => Click("Log"),
                () => mouse.Click(middle, MouseButton.Right)),
            new LogInput(
                scenes[1],
                () => Tap(PhysicalKey(Key.H)),
                step => Hold(PhysicalKey(step < 0 ? Key.Up : Key.Down), 0.5),
                step => Tap(PhysicalKey(step < 0 ? Key.Q : Key.E)),
                () => Tap(PhysicalKey(Key.H)),
                () => Tap(PhysicalKey(Key.Escape)),
                () => Tap(PhysicalKey(Key.Backspace)),
                () => Tap(PhysicalKey(Key.X))),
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
