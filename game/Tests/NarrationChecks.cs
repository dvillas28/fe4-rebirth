using Fe4.Core.Data;
using Fe4.Game.Opening;
using Fe4.Game.Play;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Tests;

/// <summary>The narration over the map of the continent, between the history and the card of the chapter.</summary>
public partial class InputCheck
{
    // How many pixels take the stroke of the Japanese stop, and what is empty at the left of the arrow, both in the original.
    private const int StopWidth = 3;
    private const int ArrowMargin = 2;

    private static string PrologueNarration => Path.Combine(DataFolder, "chapters", "prologue-narration.json");

    /// <summary>What goes on with a conversation goes on with the narration, and completes what is still being written.</summary>
    private async Task CheckNarrationButtons()
    {
        Engine.TimeScale = 1;
        var center = GetViewport().GetVisibleRect().GetCenter();
        foreach (var input in new InputEvent[]
            {
                PhysicalKey(Key.Enter), PhysicalKey(Key.Space), PhysicalKey(Key.Z), PhysicalKey(Key.Escape), PhysicalKey(Key.X),
                new InputEventJoypadButton { ButtonIndex = JoyButton.A }, new InputEventJoypadButton { ButtonIndex = JoyButton.B },
                Click(MouseButton.Left), Click(MouseButton.Right),
            })
        {
            var narration = await OpenNarration();
            await UntilNarrationSays(narration, "At the h");
            // Each one ends before the next letter, so it may not be heard right now.
            Check(Screens.Sound.Letters.Stream == Screens.Sound.Clip(GameAudio.NarrationText), "The letters of the narrator do not have their sound");
            await Tap(input);
            var text = narration.Timeline.Text!;
            Check(
                text.IsWaiting && text.Lines[0] == "At the heart of the continent of Jugdral" && text.Lines[1] == "lies Grannvale, a kingdom founded by",
                $"{input.AsText()} does not complete the text: {string.Join(" / ", text.Lines)}");
            await Tap(input);
            Check(!text.IsWaiting && !text.IsOver && narration.CanSkip, $"{input.AsText()} does not go on with the text");
            Check(Screens.Sound is { Song: "world-map" } && IsVolume(1) && Before.Current == narration);
        }

        InputEventMouseButton Click(MouseButton button) => new() { ButtonIndex = button, Position = center, GlobalPosition = center };
    }

    /// <summary>What does nothing with a conversation does nothing here either, and a click on the button only skips.</summary>
    private async Task CheckNarrationSkipButton()
    {
        var narration = await OpenNarration();
        await UntilNarrationSays(narration, "At the h");
        foreach (var other in new InputEvent[] { PhysicalKey(Key.R), PhysicalKey(Key.Left), new InputEventJoypadButton { ButtonIndex = JoyButton.Y } })
        {
            await Send(other, true);
            await Send(other, false);
            Check(narration.Timeline.Text is { IsWaiting: false } && narration.CanSkip, $"{other.AsText()} does something");
        }

        var lines = narration.Timeline.Text!.Lines;
        var place = Before.SkipButton!.GetGlobalRect().GetCenter();
        var click = new InputEventMouseButton { ButtonIndex = MouseButton.Left, Position = place, GlobalPosition = place };
        await Send(click, true);
        await Send(click, false);
        Check(!narration.CanSkip && narration.Timeline.Text!.Lines[1] == "" && narration.Timeline.Text.Lines[0].Length < lines[0].Length + 5, "The button also goes on with the text");
        // Once it leaves, nothing goes on.
        await Send(PhysicalKey(Key.Enter), true);
        await Send(PhysicalKey(Key.Enter), false);
        Check(narration.Timeline.Text!.Lines[1] == "");
        await Seconds(1);
        Check(Before.Current is CardScreen { CanSkip: true } && Screens.Sound.Song == "chapter-intro");
    }

    /// <summary>Whoever presses many times to get to the end does not do anything in the card or in the map.</summary>
    private async Task CheckNarrationHurry()
    {
        var narration = await OpenNarration();
        for (var i = 0; Before.Current == narration; i++)
        {
            if (i > 1000)
            {
                throw new InvalidOperationException("The narration does not end.");
            }

            await Send(PhysicalKey(Key.Enter), true);
            await Send(PhysicalKey(Key.Enter), false);
        }

        var card = (CardScreen)Before.Current!;
        for (var i = 0; i < 20; i++)
        {
            await Send(PhysicalKey(Key.Enter), true);
            await Send(PhysicalKey(Key.Enter), false);
        }

        Check(card.CanSkip && Before.Current == card && Screens.Sound is { Song: "chapter-intro" } && IsVolume(1));
    }

    /// <summary>All the screen of the original is seen in every size, with pixels as large as those of the rest if they fit.</summary>
    private async Task CheckNarrationFits()
    {
        var narration = await OpenNarration();
        foreach (var size in StyleSizes.Concat([new(640, 360), new(720, 1280), new(1680, 720)]))
        {
            GetWindow().Size = size;
            await Frames(3);
            var screen = GetViewport().GetVisibleRect();
            var grid = narration.Grid();
            Check(narration.GetGlobalRect() == screen, $"The narration takes {narration.GetGlobalRect()} in {size}");
            Check(screen.Encloses(Before.SkipButton!.GetGlobalRect()), $"The button takes {Before.SkipButton.GetGlobalRect()} in {size}");
            Check(grid.Size.X >= ScreenData.Width && grid.Size.Y >= ScreenData.Height, $"Only {grid.Size} pixels of the narration fit in {size}");
            var usual = PixelGrid.Of(narration, new Rect2(Vector2.Zero, narration.Size)).Scale;
            Check(
                grid.Scale == usual || (grid.Scale < usual && (grid.Size.X * grid.Scale < ScreenData.Width * (grid.Scale + 1) || grid.Size.Y * grid.Scale < ScreenData.Height * (grid.Scale + 1))),
                $"The pixels of the narration measure {grid.Scale} in {size}, and there is room for more");
        }
    }

    /// <summary>
    /// The letters are those of the conversations, as large as there if they fit. Nothing that the narrator says goes out of the box or
    /// reaches the arrow, in both languages and in every size.
    /// </summary>
    private async Task CheckNarrationLetters()
    {
        await OpenTitle();
        var folder = Path.Combine(DataFolder, "world-map");
        var data = WorldMapData.Load(folder);
        foreach (var isEnglish in new[] { true, false })
        {
            foreach (var size in StyleSizes.Concat([new(640, 360), new(720, 1280)]))
            {
                GetWindow().Size = size;
                await Frames(3);
                var narration = new NarrationScreen(
                    new NarrationTimeline(NarrationData.Load(PrologueNarration), data, isEnglish), data, isEnglish ? data.EnglishMap! : data.Map);
                narration.Load(folder);
                AddChild(narration);
                await Frames(3);

                var (timeline, lines, letters) = (narration.Timeline, narration.Lines, narration.Lines.Letters);
                var unit = narration.Grid().ToItem.Scale.X;
                var texts = timeline.Lines.Where(line => line.Length > 0).ToArray();
                Check(texts.Length > 40, $"The narration only says {texts.Length} lines");
                Check(string.Concat(texts.Select(text => LabelText.LineFor(letters.Font, text))).All(letter => letters.Font.HasChar(letter)), "The font lacks a letter of the narration");
                if (LabelText.IsOriginal(letters.Font))
                {
                    var pixel = OriginalFont.PixelOf(letters.Font) * lines.Stretch * GetViewport().GetFinalTransform().Scale.X;
                    Check(Math.Abs(pixel - narration.Grid().Scale) < 0.001f, $"A pixel of the letters takes {pixel} in {size}, and one of the box {narration.Grid().Scale}");
                }

                var longest = texts.Max(text => WidthOf(text, letters.Size));
                Check(longest <= lines.Room * unit, $"A line of {longest} does not fit in {lines.Room * unit} in {size}");
                // The usual ones have three units in each pixel of the original.
                var asInConversations = (int)(DialogueSide.FontSize * unit / PixelGrid.PixelSize + 0.01f);
                Check(
                    LabelText.IsOriginal(letters.Font) || letters.Size == asInConversations || (letters.Size < asInConversations && texts.Any(text => WidthOf(text, letters.Size + 1) > lines.Room * unit)),
                    $"The letters measure {letters.Size} in {size}, and there is room for {asInConversations}");

                // Of the same narration, but without waiting for the screen.
                var arrow = (data.Box.Next.X - data.Box.TextX) * unit;
                var waits = 0;
                while (!timeline.IsOver)
                {
                    timeline.Tick();
                    if (timeline.IsWaiting)
                    {
                        waits++;
                        var line = timeline.Text!.Lines[1];
                        // In the original, the empty half of the last stop gets there. Godot rounds the size of a text up.
                        var isShort = LabelText.IsOriginal(letters.Font) && line.EndsWith('｡');
                        var width = isShort ? WidthOf(line[..^1], letters.Size) + StopWidth * unit : WidthOf(line, letters.Size);
                        Check(width < arrow + (isShort ? ArrowMargin * unit + 1 : 0), $"\"{timeline.Text.Lines[1]}\" reaches the arrow in {size}");
                        timeline.Accept();
                    }
                }

                Check(waits > 40, $"The narration only waits {waits} times");
                narration.Free();

                // Those of the original are drawn with the pixels of the box.
                float WidthOf(string text, int letterSize) => letters.Font.GetStringSize(LabelText.LineFor(letters.Font, text), fontSize: letterSize).X
                    * (LabelText.IsOriginal(letters.Font) ? lines.Stretch : 1);
            }
        }
    }

    /// <summary>The box is dark, so the letters are always white, as in the conversations. They get dark with the rest.</summary>
    private async Task CheckNarrationColors()
    {
        var narration = await OpenNarration();
        // By then the map has appeared.
        await UntilNarrationSays(narration, "At the heart of the continent of Jugdral");
        var expected = new Color(WorldMapData.Load(Path.Combine(DataFolder, "world-map")).Box.Text.Stroke);
        try
        {
            foreach (var color in Enum.GetValues<LetterColor>())
            {
                Screens.Style!.UseLetters(color);
                await Frames(2);
                Check(narration.Timeline.Brightness == WorldMapData.Brightest && narration.Lines.Letters.Color.IsEqualApprox(expected), $"With {color}, the letters are {narration.Lines.Letters.Color}");
            }
        }
        finally
        {
            Screens.Style!.UseLetters(LetterColor.White);
        }

        narration.Skip();
        await Frames(10);
        var letters = narration.Lines.Letters;
        Check(narration.Timeline.Brightness is > 0 and < WorldMapData.Brightest && letters.Color.R < expected.R && letters.Color.A == 1, "The letters do not go dark with the screen");
        Check(narration.Lines.Visible && narration.Timeline.Text!.Lines[0].StartsWith("At the heart"));
    }

    /// <summary>As in the original, the speed that the player chose for the conversations changes nothing here.</summary>
    private async Task CheckNarrationSpeed()
    {
        var settings = GameSettings.Load();
        settings.TextSpeed = TextSpeed.Fast;
        settings.Save();
        try
        {
            var narration = await OpenNarration();
            await UntilNarrationSays(narration, "A");
            var start = narration.Timeline.Ticks;
            await UntilNarrationSays(narration, "At the heart");
            Check(narration.Timeline.Ticks - start == 11 * 3, $"Eleven letters take {narration.Timeline.Ticks - start} frames");
        }
        finally
        {
            DeleteSettings();
        }
    }

    /// <summary>With only the Japanese ROM, all of it is in Japanese.</summary>
    private async Task CheckNarrationWithoutEnglish()
    {
        await OpenTitle();
        var all = CopyOfData();
        var folder = Path.Combine(all, "world-map");
        foreach (var file in Directory.EnumerateFiles(folder, "*-english.png").ToArray())
        {
            File.Delete(file);
        }

        var data = WorldMapData.Load(folder);
        (data with { EnglishMap = null, Pictures = [.. data.Pictures.Where(name => name != data.EnglishMap)] }).Save(folder);
        ChapterOpening.CheckFiles(all, "prologue", 0);
        var narration = NarrationScreen.Open(Path.Combine(all, "chapters", "prologue-narration.json"), folder);
        narration.Load(folder);
        AddChild(narration);
        for (var i = 0; !narration.Timeline.IsWaiting; i++)
        {
            if (i > 600)
            {
                throw new InvalidOperationException("The narration does not wait.");
            }

            await Frames(1);
        }

        Check(narration.Timeline.Text!.Lines[0] == "ユグドラル大陸の中央に位置する大国");
        narration.Free();
        Check(LooseNodes == 0);
        DeleteBrokenData();
    }

    private async Task<NarrationScreen> OpenNarration()
    {
        Engine.TimeScale = 1;
        await OpenOpening();
        await Frames(20);
        Before.Current!.Skip();
        for (var i = 0; Before.Current is HistoryScreen; i++)
        {
            if (i > 200)
            {
                throw new InvalidOperationException("The narration does not start.");
            }

            await Frames(1);
        }

        return (NarrationScreen)Before.Current!;
    }

    private async Task UntilNarrationSays(NarrationScreen narration, string words)
    {
        for (var i = 0; narration.Timeline.Text?.Lines[0] != words; i++)
        {
            if (i > 600)
            {
                throw new InvalidOperationException($"The narration does not say \"{words}\".");
            }

            await Frames(1);
        }
    }
}
