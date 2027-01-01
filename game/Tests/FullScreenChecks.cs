using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Saves;
using Fe4.Game.Map;
using Fe4.Game.Menus;
using Fe4.Game.Play;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Tests;

/// <summary>The saved games and the end of the game, which take the whole screen as in the original.</summary>
public partial class InputCheck
{
    // Of those that fit, with what only the font of Japanese has.
    private const string LongProblem =
        "The game could not be saved. Check that the disk has room and can be written. Could not find a part of the path 'C:/ゲーム/saves/slot-1.json'.";

    /// <summary>In every size, from the title and from the map, nothing of the saved games is cut, out of its frame or over the rest.</summary>
    private async Task CheckSavesFit()
    {
        await OpenGame();
        await PutSaves();
        var keyboard = new Keyboard(this);
        // Also in a window smaller than a phone's.
        foreach (var size in StyleSizes.Append(new(640, 360)))
        {
            GetWindow().Size = size;
            await OpenGame();
            await Tap(PhysicalKey(Key.M));
            await keyboard.ChooseOption("Save");
            await CheckSavePlaces($"saving, {size}");
            await keyboard.ChooseSlot(2);
            await CheckSavePlaces($"replacing, {size}");
            await keyboard.Back();
            await keyboard.LeaveSaves();
            foreach (var option in new[] { "Load game", "Delete game" })
            {
                await OpenTitle();
                await keyboard.ChooseInTitle(option);
                for (var i = 0; i < SaveSlots.Count; i++)
                {
                    await CheckSavePlaces($"{option}, slot {Saves.Selected + 1}, {size}");
                    Saves.Move(0, 1);
                }
            }
        }

        await CheckLongProblem();

        // With it open, the screen can change its shape.
        foreach (var isAsking in new[] { false, true })
        {
            var saves = new SaveScreen(SaveScreen.Slots.Read(), SavePurpose.Save, 4, _ => LongProblem, () => { });
            Screens.AddChild(saves);
            saves.Accept();
            Check(saves.Message == LongProblem);
            if (isAsking)
            {
                saves.Move(0, -1);
                saves.Accept();
                Check(saves.IsAsking);
            }

            foreach (var size in StyleSizes)
            {
                GetWindow().Size = size;
                await CheckSavePlaces($"it changed to {size}", saves);
            }

            saves.Free();
        }

        DeleteSaves();
    }

    /// <summary>A path can have any length. With one that does not fit, all of the message can be read, with each device.</summary>
    private async Task CheckLongProblem()
    {
        var folder = SaveScreen.Folder;
        var keyboard = new Keyboard(this);
        foreach (var size in StyleSizes.Concat([new(640, 360), new(1088, 612)]))
        {
            GetWindow().Size = size;
            await OpenGame();
            // Where the turn to delete is taken there is a folder, so what the system says has the whole path.
            SaveScreen.Folder = $"{folder}/{string.Join("/", Enumerable.Repeat("a-folder-with-a-long-name", 24))}";
            try
            {
                var path = ProjectSettings.GlobalizePath(SaveScreen.Folder);
                Directory.CreateDirectory(Path.Combine(path, "saving.lock"));
                SaveFile.Write(Path.Combine(path, "slot-1.json"), _map.Battle.Save());
                await OpenTitle();
                await keyboard.ChooseInTitle("Delete game");
                await keyboard.ChooseSlot(1);
                await keyboard.AnswerInSaves(true);
                Check(Saves.Message.StartsWith("The game could not be deleted.") && Saves.Message.Contains(path), $"It says {Saves.Message}");
                await CheckSavePlaces($"a long problem, {size}");
                var message = LabelsIn(Saves).Single(label => label.Text == Saves.Message);
                var place = (ScrollContainer)message.GetParent();
                Check(message.Size.Y > place.Size.Y && place.ScrollVertical == 0, $"The message fits in {size}");
                foreach (var (next, back) in new (InputEvent, InputEvent)[]
                    {
                        (PhysicalKey(Key.Right), PhysicalKey(Key.Left)),
                        (new InputEventJoypadButton { ButtonIndex = JoyButton.DpadRight }, new InputEventJoypadButton { ButtonIndex = JoyButton.DpadLeft }),
                    })
                {
                    for (var i = 0; i < message.GetLineCount(); i++)
                    {
                        await Tap(next);
                    }

                    Check(Math.Abs(message.GetGlobalRect().End.Y - place.GetGlobalRect().End.Y) <= 1, $"The end of the message is not seen in {size}");
                    for (var i = 0; i < message.GetLineCount(); i++)
                    {
                        await Tap(back);
                    }

                    Check(place.ScrollVertical == 0 && Saves.Selected == 0);
                }

                var middle = place.GetGlobalRect().GetCenter();
                await Press(MouseButton.WheelDown, middle, true);
                await Press(MouseButton.WheelDown, middle, false);
                Check(place.ScrollVertical > 0, $"The wheel does not move the message in {size}");
                // Another slot starts from its beginning.
                await Tap(PhysicalKey(Key.Down));
                Check(place.ScrollVertical == 0 && Saves.Selected == 1);
            }
            finally
            {
                SaveScreen.Folder = folder;
            }
        }

        DeleteSaves();
        await OpenGame();
        await PutSaves();
    }

    /// <summary>A game, the last one saved, one that is damaged and an empty slot.</summary>
    private async Task PutSaves()
    {
        var game = _map.Battle.Save();
        SaveFile.Write(FileOf(1), game with { Turn = 88 });
        SaveFile.Write(FileOf(2), game with { Turn = 188 });
        await File.WriteAllTextAsync(FileOf(3), "{");
        File.SetLastWriteTime(FileOf(1), new DateTime(2026, 11, 28, 20, 58, 0));
        File.SetLastWriteTime(FileOf(2), new DateTime(2026, 11, 28, 22, 58, 0));
    }

    private async Task CheckSavePlaces(string where, SaveScreen? saves = null)
    {
        saves ??= Saves;
        await Frames(3);
        var screen = new Rect2(Vector2.Zero, saves!.Room());
        Check(saves.GetGlobalRect() == screen, $"The saved games take {saves.GetGlobalRect()} of {screen}: {where}");
        Check(saves.GetChildren().OfType<ScreenBackdrop>().Single().GetGlobalRect() == screen, $"The drawing is not behind: {where}");
        var pixel = PixelGrid.UnitOf(saves);
        var frames = saves.FindChildren("*", "", true, false).OfType<PixelPanel>()
            .Where(panel => panel.GetThemeStylebox("panel") is FrameBox { Height: WindowStyle.SaveRowLines }).ToArray();
        Check(frames.Length == SaveSlots.Count + 1, $"There are {frames.Length} frames: {where}");
        Check(frames.All(frame => Math.Abs(frame.Size.Y - WindowStyle.SaveRowLines * pixel) <= 1), $"A frame does not have its height: {where}");
        var labels = LabelsIn(saves).Where(label => label.Text.Trim() != "").ToArray();
        foreach (var label in labels)
        {
            // What does not fit of a message is seen by moving it.
            var text = label.GetParent() is ScrollContainer scroll ? scroll.GetGlobalRect().Intersection(label.GetGlobalRect()) : label.GetGlobalRect();
            Check(screen.Encloses(text), $"\"{label.Text}\" takes {text}, out of {screen}: {where}");
            Check(label.Size.X >= label.GetMinimumSize().X - 0.01f && label.Size.Y >= label.GetMinimumSize().Y - 0.01f, $"\"{label.Text}\" is cut: {where}");
            Check(labels.All(other => other == label || other.GetParent() is ScrollContainer || !other.GetGlobalRect().Grow(-1).Intersects(text.Grow(-1))), $"\"{label.Text}\" is over another: {where}");
            if (frames.FirstOrDefault(frame => frame.IsAncestorOf(label)) is { } own)
            {
                var inside = own.GetGlobalRect().Grow(-7 * pixel);
                Check(inside.Encloses(text with { Position = new(text.Position.X, inside.Position.Y), Size = new(text.Size.X, 1) }), $"\"{label.Text}\" is out of the sides of its frame: {where}");
                Check(own.GetGlobalRect().Grow(-5 * pixel).Encloses(text), $"\"{label.Text}\" is out of its frame: {where}");
            }
            else
            {
                Check(frames.All(frame => !frame.GetGlobalRect().Grow(-2 * pixel).Intersects(text)), $"\"{label.Text}\" is over a frame: {where}");
            }
        }
    }

    /// <summary>What is behind is dark, so its letters stay white with the black ones too, and the rest changes.</summary>
    private async Task CheckSaveLetters()
    {
        await OpenGame();
        var saves = Screens.Style!.ThemeOf(WindowLook.Saves, null);
        var menus = Screens.Style.ThemeOf(WindowLook.Menu, null);
        var white = menus.GetColor("font_color", nameof(Label));
        foreach (var letters in Enum.GetValues<LetterColor>())
        {
            Screens.Style.UseLetters(letters);
            Check(saves.GetColor("font_color", nameof(Label)) == white && saves.GetConstant("outline_size", nameof(Label)) > 0);
            Check(menus.GetColor("font_color", nameof(Label)) == white == (letters == LetterColor.White));
            // The rows of the controls have a band of the same kind as the chosen one.
            using var paper = PictureFile.Load(Path.Combine(DataFolder, "windows", "menu-plain.png"), new Vector2I(88, 56));
            using var pixels = paper.GetImage();
            var band = ((StyleBoxFlat)menus.GetStylebox("panel", WindowStyle.Stripe)).BgColor;
            CheckContrast(
                menus,
                [.. Enumerable.Range(16, 56).SelectMany(x => Enumerable.Range(16, 24).Select(y => pixels.GetPixel(x, y).Blend(band))).Distinct()],
                $"{letters}, on a stripe");
        }

        Screens.Style.UseLetters(LetterColor.White);
    }

    private async Task CheckSword()
    {
        int[] ticks = [6, 6, 6, 46];
        Check(Enumerable.Range(0, 128).Select(time => SaveSword.PictureAt(time, ticks))
            .SequenceEqual(Enumerable.Range(0, 128).Select(time => Math.Min(time % 64 / 6, 3))));
        await OpenGame();
        Check(Screens.Style!.Screens.SwordTicks.SequenceEqual(ticks));
    }

    /// <summary>With the times of the original: it appears on black, and then the shadow moves away.</summary>
    private async Task CheckGameOver()
    {
        await OpenGame();
        Engine.TimeScale = 1;
        var state = _map.Battle.State;
        await _map.Battle.Playback.Show([new BattleEnded(BattleOutcome.Lost)], state, state);
        Check(_map.Interface.GetChildren().OfType<GameOverScreen>().Count() == 1);

        // Another one, to count from its first frame, which has to go at the new pace.
        await Frames(1);
        var end = new GameOverScreen();
        _map.Interface.AddChild(end);
        (int X, int Y)[] places =
        [
            (1, 1), (1, 1), (1, 1), (1, 2), (1, 2), (1, 2), (2, 3), (2, 3), (2, 3), (2, 4), (2, 4),
            (2, 4), (3, 5), (3, 5), (3, 5), (3, 6), (3, 6), (3, 6), (4, 7), (4, 7), (4, 7), (4, 8),
        ];
        for (var frame = 0; frame < 180; frame++)
        {
            // Black for 32 frames, then a level of 15 for each 6, and from the 132 on, a place of the shadow for each one.
            var light = frame < 38 ? 0 : frame >= 122 ? 1 : (frame - 32) / 6 / 15f;
            var (x, y) = frame < 132 ? (0, 0) : places[Math.Min(frame - 132, 21)];
            Check(end.Light == light && end.Shadow == new Vector2I(x, y), $"In the frame {frame} the light is {end.Light} and the shadow is at {end.Shadow}");
            Check(end.IsSeen == frame >= 122);
            await Frames(1);
        }

        foreach (var size in StyleSizes)
        {
            GetWindow().Size = size;
            await Frames(3);
            Check(end.GetGlobalRect() == GetViewport().GetVisibleRect(), $"The end takes {end.GetGlobalRect()} in {size}");
        }
    }
}
