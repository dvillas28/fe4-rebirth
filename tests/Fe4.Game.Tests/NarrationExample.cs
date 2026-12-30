using Fe4.Core.Data;
using Fe4.Game.Opening;

namespace Fe4.Game.Tests;

/// <summary>A small map of the continent, with the times of the original.</summary>
internal static class NarrationExample
{
    public static readonly WorldMapMarker Castle = new(
        1, [new("shiny", 0, 0, Flipped: false), new("step", 2, 1, Flipped: false), new("step", 4, 0, Flipped: true)], new WorldMapShadow("shadow", 100, 50));

    public static readonly WorldMapData Data = new(
        ["map", "lines", "region", "shadow", "shiny", "step", "box", "bright", "dark"],
        "map",
        EnglishMap: null,
        "lines",
        new WorldMapView(8, 2, 241, 166, [2, 8], [6, 4], FadeInTicks: 8, FadeOutTicks: 2, ScrollStep: 1),
        [new(MapRegion.Verdane, "region")],
        new WorldMapLight([0, 1, 2, 3], Ticks: 2),
        [Castle, new(2, [new("step", 0, 0, Flipped: false)], Shadow: null)],
        new WorldMapMarkerTimes(PieceTicks: 8, Colors: 2, ColorTicks: 4, ShadowSteps: 16, ShadowInTicks: 4, ShadowOutTicks: 2),
        new WorldMapPortraitFade([20, 10, 0], InTicks: 4, OutTicks: 2),
        new WorldMapBox(
            "box", 8, 168, HiddenRows: 2, 16, 176, 16, new WindowText("narration", "#393939", "#efffff", "#000008"), LetterTicks: 3,
            new WorldMapNext("bright", "dark", 226, 196, Ticks: 32, DarkTicks: 12)));

    public static readonly DialogueCommand NewLine = new(DialogueAction.NewLine);
    public static readonly DialogueCommand Scroll = new(DialogueAction.Scroll);
    public static readonly DialogueCommand Wait = new(DialogueAction.WaitForInput);

    public static NarrationTimeline Timeline(params EventStep[] steps) => new(new NarrationData(steps), Data, isEnglish: false);

    public static Narrate Say(params DialogueCue[] cues) => new(new Conversation(cues, null));
}
