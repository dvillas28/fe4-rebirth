using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Game.Menus;
using Fe4.Game.Opening;
using Fe4.Game.Play;
using Godot;

namespace Fe4.Game.Tests;

/// <summary>The history of Jugdral and the card of the chapter, which come before the map of a new game.</summary>
public partial class InputCheck
{
    // In frames of the original.
    private const int HistoryTicks = 16 + 1728 + 128 + 13 + 15;
    private const int BlackTicks = 21;
    private const int CardTicks = 142 + 200 + 105;

    private ChapterOpening Before => Screens.Opening!;

    /// <summary>What is seen and heard in each frame, until the map starts by itself.</summary>
    private async Task CheckWholeOpening()
    {
        Engine.TimeScale = 1;
        await OpenOpening();
        var audio = Screens.Sound;
        var map = Screens.Map!;
        Check(Before.Current is HistoryScreen && audio.Song == "jugdral-history" && audio.Music.Playing && IsVolume(1) && audio.Music.Bus == "Music");
        Check(audio.Music.Stream is AudioStreamWav { LoopMode: AudioStreamWav.LoopModeEnum.Disabled });

        var history = (HistoryScreen)Before.Current!;
        var ticks = 0;
        for (; Before.Current == history; ticks++)
        {
            var place = history.Timeline;
            var moved = Math.Clamp(ticks - 16, 0, 1728);
            var dark = ticks - (HistoryTicks - 15);
            Check(
                (place.Top, place.Clouds, place.Brightness)
                == (Math.Min(moved / 2, 863), dark < 0 ? moved : 0, dark < 0 ? Math.Min(ticks, 15) : Math.Max(0, 14 - dark)),
                $"In the frame {ticks} of the history: {place.Top}, {place.Clouds}, {place.Brightness}");
            Check(Before.SkipButton!.Visible == (ticks is >= 16 and < HistoryTicks - 28), $"The button in the frame {ticks}");
            Check(map.Battle.State.Turn == 0 && !map.CanProcess(), "The battle has started behind the history");
            Check(audio.Song == "jugdral-history");
            await Frames(1);
        }

        Check(Math.Abs(ticks - HistoryTicks - BlackTicks) <= 1, $"The history takes {ticks} frames until the card");
        await Frames(1);
        var card = (CardScreen)Before.Current!;
        Check(audio.Song == "chapter-intro" && audio.Music.Playing && IsVolume(1));
        for (ticks = card.Timeline.Ticks; Screens.Opening is { } before && before.Current == card; ticks++)
        {
            Check(card.Timeline.Ticks == ticks && before.SkipButton!.Visible, $"The card is in the frame {card.Timeline.Ticks}, and not in {ticks}");
            Check(map.Battle.State.Turn == 0 && !map.CanProcess(), "The battle has started behind the card");
            await Frames(1);
        }

        Check(Math.Abs(ticks - CardTicks) <= 1, $"The card takes {ticks} frames");
        _map = Screens.Map!;
        Check(_map == map && map.CanProcess() && Scene.IsInEvent && Scene.Darkness > 0 && audio.Song == "chapter-intro");
        Engine.TimeScale = 4;
        var watched = await PlayedFromHere();
        // As a player skips it, and not with what the other checks use.
        await OpenOpening();
        await Frames(20);
        foreach (var key in new[] { Key.M, Key.F })
        {
            var skipped = Before.Current!;
            await Send(PhysicalKey(key), true);
            await Send(PhysicalKey(key), false);
            Check(!skipped.CanSkip);
            for (var i = 0; Screens.Opening?.Current == skipped; i++)
            {
                Check(i < 100);
                await Frames(1);
            }

            await Seconds(0.5);
        }

        Check(Screens.Opening is null);
        _map = Screens.Map!;
        Check(watched == await PlayedFromHere(), "Skipping the opening does not leave the same game");
    }

    /// <summary>Each device skips the history and the card, and what is pressed in a hurry does nothing in what comes next.</summary>
    private async Task CheckSkippedOpening()
    {
        Engine.TimeScale = 1;
        var center = GetViewport().GetVisibleRect().GetCenter();
        foreach (var input in new InputEvent?[]
            {
                PhysicalKey(Key.M), PhysicalKey(Key.F), new InputEventJoypadButton { ButtonIndex = JoyButton.Start },
                new InputEventJoypadButton { ButtonIndex = JoyButton.Back }, null,
            })
        {
            await OpenOpening();
            var audio = Screens.Sound;
            await Frames(20);
            // The mouse needs the button, which is where the conversations have theirs.
            var skip = input ?? Click(Before.SkipButton!.GetGlobalRect().GetCenter());
            foreach (var other in new InputEvent[] { PhysicalKey(Key.Enter), PhysicalKey(Key.Escape), new InputEventJoypadButton { ButtonIndex = JoyButton.A }, Click(center) })
            {
                await Press(other);
            }

            Check(Before.Current is HistoryScreen { CanSkip: true } && audio.Song == "jugdral-history" && IsVolume(1), "Something that does not skip skips");
            await Press(skip);
            Check(Before.Current is HistoryScreen { CanSkip: false } && audio.Song is null && audio.Music.VolumeLinear < 1, $"{skip.AsText()} does not skip the history");
            await PressWhile(() => Before.Current is HistoryScreen, 60);
            Check(audio.Song == "chapter-intro" && audio.Music.Playing && IsVolume(1));
            var card = (CardScreen)Before.Current!;
            // Whoever goes on pressing does nothing in the next screen until they stop, however long that is.
            for (var i = 0; i < 40; i++)
            {
                await Press(skip);
                Check(card.CanSkip, $"{skip.AsText()} in a hurry skips the card");
            }

            await Seconds(0.5);
            await Press(skip);
            Check(!card.CanSkip && audio.Song == "chapter-intro" && IsVolume(1), $"{skip.AsText()} does not skip the card");
            await PressWhile(() => Screens.Opening is not null, 30);

            // The same in the map.
            _map = Screens.Map!;
            Check(_map.CanProcess() && audio.Song == "chapter-intro");
            await PressWhile(() => Scene.Conversation is null, 1000);
            for (var i = 0; i < 30; i++)
            {
                await Press(skip);
            }

            Check(Scene is { IsInEvent: true, IsSkipping: false, Conversation.IsOver: false }, $"{skip.AsText()} in a hurry skips something of the map");
            await Seconds(0.5);
            Check(!Screens.GetChildren().OfType<ChapterOpening>().Any());
            var talk = Scene.Conversation;
            await Press(skip);
            Check(talk?.IsOver == true || Scene.IsSkipping, $"After a pause, {skip.AsText()} does not skip anything of the map");

            async Task PressWhile(Func<bool> isWaiting, int frames)
            {
                for (var i = 0; isWaiting(); i += 4)
                {
                    if (i > frames)
                    {
                        throw new InvalidOperationException($"After pressing {skip.AsText()}, what was there is still there.");
                    }

                    await Press(skip);
                }
            }
        }

        Engine.TimeScale = 4;

        static InputEventMouseButton Click(Vector2 place) => new() { ButtonIndex = MouseButton.Left, Position = place, GlobalPosition = place };

        async Task Press(InputEvent input)
        {
            await Send(input, true);
            await Send(input, false);
        }
    }

    /// <summary>At its end, the song of the history goes on until that of the card.</summary>
    private async Task CheckSkippedEnd()
    {
        await OpenOpening();
        await UntilTick(16 + 1728 + 10);
        await Tap(PhysicalKey(Key.M));
        Check(Before.Current is HistoryScreen { CanSkip: false } && Screens.Sound is { Song: "jugdral-history" } && IsVolume(1));
    }

    /// <summary>It is seen in every size, and the button of the mouse is on the screen.</summary>
    private async Task CheckOpeningFits()
    {
        await OpenOpening();
        await UntilTick(200);
        foreach (var size in StyleSizes.Concat([new(640, 360), new(720, 1280)]))
        {
            GetWindow().Size = size;
            await Frames(3);
            var screen = GetViewport().GetVisibleRect();
            Check(Before.Current!.GetGlobalRect() == screen, $"The history takes {Before.Current.GetGlobalRect()} in {size}");
            Check(screen.Encloses(Before.SkipButton!.GetGlobalRect()), $"The button takes {Before.SkipButton.GetGlobalRect()} in {size}");
        }
    }

    /// <summary>As in the original, a saved game goes on from the map.</summary>
    private async Task CheckOpeningOfSavedGame()
    {
        await PutOneSave();
        await OpenTitle();
        await new Keyboard(this).ChooseInTitle("Continue");
        await Frames(2);
        Check(Screens is { Opening: null, Map: { } map } && map.Battle.Step == BattleStep.Free && !Screens.GetChildren().OfType<ChapterOpening>().Any());
    }

    /// <summary>The English ROM is optional, and a chapter that is not there says so.</summary>
    private async Task CheckOpeningWithoutEnglish()
    {
        await OpenTitle();
        var folder = Path.Combine(CopyOfData(), "opening");
        var data = OpeningData.Load(folder);
        foreach (var file in Directory.EnumerateFiles(folder, "*-english.png").ToArray())
        {
            File.Delete(file);
        }

        (data with
        {
            Pictures = [.. data.Pictures.Where(name => !name.EndsWith("-english"))],
            History = data.History with { English = null },
            Card = data.Card with { Chapters = [.. data.Card.Chapters.Select(card => card with { English = null })] },
        }).Save(folder);
        ChapterOpening.CheckFiles(folder, 0);
        try
        {
            ChapterOpening.CheckFiles(folder, 1);
            Check(false, "There is no card of the first chapter, and nothing says so");
        }
        catch (InvalidDataException error)
        {
            Check(error.Message.Contains("chapter 1") && error.Message.Contains("Run the extractor"));
        }

        Check(LooseNodes == 0);
        DeleteBrokenData();
    }

    private async Task OpenOpening()
    {
        await OpenTitle();
        // Not with a tap, whose wait would hide the first frames.
        Screens.Title!.Menu.Select(0);
        Screens.Title.Menu.Choose();
        await Frames(1);
        Check(Screens is { Title: null, Opening: not null, Map: not null });
    }

    private async Task UntilTick(int ticks)
    {
        var start = Engine.GetProcessFrames();
        while (Engine.GetProcessFrames() - start < (ulong)(ticks / Engine.TimeScale))
        {
            await Frames(1);
        }
    }

    /// <summary>Goes on until the second turn. Returns how the game is then, with its luck.</summary>
    private async Task<string> PlayedFromHere()
    {
        await UntilReady();
        await EndTurn(new Keyboard(this));
        return Everything();
    }
}
