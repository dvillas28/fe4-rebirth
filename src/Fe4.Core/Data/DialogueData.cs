using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fe4.Core.Data;

/// <summary>Keys are the addresses already used by Speak, StageFight, ShowCastleName and HomeLines.</summary>
public sealed record DialogueData(Dictionary<int, Conversation> Conversations)
{
    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var stream = File.Create(path);
        JsonSerializer.Serialize(stream, this, JsonFormat.Options);
    }

    public static DialogueData Load(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            var data = JsonSerializer.Deserialize<DialogueData>(stream, JsonFormat.ExtractedData);
            if (data?.Conversations is not { Count: > 0 } || data.Conversations.Values.Any(conversation =>
                conversation is null || !Valid(conversation.Japanese) ||
                conversation.English is not null && !Valid(conversation.English)))
            {
                throw new InvalidDataException("Missing or invalid dialogue.");
            }

            return data;
        }
        catch (NotSupportedException error)
        {
            throw new InvalidDataException(
                $"{path} is incomplete. Dialogue cues require 'cue'. {error.Message} Run the extractor again.",
                error);
        }
        catch (Exception error) when (error is JsonException or InvalidDataException)
        {
            throw new InvalidDataException($"Invalid conversations in {path}. {error.Message} Run the extractor again as in README.", error);
        }
    }

    private static bool Valid(DialogueCue[]? cues) => cues is { Length: > 0 } && cues.All(cue => cue switch
    {
        DialogueText text => !string.IsNullOrEmpty(text.Text),
        DialoguePause pause => pause.Frames is >= 0 and <= 255,
        LoadPortrait portrait => portrait.Id > 0,
        DialogueCommand command => Enum.IsDefined(command.Action),
        _ => false,
    });
}

public sealed record Conversation(DialogueCue[] Japanese, DialogueCue[]? English);

[JsonPolymorphic(TypeDiscriminatorPropertyName = "cue")]
[JsonDerivedType(typeof(DialogueText), "text")]
[JsonDerivedType(typeof(DialoguePause), "pause")]
[JsonDerivedType(typeof(LoadPortrait), "loadPortrait")]
[JsonDerivedType(typeof(DialogueCommand), "command")]
[JsonDerivedType(typeof(ShowMarker), "showMarker")]
[JsonDerivedType(typeof(HideMarker), "hideMarker")]
[JsonDerivedType(typeof(LoadMapPortrait), "loadMapPortrait")]
[JsonDerivedType(typeof(FadeInMapPortrait), "fadeInMapPortrait")]
[JsonDerivedType(typeof(FadeOutMapPortrait), "fadeOutMapPortrait")]
[JsonDerivedType(typeof(HighlightCue), "highlight")]
[JsonDerivedType(typeof(EndHighlightCue), "endHighlight")]
public abstract record DialogueCue;

public sealed record DialogueText(string Text) : DialogueCue;
public sealed record DialoguePause([property: JsonRequired] int Frames) : DialogueCue;
public sealed record LoadPortrait([property: JsonRequired] int Id) : DialogueCue;
public sealed record DialogueCommand([property: JsonRequired] DialogueAction Action) : DialogueCue;

/// <summary>Each script starts on the left. A selection directs subsequent cues to that box until the next selection.</summary>
public enum DialogueAction
{
    SelectLeft, SelectRight, OpenBox, CloseBox, UnloadPortrait, NewLine, Clear,
    /// <summary>Scroll all three lines out of the active box.</summary>
    Scroll,
    /// <summary>Scroll three lines out of each box and restore the active side.</summary>
    ScrollAll,
    WaitForInput, SpaceOnePixel, SpaceFourPixels,
}
