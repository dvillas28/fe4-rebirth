using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fe4.Core.Data;

/// <summary>What the narrator tells over the map of the continent before a chapter, and what the map does meanwhile.</summary>
/// <param name="Steps">
/// Only <see cref="PlayMusic"/>, <see cref="PlaySound"/>, <see cref="Pause"/>, <see cref="WaitForScene"/>,
/// <see cref="PlaceCamera"/> and every <see cref="WorldMapStep"/>.
/// </param>
public sealed record NarrationData(EventStep[] Steps)
{
    public const int MapPixels = 1024;
    public const int MapTiles = MapPixels / 16;
    public const int PortraitSlots = 6;
    public const int MarkerSlots = 8;
    public const int Markers = 48;

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var stream = File.Create(path);
        JsonSerializer.Serialize(stream, this, JsonFormat.Options);
    }

    public static NarrationData Load(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            var data = JsonSerializer.Deserialize<NarrationData>(stream, JsonFormat.ExtractedData);
            return data?.Steps is { Length: > 0 } steps && steps.All(Valid)
                ? data
                : throw new InvalidDataException("Missing or invalid steps.");
        }
        catch (NotSupportedException error)
        {
            throw new InvalidDataException(
                $"{path} is incomplete. Steps require 'step' and cues require 'cue'. {error.Message} Run the extractor again as in README.",
                error);
        }
        catch (Exception error) when (error is JsonException or InvalidDataException)
        {
            throw new InvalidDataException($"Invalid narration in {path}. {error.Message} Run the extractor again as in README.", error);
        }
    }

    private static bool Valid(EventStep? step) => step switch
    {
        PlayMusic or PlaySound or WaitForScene or FadeInWorldMap or FadeOutWorldMap or ClearNarration => true,
        Pause pause => pause.Frames >= 0,
        PlaceCamera camera => camera.X is >= 0 and < MapTiles && camera.Y is >= 0 and < MapTiles,
        ScrollWorldMap scroll => scroll.X is >= 0 and < MapPixels && scroll.Y is >= 0 and < MapPixels,
        HighlightRegion highlight => Enum.IsDefined(highlight.Region),
        Narrate { Text: { } text } => Valid(text.Japanese) && (text.English is null || Valid(text.English)),
        _ => false,
    };

    private static bool Valid(DialogueCue[]? cues) => cues is { Length: > 0 } && cues.All(cue => cue switch
    {
        DialogueText text => !string.IsNullOrEmpty(text.Text),
        DialoguePause pause => pause.Frames is >= 0 and <= 255,
        DialogueCommand command => command.Action is DialogueAction.NewLine or DialogueAction.Clear or DialogueAction.Scroll
            or DialogueAction.WaitForInput or DialogueAction.SpaceOnePixel or DialogueAction.SpaceFourPixels,
        ShowMarker marker => marker.Slot is >= 0 and < MarkerSlots && marker.Marker is >= 0 and < Markers
            && marker.X is >= 0 and <= 255 && marker.Y is >= 0 and <= 255,
        HideMarker marker => marker.Slot is >= 0 and < MarkerSlots,
        LoadMapPortrait portrait => portrait.Slot is >= 0 and < PortraitSlots && portrait.Id > 0,
        FadeInMapPortrait portrait => portrait.Slot is >= 0 and < PortraitSlots
            && portrait.X is >= 0 and <= 255 && portrait.Y is >= 0 and <= 255,
        FadeOutMapPortrait portrait => portrait.Slot is >= 0 and < PortraitSlots,
        HighlightCue highlight => Enum.IsDefined(highlight.Region),
        EndHighlightCue => true,
        _ => false,
    });
}

/// <summary>A part of the continent that can light up. The values are those of the original.</summary>
public enum MapRegion
{
    Verdane, Agustria, Silesse, Aed, Isaach, Munster, Thracia, Miletos, Grannvale, UnitedGrannvale, UnifiedThracia,
}

/// <summary>Happens on the map of the continent, so only a narration has it.</summary>
public abstract record WorldMapStep : StageStep;

/// <summary>The map of the continent appears.</summary>
public sealed record FadeInWorldMap : WorldMapStep;

/// <summary>The map of the continent disappears.</summary>
public sealed record FadeOutWorldMap : WorldMapStep;

/// <summary>Moves the map of the continent until this pixel is at the top left of the screen.</summary>
public sealed record ScrollWorldMap([property: JsonRequired] int X, [property: JsonRequired] int Y) : WorldMapStep;

/// <summary>A region lights up until <see cref="EndHighlightCue"/>.</summary>
public sealed record HighlightRegion([property: JsonRequired] MapRegion Region) : WorldMapStep;

/// <summary>
/// The narrator speaks in a box of two lines, which is always there. <see cref="DialogueAction.Scroll"/> takes out all that it has.
/// </summary>
public sealed record Narrate(Conversation Text) : WorldMapStep;

/// <summary>Removes the text, and with it the region or the shadow of a marker if they are still lit. The box stays empty.</summary>
public sealed record ClearNarration : WorldMapStep;

/// <summary>
/// Draws a marker, such as that of a castle or the arrow of an army. Its shadow lights up once and then fades by itself.
/// </summary>
/// <param name="X">In pixels of the screen, like <paramref name="Y"/>.</param>
/// <param name="Slot">Which of the markers on the screen it is, from 0.</param>
/// <param name="Marker">The number of its picture, from 0. See <see cref="WorldMapData.Markers"/>.</param>
public sealed record ShowMarker(
    [property: JsonRequired] int X,
    [property: JsonRequired] int Y,
    [property: JsonRequired] int Slot,
    [property: JsonRequired] int Marker) : DialogueCue;

/// <summary>Removes the picture of a marker. Its shadow goes on by itself, as in <see cref="ShowMarker"/>.</summary>
public sealed record HideMarker([property: JsonRequired] int Slot) : DialogueCue;

/// <summary>
/// Gets a portrait of <c>world-map/portraits</c> ready in one of the slots, from 0. It is not seen until
/// <see cref="FadeInMapPortrait"/>.
/// </summary>
public sealed record LoadMapPortrait([property: JsonRequired] int Slot, [property: JsonRequired] int Id) : DialogueCue;

/// <param name="X">Of its left side, in pixels of the screen.</param>
/// <param name="Y">Of its top, in pixels of the screen.</param>
public sealed record FadeInMapPortrait(
    [property: JsonRequired] int Slot,
    [property: JsonRequired] int X,
    [property: JsonRequired] int Y) : DialogueCue;

public sealed record FadeOutMapPortrait([property: JsonRequired] int Slot) : DialogueCue;

/// <summary>A region lights up while the narrator speaks.</summary>
public sealed record HighlightCue([property: JsonRequired] MapRegion Region) : DialogueCue;

/// <summary>The region that was lit goes back to normal.</summary>
public sealed record EndHighlightCue : DialogueCue;
