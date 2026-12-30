using Fe4.Core.Data;
using Fe4.Game.Map;
using Fe4.Game.Menus;
using Fe4.Game.Play;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Tests;

/// <summary>The title: how it is put together, what gets to its menu, and its music.</summary>
public partial class InputCheck
{
    // In frames of the original, from the start of its intro.
    private const int TitleStart = 5993;
    private const int TitleFlash = 6037;
    private const int TitleFall = 6113;
    private const int TitleWhole = 6276;
    private const int TitleShadow = 6291;

    // Where the song of the end of the intro gets to the part with which that of the title starts, in its file and in the original.
    private const float SongOfTitle = 31.02f;
    private const int SongOfTitleTicks = 6286;

    private TitleStage Stage => Screens.Title!.Stage;

    /// <summary>What is seen in each frame, with the times of the original.</summary>
    private async Task CheckTitleTimes()
    {
        Engine.TimeScale = 1;
        await OpenTitleToWatch();
        var sounds = Listen();
        Check(Stage.Ticks is >= TitleStart and < TitleStart + 5, $"It starts in the frame {Stage.Ticks}");
        // At any speed of the mixer, the song is where the original has it.
        var place = Screens.Sound.Music.GetPlaybackPosition() + (SongOfTitleTicks - Stage.Ticks) / 60f;
        Check(Screens.Sound.Song == "title-intro-end" && Math.Abs(place - SongOfTitle) < 0.3f, $"The song gets to the title in {place} s");
        var last = Stage.Emblem.Position.Y;
        for (var tick = Stage.Ticks; tick < TitleShadow + 20; tick++)
        {
            Check(Stage.Ticks == tick, $"The frame {Stage.Ticks} is not {tick}");
            var emblem = Stage.Emblem;
            var light = tick < TitleFlash ? (tick - TitleStart) / 3 / 31f : 1;
            var white = tick < TitleFlash ? 0 : Math.Max(0, 1 - (tick - TitleFlash) / 2 / 31f);
            Check(Mathf.IsEqualApprox(emblem.Light, light) && Mathf.IsEqualApprox(emblem.Whiteness, white),
                $"In the frame {tick} the emblem has {emblem.Light} of its light, and {emblem.Whiteness} is white");
            Check(sounds.Count(name => name == "title-name") == (tick < TitleFlash ? 0 : 1), $"What sounded until the frame {tick}: {string.Join(" ", sounds)}");
            // It goes down by 32 pixels, one each 4 frames.
            var moved = emblem.Position.Y - last;
            var pixels = tick >= TitleFall && tick < TitleFall + 128 && (tick - TitleFall) % 4 == 0 ? 1 : 0;
            Check(Math.Abs(moved - pixels * PixelGrid.UnitOf(Stage)) < 0.01f, $"In the frame {tick} the emblem goes down by {moved}");
            last = emblem.Position.Y;
            Check(Stage.Columns == Math.Clamp((tick - 6241) * 16, 0, 128), $"In the frame {tick} there are {Stage.Columns} columns");
            Check(Stage.Copyright is not null == tick >= 6259);
            Check(Stage.IsWhole == tick >= TitleWhole && Stage.Prompt.Visible == Stage.IsWhole, $"Whether it is whole in the frame {tick}");
            Check(emblem.Shadow is not null == tick >= TitleShadow);
            await Frames(1);
        }

        Check(Stage.Emblem.Shadow == new Vector2(4, 4) * PixelGrid.UnitOf(Stage));
        // Nobody presses anything, so it stays there.
        await Seconds(2);
        Check(!Screens.Title!.HasMenu && Stage is { IsRising: false, Prompt.Visible: true } && Screens.Sound.Song == "title-intro-end");
        Engine.TimeScale = 4;
    }

    /// <summary>Any button of any device goes on: first the title is whole, and then there is a menu, where nothing has been chosen.</summary>
    private async Task CheckTitleButtons()
    {
        Engine.TimeScale = 1;
        var center = GetViewport().GetVisibleRect().GetCenter();
        foreach (var button in new InputEvent[]
            {
                PhysicalKey(Key.Enter), PhysicalKey(Key.Escape), PhysicalKey(Key.G), PhysicalKey(Key.Up), new InputEventJoypadButton { ButtonIndex = JoyButton.DpadUp },
                new InputEventJoypadButton { ButtonIndex = JoyButton.A }, new InputEventJoypadButton { ButtonIndex = JoyButton.Start },
                new InputEventMouseButton { ButtonIndex = MouseButton.Left, Position = center },
                new InputEventMouseButton { ButtonIndex = MouseButton.Right, Position = center },
                new InputEventMouseButton { ButtonIndex = MouseButton.Middle, Position = center },
                new InputEventMouseButton { ButtonIndex = MouseButton.Xbutton1, Position = center },
                new InputEventMouseButton { ButtonIndex = MouseButton.Xbutton2, Position = center },
            })
        {
            await OpenTitleToWatch();
            var sounds = Listen();
            await Tap(button);
            var title = Screens.Title!;
            Check(Stage is { IsWhole: true, IsRising: false, Columns: 128 } && !title.HasMenu, $"{button} does not skip the title");
            Check(Screens.Sound is { Song: "title", Music.Playing: true } && IsVolume(1));
            CheckSounds(sounds, "accept");
            await Seconds(0.5);
            Check(!title.HasMenu);
            await Tap(button);
            Check(Stage is { IsRising: true, IsRisen: false, Prompt.Visible: false, Copyright: null } && !title.HasMenu, $"{button} does not leave the title");
            CheckSounds(sounds, "accept title-fade");
            await Seconds(0.5);
            Check(title.HasMenu && Stage.IsRisen && TitleText.StartsWith(TitleMenu));

            // Pressing it once and again gets to the same place, and no further, from the beginning and once the title is whole.
            foreach (var (isWhole, isFast) in new[] { (false, false), (false, true), (true, false), (true, true) })
            {
                await OpenTitleToWatch();
                if (isWhole)
                {
                    await Seconds((TitleWhole - TitleStart + 5) / 60.0);
                }

                // Where the mouse is, there will be something to choose.
                for (var i = 0; i < (isFast ? 20 : 8); i++)
                {
                    if (isFast)
                    {
                        await Send(button, true);
                        await Send(button, false);
                        await Frames(2);
                    }
                    else
                    {
                        await Tap(button);
                    }
                }

                Check(
                    Screens is { Map: null, Title: { HasMenu: true, Saves: null, Controls: null, Menu.SelectedText: "New game" } } && Stage.IsRisen && TitleText.StartsWith(TitleMenu),
                    $"Pressing {button.AsText()} in a hurry, {(isWhole ? "once the title is whole" : "from the beginning")}, {(isFast ? "fast" : "slowly")}");
            }
        }

        // Whoever waits for the menu can move and choose as soon as it is there.
        await UntilMenu();
        await Tap(PhysicalKey(Key.Up));
        Check(Screens.Title!.Menu.SelectedText == "Quit");
        await UntilMenu();
        await Tap(PhysicalKey(Key.Enter));
        await Frames(2);
        Check(Screens is { Map: not null, Title: null });

        // Once it is whole by itself, the first one opens the menu, and the song goes on.
        await OpenTitleToWatch();
        await Seconds((TitleWhole - TitleStart + 5) / 60.0);
        await Tap(PhysicalKey(Key.Space));
        Check(Stage.IsRising && Screens.Sound.Song == "title-intro-end");

        await OpenTitleToWatch();
        foreach (var other in new InputEvent[]
            {
                new InputEventKey { Keycode = Key.Shift, PhysicalKeycode = Key.Shift },
                new InputEventMouseButton { ButtonIndex = MouseButton.WheelDown, Position = center },
            })
        {
            await Tap(other);
        }

        await MoveMouse(center, Vector2.One);
        await Tilt(JoyAxis.LeftY, 1);
        await Tilt(JoyAxis.LeftY, 0);
        Check(Stage is { IsWhole: false, IsRising: false } && !Screens.Title!.HasMenu);
        Engine.TimeScale = 4;

        async Task UntilMenu()
        {
            await OpenTitleToWatch();
            await Tap(PhysicalKey(Key.Enter));
            await Tap(PhysicalKey(Key.Enter));
            while (!Screens.Title!.HasMenu)
            {
                await Frames(1);
            }
        }
    }

    /// <summary>In every size, nothing of the title is out of the screen or over the rest, before and after the menu opens.</summary>
    private async Task CheckTitleFits()
    {
        var keyboard = new Keyboard(this);
        foreach (var size in StyleSizes.Concat([new(640, 360), new(840, 360)]))
        {
            GetWindow().Size = size;
            Engine.TimeScale = 1;
            await OpenTitleToWatch();
            var screen = GetViewport().GetVisibleRect();
            // In each frame: where it starts, on its way and in its place.
            while (!Stage.IsWhole)
            {
                Check(screen.Encloses(Stage.Emblem.GetGlobalRect()), $"In the frame {Stage.Ticks} the emblem takes {Stage.Emblem.GetGlobalRect()} in {size}");
                await Frames(1);
            }

            Engine.TimeScale = 4;
            await Frames(3);
            var notice = PlaceOf(TitleScreen.Notice);
            var version = PlaceOf(About.Version);
            Check(Stage.GetGlobalRect() == screen, $"The title takes {Stage.GetGlobalRect()} in {size}");
            CheckApart($"title, {size}", Stage.Emblem.GetGlobalRect(), PlaceOf(Stage.Prompt.Text), Stage.Copyright!.Value, notice, version);

            // With what makes it taller: that there is nothing to load.
            Screens.Title!.ShowMenu();
            await Frames(3);
            CheckMenu("menu");
            var emblem = Stage.Emblem.GetGlobalRect();
            await keyboard.ChooseInTitle("Options");
            await Frames(3);
            CheckMenu("options");
            Check(Stage.Emblem.GetGlobalRect() == emblem, $"The options change the emblem from {emblem} to {Stage.Emblem.GetGlobalRect()} in {size}");

            // With the window open, the screen can change its shape.
            GetWindow().Size = new Vector2I(1920, 800);
            await Frames(3);
            screen = GetViewport().GetVisibleRect();
            (notice, version) = (PlaceOf(TitleScreen.Notice), PlaceOf(About.Version));
            CheckMenu("options after changing the size");
            GetWindow().Size = size;
            await Frames(3);

            // The windows that need the place of the emblem have it, and then it comes back.
            await keyboard.Back();
            await keyboard.ChooseInTitle("Controls");
            Check(!Stage.Emblem.Visible && !Screens.Title.Menu.IsVisibleInTree());
            await keyboard.Back();
            Check(Stage.Emblem.Visible && Screens.Title.Menu.IsVisibleInTree());

            void CheckMenu(string what)
            {
                CheckStyled(Screens.Title!.Menu, $"{what}, {size}");
                CheckApart($"{what}, {size}", Stage.Emblem.GetGlobalRect(), Screens.Title.Menu.GetGlobalRect(), notice, version);
            }

            void CheckApart(string where, params Rect2[] places)
            {
                for (var i = 0; i < places.Length; i++)
                {
                    Check(screen.Encloses(places[i]), $"{places[i]} is out of {screen} in the {where}");
                    Check(places.Skip(i + 1).All(other => !other.Intersects(places[i])), $"Something is over {places[i]} in the {where}: {string.Join(" ", places)}");
                }
            }

            // Of its letters, because the labels go from side to side.
            Rect2 PlaceOf(string text)
            {
                var label = LabelsIn(Screens.Title!).Single(label => label.Text == text);
                var width = label.GetMinimumSize().X;
                var place = label.GetGlobalRect();
                var left = label.HorizontalAlignment == HorizontalAlignment.Right ? place.End.X - width : place.GetCenter().X - width / 2;
                return new Rect2(left, place.Position.Y, width, place.Size.Y);
            }
        }
    }

    /// <summary>The options do not fit at once, and the list stays where it is after changing one, so the mouse is still over it.</summary>
    private async Task CheckTitleList()
    {
        await OpenTitle();
        var (mouse, keyboard) = (new Mouse(this), new Keyboard(this));
        await mouse.ChooseInTitle("Options");
        await Frames(3);
        Check(Menu.Scrolled == 0 && !IsSeen("Display"));
        await mouse.ChooseInTitle("Display");
        await Frames(3);
        Check(IsSeen("Display") && !IsSeen("Forecast") && GameSettings.Load().IsFullScreen);
        await keyboard.Accept();
        await Frames(3);

        // One in the middle, more than once.
        var scrolled = Menu.Scrolled;
        var place = Row("Text speed").GetCenter();
        Check(scrolled > 0);
        for (var i = 0; i < 3; i++)
        {
            await mouse.Click(place, MouseButton.Left);
            await Frames(3);
            Check(Menu.Scrolled == scrolled && Menu.SelectedText == "Text speed" && Row("Text speed").HasPoint(place), $"The list goes from {scrolled} to {Menu.Scrolled}");
        }

        Check(GameSettings.Load().TextSpeed == TextSpeed.Normal);
        // With the buttons it follows the mark, also around the ends.
        while (Menu.SelectedText != "Display")
        {
            await Tap(PhysicalKey(Key.Down));
            await Frames(2);
            Check(IsSeen(Menu.SelectedText));
        }

        await Tap(PhysicalKey(Key.Down));
        await Frames(2);
        Check(Menu.SelectedText == "Forecast" && Menu.Scrolled == 0 && IsSeen("Forecast"));
        await Tap(PhysicalKey(Key.Up));
        await Frames(2);
        Check(Menu.SelectedText == "Display" && IsSeen("Display"));
        DeleteSettings();
        GameSettings.Load().Apply();

        Rect2 Row(string text) => LabelsIn(Menu).Single(label => label.Text == text).GetGlobalRect();
        bool IsSeen(string text) => TitleList!.GetGlobalRect().Grow(0.5f).Encloses(Row(text));
    }

    private ChoiceMenu Menu => Screens.Title!.Menu;

    /// <summary>What moves up and down in the menu, or null if all of it is seen.</summary>
    private ScrollContainer? TitleList => Menu.FindChildren("*", "ScrollContainer", true, false).Cast<ScrollContainer>().SingleOrDefault();

    /// <summary>Turns the wheel until a choice of the title is seen.</summary>
    private async Task WheelTo(string text)
    {
        for (var i = 0; i < 40 && TitleList is { } list; i++)
        {
            var (seen, row) = (list.GetGlobalRect().Grow(0.5f), LabelsIn(list).Single(label => label.Text == text).GetGlobalRect());
            if (seen.Encloses(row))
            {
                return;
            }

            var button = row.Position.Y < seen.Position.Y ? MouseButton.WheelUp : MouseButton.WheelDown;
            await MoveMouse(seen.GetCenter(), Vector2.One);
            await Press(button, seen.GetCenter(), true);
            await Press(button, seen.GetCenter(), false);
        }
    }

    /// <summary>The song goes on with any window of the title, ends when a battle starts, and starts again after it.</summary>
    private async Task CheckTitleMusic()
    {
        await PutOneSave();
        var keyboard = new Keyboard(this);
        await OpenTitle();
        var audio = Screens.Sound;
        var stream = (AudioStreamWav)audio.Music.Stream;
        Check(audio.Song == "title" && stream.LoopMode == AudioStreamWav.LoopModeEnum.Forward);
        // As long as in the original, which goes back after 2723.4 frames of its console.
        Check(Math.Abs((stream.LoopEnd - stream.LoopBegin) / 32040f * 60.0988f - 2723.4f) < 1, $"It repeats {stream.LoopEnd - stream.LoopBegin} samples");
        var starts = 0;
        var before = audio.Music.GetPlaybackPosition();
        foreach (var option in new[] { "Load game", "Delete game", "Options", "Controls" })
        {
            await keyboard.ChooseInTitle(option);
            await Seconds(0.3);
            CheckThatItGoesOn(option);
            await keyboard.Back();
            CheckThatItGoesOn($"after {option}");
        }

        Check(starts == 0 && audio.Music.Bus == "Music");
        // What cannot be loaded leaves the song as it was.
        File.WriteAllText(FileOf(2), "{}");
        await keyboard.ChooseInTitle("Load game");
        await keyboard.ChooseSlot(2);
        CheckThatItGoesOn("a damaged game");
        await keyboard.Back();

        await keyboard.ChooseInTitle("New game");
        Check(audio.Song == "jugdral-history" && audio.Music.Playing && IsVolume(1), $"A new game starts with {audio.Song}");
        await GoToBattle();
        await keyboard.OpenMapMenu();
        await keyboard.ChooseOption("Return to title");
        // The menu is there at once, and the title appears behind it.
        Check(Screens.Title is { HasMenu: true } && Stage is { IsRisen: true, Prompt.Visible: false, Copyright: null } && Stage.Modulate.R < 1);
        Check(audio is { Song: "title", Music.Playing: true, IsQuiet: false } && IsVolume(1) && audio.Music.GetPlaybackPosition() < 1);
        await Seconds(2);
        Check(Stage.Modulate == Colors.White && Stage.Emblem is { Light: 1, Whiteness: 0, Shadow: not null } && Stage.Columns == 128);

        await keyboard.ChooseInTitle("Continue");
        await Frames(2);
        Check(Screens.Map is not null && audio.Song == "prologue" && audio.Music.Playing && IsVolume(1), $"A saved game goes on with {audio.Song}");

        void CheckThatItGoesOn(string where)
        {
            var now = audio.Music.GetPlaybackPosition();
            starts += now < before || audio is not { Song: "title", Music.Playing: true } || !IsVolume(1) ? 1 : 0;
            Check(starts == 0, $"With {where} the song {audio.Song} went from {before} to {now}");
            before = now;
        }
    }

    /// <summary>The English ROM is optional, and nothing of the title needs it.</summary>
    private void CheckTitleWithoutEnglish()
    {
        var folder = Path.Combine(CopyOfData(), "title");
        var data = TitleData.Load(folder);
        foreach (var file in Directory.EnumerateFiles(folder, "*-english.png").ToArray())
        {
            File.Delete(file);
        }

        (data with { English = null, Pictures = [.. data.Pictures.Where(name => !name.EndsWith("-english"))] }).Save(folder);
        var stage = new TitleStage();
        Screens.AddChild(stage);
        stage.Load(folder);
        stage.Begin();
        stage.Skip();
        Check(stage is { IsWhole: true, Copyright: not null });
        stage.Free();
        DeleteBrokenData();
    }

    /// <summary>Leaves a saved game in the first slot.</summary>
    private async Task PutOneSave()
    {
        DeleteSaves();
        await OpenGame();
        Fe4.Core.Saves.SaveFile.Write(FileOf(1), _map.Battle.Save());
    }
}
