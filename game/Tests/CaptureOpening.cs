using System.Text.Json;
using Fe4.Core.Data;
using Fe4.Game.Opening;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Tests;

/// <summary>Saves pictures of what comes before a chapter as the game draws it. <c>tools/check_opening_view.py</c> runs it and compares them.</summary>
public partial class CaptureOpening : Node
{
    private const int HistoryEnd = 1900;
    private const int CardEnd = 447;

    // How many frames of the history go by between two pictures. It is odd, so that the paper and the clouds are seen in all their steps.
    private const int Each = 13;

    // The same for the narration, which is much longer.
    private const int NarrationEach = 41;
    private const int NarrationEachInOthers = 401;

    private static readonly Vector2I[] OtherWindows = [new(1680, 720), new(640, 360), new(1511, 647), new(1024, 768), new(1366, 768), new(1280, 350)];

    private readonly List<object> _pictures = [];
    private string _folder = "";

    public override async void _Ready()
    {
        try
        {
            _folder = OS.GetCmdlineUserArgs().Single();
            var data = ProjectSettings.GlobalizePath("res://../extracted/opening");
            var english = OpeningData.Load(data);
            var japanese = english with
            {
                History = english.History with { English = null },
                Card = english.Card with { Chapters = [.. english.Card.Chapters.Select(card => card with { English = null })] },
            };
            foreach (var (language, opening) in new[] { ("english", english), ("japanese", japanese) })
            {
                await Capture(new Vector2I(1280, 720), Steps(HistoryEnd, Each), Steps(CardEnd, 1));
                foreach (var window in OtherWindows)
                {
                    await Capture(window, [16, 500, 1800], [20, 60, 250]);
                }

                async Task Capture(Vector2I window, int[] history, int[] card)
                {
                    GetWindow().Size = window;
                    await ToSignal(GetTree().CreateTimer(0.3), SceneTreeTimer.SignalName.Timeout);
                    await CaptureScreen(new HistoryScreen(opening.History), "history", language, data, history);
                    await CaptureScreen(new CardScreen(opening.Card, opening.Card.Chapters[0]), "card", language, data, card);
                }
            }

            foreach (var isEnglish in new[] { true, false })
            {
                await CaptureNarration(new Vector2I(1280, 720), isEnglish, NarrationEach);
                foreach (var window in OtherWindows)
                {
                    await CaptureNarration(window, isEnglish, NarrationEachInOthers);
                }
            }

            await File.WriteAllTextAsync(Path.Combine(_folder, "pictures.json"), JsonSerializer.Serialize(_pictures));
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }

        static int[] Steps(int end, int each) => [.. Enumerable.Range(0, end / each + 1).Select(i => i * each)];
    }

    /// <summary>Plays the whole narration, going on soon after it waits, and tells with each picture all that there is in it.</summary>
    private async Task CaptureNarration(Vector2I window, bool isEnglish, int each)
    {
        GetWindow().Size = window;
        await ToSignal(GetTree().CreateTimer(0.3), SceneTreeTimer.SignalName.Timeout);
        var folder = ProjectSettings.GlobalizePath("res://../extracted/world-map");
        var data = WorldMapData.Load(folder);
        var narration = NarrationData.Load(ProjectSettings.GlobalizePath("res://../extracted/chapters/prologue-narration.json"));
        var screen = new NarrationScreen(
            new NarrationTimeline(narration, data, isEnglish), data, isEnglish ? data.EnglishMap! : data.Map);
        screen.Load(folder);
        AddChild(screen);
        screen.SetProcess(false);
        screen._Process(0);
        var timeline = screen.Timeline;
        while (!timeline.IsOver)
        {
            screen._Process(1 / 60.0);
            if (timeline.Ticks % each == 0)
            {
                // The letters are the game's own, so what is behind them is also seen without them.
                screen.Lines.Hide();
                var (file, width, height) = await Shoot();
                screen.Lines.Show();
                var text = (await Shoot("text-")).File;
                var map = timeline.Map;
                _pictures.Add(new
                {
                    file,
                    text,
                    part = "narration",
                    language = isEnglish ? "english" : "japanese",
                    tick = timeline.Ticks,
                    width,
                    height,
                    scale = screen.Grid().Scale,
                    brightness = timeline.Brightness,
                    camera = new[] { map.Camera.X, map.Camera.Y },
                    region = map.Region?.ToString(),
                    level = map.RegionLevel,
                    shadow = map.Shadow is { } shadow ? new { shadow.Picture, shadow.X, shadow.Y } : null,
                    levels = map.ShadowLevels.ToArray(),
                    color = map.MarkerColor,
                    markers = map.Markers.Select(marker => new { marker.Marker.Marker, marker.X, marker.Y, marker.Seen }).ToArray(),
                    portraits = map.Portraits.Select(portrait => new { portrait.Id, portrait.X, portrait.Y, portrait.Floor }).ToArray(),
                    lines = timeline.Text?.Lines ?? [],
                    scrolled = timeline.Text?.Scrolled ?? 0,
                    arrow = !timeline.IsWaiting ? null : timeline.IsArrowDark ? "dark" : "bright",
                });
            }

            if (timeline.IsWaiting && timeline.Ticks % 40 == 0)
            {
                screen.Accept();
            }
        }

        screen.Free();
    }

    private async Task<(string File, int Width, int Height)> Shoot(string prefix = "")
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var file = $"{prefix}{_pictures.Count:D4}.png";
        using var texture = GetViewport().GetTexture();
        using var image = texture.GetImage();
        image.SavePng(Path.Combine(_folder, file));
        return (file, image.GetWidth(), image.GetHeight());
    }

    private async Task CaptureScreen(OpeningScreen screen, string part, string language, string data, int[] ticks)
    {
        screen.Load(data);
        AddChild(screen);
        // The time passes here, as fast as the pictures can be saved. The first call only starts it.
        screen.SetProcess(false);
        screen._Process(0);
        var last = 0;
        foreach (var tick in ticks)
        {
            screen._Process((tick - last) / 60.0);
            last = tick;
            var (file, width, height) = await Shoot();
            _pictures.Add(new
            {
                file,
                part,
                language,
                tick,
                width,
                height,
                scale = PixelGrid.Of(screen, new Rect2(Vector2.Zero, screen.Size)).Scale,
            });
        }

        screen.Free();
    }
}
