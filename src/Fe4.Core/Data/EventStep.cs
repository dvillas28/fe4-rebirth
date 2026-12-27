using System.Text.Json.Serialization;

namespace Fe4.Core.Data;

/// <summary>One thing that an event of a chapter does. They go one after another.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "step")]
[JsonDerivedType(typeof(Remember), "remember")]
[JsonDerivedType(typeof(Forget), "forget")]
[JsonDerivedType(typeof(RememberForever), "rememberForever")]
[JsonDerivedType(typeof(IfHappened), "ifHappened")]
[JsonDerivedType(typeof(ChangeMap), "changeMap")]
[JsonDerivedType(typeof(Arrive), "arrive")]
[JsonDerivedType(typeof(ArriveFromGroup), "arriveFromGroup")]
[JsonDerivedType(typeof(ArriveRestOfGroup), "arriveRestOfGroup")]
[JsonDerivedType(typeof(Leave), "leave")]
[JsonDerivedType(typeof(GiveCastle), "giveCastle")]
[JsonDerivedType(typeof(GuardCastle), "guardCastle")]
[JsonDerivedType(typeof(GiveItem), "giveItem")]
[JsonDerivedType(typeof(WantToTalk), "wantToTalk")]
[JsonDerivedType(typeof(PayForCastles), "payForCastles")]
[JsonDerivedType(typeof(EndChapter), "endChapter")]
[JsonDerivedType(typeof(Speak), "speak")]
[JsonDerivedType(typeof(SpeakAtHome), "speakAtHome")]
[JsonDerivedType(typeof(ShowCastleName), "showCastleName")]
[JsonDerivedType(typeof(PlayMusic), "playMusic")]
[JsonDerivedType(typeof(ResumeMusic), "resumeMusic")]
[JsonDerivedType(typeof(PlaySound), "playSound")]
[JsonDerivedType(typeof(Pause), "pause")]
[JsonDerivedType(typeof(FadeOut), "fadeOut")]
[JsonDerivedType(typeof(FadeIn), "fadeIn")]
[JsonDerivedType(typeof(PlaceCamera), "placeCamera")]
[JsonDerivedType(typeof(ScrollCamera), "scrollCamera")]
[JsonDerivedType(typeof(ScrollCameraAlong), "scrollCameraAlong")]
[JsonDerivedType(typeof(WalkAlong), "walkAlong")]
[JsonDerivedType(typeof(WalkAway), "walkAway")]
[JsonDerivedType(typeof(WaitForWalkers), "waitForWalkers")]
[JsonDerivedType(typeof(ResumeWalkers), "resumeWalkers")]
[JsonDerivedType(typeof(WaitForScene), "waitForScene")]
[JsonDerivedType(typeof(StageFight), "stageFight")]
[JsonDerivedType(typeof(GoIntoCastle), "goIntoCastle")]
[JsonDerivedType(typeof(PointAt), "pointAt")]
[JsonDerivedType(typeof(ShowUnit), "showUnit")]
[JsonDerivedType(typeof(ShowOtherUnits), "showOtherUnits")]
[JsonDerivedType(typeof(FadeInWorldMap), "fadeInWorldMap")]
[JsonDerivedType(typeof(FadeOutWorldMap), "fadeOutWorldMap")]
[JsonDerivedType(typeof(ScrollWorldMap), "scrollWorldMap")]
[JsonDerivedType(typeof(HighlightRegion), "highlightRegion")]
[JsonDerivedType(typeof(Narrate), "narrate")]
[JsonDerivedType(typeof(ClearNarration), "clearNarration")]
public abstract record EventStep;

/// <summary>
/// Something for the game to show. By itself it does not change the battle. What takes time goes on while the next steps
/// begin, until a <see cref="WaitForScene"/>.
/// </summary>
public abstract record StageStep : EventStep;

/// <summary>From now on, something has happened in the chapter.</summary>
/// <param name="Event">Its number in the chapter.</param>
public sealed record Remember([property: JsonRequired] int Event) : EventStep;

/// <summary>From now on, it is as if something had not happened in the chapter.</summary>
/// <param name="Event">Its number in the chapter.</param>
public sealed record Forget([property: JsonRequired] int Event) : EventStep;

/// <summary>From now on, something has happened, also in the chapters that follow.</summary>
/// <param name="Event">Its number in the whole game.</param>
public sealed record RememberForever([property: JsonRequired] int Event) : EventStep;

/// <summary>What follows depends on what has happened in the chapter.</summary>
/// <param name="Event">Its number in the chapter.</param>
public sealed record IfHappened([property: JsonRequired] int Event, EventStep[] Then, EventStep[] Otherwise) : EventStep;

/// <summary>Replaces the tiles that go with what has happened. See <see cref="ChapterEvents.MapChanges"/>.</summary>
public sealed record ChangeMap : EventStep;

/// <summary>A character joins an army and walks onto the map.</summary>
/// <param name="FromX">Where it is first seen.</param>
/// <param name="X">Where it goes. If there is someone, to the nearest free tile.</param>
/// <param name="Speed">Of its walk, as a raw number.</param>
/// <param name="Color">Of its sprite, as a raw number.</param>
/// <param name="Ai">See <see cref="UnitPlacement.Ai"/>.</param>
public sealed record Arrive(
    [property: JsonRequired] int CharacterId,
    [property: JsonRequired] int Army,
    [property: JsonRequired] int FromX,
    [property: JsonRequired] int FromY,
    [property: JsonRequired] int X,
    [property: JsonRequired] int Y,
    [property: JsonRequired] int Speed,
    [property: JsonRequired] int Color,
    [property: JsonRequired] bool IsLeader,
    int? Ai) : EventStep;

/// <summary>One of <see cref="ChapterData.ArrivingUnits"/> walks to its tile, or to the nearest free one.</summary>
/// <param name="Unit">Its place in the list, counted from 0.</param>
/// <param name="Walk">Null if it just appears on its tile, which must be free.</param>
public sealed record ArriveFromGroup([property: JsonRequired] int Unit, ArrivalWalk? Walk) : EventStep;

/// <param name="FromX">Where it is first seen.</param>
/// <param name="Speed">As a raw number.</param>
/// <param name="Color">Of its sprite, as a raw number.</param>
public sealed record ArrivalWalk(
    [property: JsonRequired] int FromX,
    [property: JsonRequired] int FromY,
    [property: JsonRequired] int Speed,
    [property: JsonRequired] int Color);

/// <summary>Everyone in <see cref="ChapterData.ArrivingUnits"/> who has not arrived yet appears on its tile, which must be free.</summary>
public sealed record ArriveRestOfGroup : EventStep;

/// <summary>A character is no longer in the battle, if it was.</summary>
public sealed record Leave([property: JsonRequired] int CharacterId) : EventStep;

/// <summary>An army has a castle without fighting for it. If it was the home of another army, its units leave.</summary>
/// <param name="Castle">The number of its location.</param>
public sealed record GiveCastle([property: JsonRequired] int Army, [property: JsonRequired] int Castle) : EventStep;

/// <summary>A character goes to guard a castle, and has already acted in this phase.</summary>
/// <param name="Castle">The number of its location.</param>
public sealed record GuardCastle([property: JsonRequired] int CharacterId, [property: JsonRequired] int Castle) : EventStep;

/// <param name="CharacterId">If null, who made the event happen.</param>
/// <param name="Number">Which of the items that exist once in the game it is.</param>
public sealed record GiveItem(int? CharacterId, [property: JsonRequired] int ItemId, [property: JsonRequired] int Number) : EventStep;

/// <summary>From now on a character can start a conversation with another.</summary>
public sealed record WantToTalk([property: JsonRequired] int CharacterId, [property: JsonRequired] int TargetId) : EventStep;

/// <summary>The player's units get gold for the castles that the player and the allies have.</summary>
public sealed record PayForCastles : EventStep;

/// <summary>The player won.</summary>
public sealed record EndChapter : EventStep;

/// <param name="Dialogue">Where the ROM has it.</param>
/// <param name="Moment">When it is seen, if it goes with a fight.</param>
/// <param name="Backdrop">Null if it goes over the map.</param>
/// <param name="Music">What plays meanwhile, as a raw number. Null if it does not change.</param>
public sealed record Speak(
    [property: JsonRequired] int Dialogue, FightMoment? Moment = null, Backdrop? Backdrop = null, int? Music = null) : StageStep;

public enum FightMoment
{
    /// <summary>On the map, before the fight is seen.</summary>
    Before,
    Start,
    Death,
}

/// <summary>Someone arrives home and who it loves replies.</summary>
/// <remarks>
/// The scripts of the ROM do not have it: the rules make it from <see cref="HomeLines"/>. Both are there from the start: who
/// arrives on the left, and who waits on the right.
/// </remarks>
/// <param name="ArrivingId">The number of the character.</param>
/// <param name="Greeting">Where the ROM has it.</param>
/// <param name="WaitingId">The number of the character.</param>
/// <param name="Reply">Where the ROM has it.</param>
public sealed record SpeakAtHome(
    [property: JsonRequired] int ArrivingId,
    [property: JsonRequired] int Greeting,
    [property: JsonRequired] int WaitingId,
    [property: JsonRequired] int Reply,
    Backdrop Backdrop) : StageStep;

/// <summary>A picture behind a conversation. All are raw numbers.</summary>
/// <param name="Exit">How it goes away.</param>
/// <param name="Fade">How long it takes to appear.</param>
public sealed record Backdrop(
    [property: JsonRequired] int Picture, [property: JsonRequired] int Exit, [property: JsonRequired] int Fade);

/// <param name="Text">Where the ROM has it.</param>
/// <param name="Color">As a raw number.</param>
public sealed record ShowCastleName(
    [property: JsonRequired] int Text, [property: JsonRequired] int Color, [property: JsonRequired] int Frames) : StageStep;

/// <param name="Song">As a raw number.</param>
public sealed record PlayMusic([property: JsonRequired] int Song) : StageStep;

/// <summary>Plays the music of the phase again.</summary>
public sealed record ResumeMusic : StageStep;

/// <param name="Sound">As a raw number.</param>
public sealed record PlaySound([property: JsonRequired] int Sound) : StageStep;

/// <param name="Frames">The original shows 60 in a second.</param>
public sealed record Pause([property: JsonRequired] int Frames) : StageStep;

/// <param name="Speed">As a raw number.</param>
public sealed record FadeOut([property: JsonRequired] int Speed) : StageStep;

/// <param name="Speed">As a raw number.</param>
public sealed record FadeIn([property: JsonRequired] int Speed) : StageStep;

/// <summary>Puts a tile at the top left of the screen at once.</summary>
public sealed record PlaceCamera([property: JsonRequired] int X, [property: JsonRequired] int Y) : StageStep;

/// <summary>Moves the map until a tile is at the top left of the screen.</summary>
/// <param name="Speed">As a raw number.</param>
public sealed record ScrollCamera(
    [property: JsonRequired] int X, [property: JsonRequired] int Y, [property: JsonRequired] int Speed) : StageStep;

/// <param name="Speed">As a raw number.</param>
public sealed record ScrollCameraAlong(WalkMove[] Moves, [property: JsonRequired] int Speed) : StageStep;

/// <summary>The sprite of a character walks. It has nothing to do with its unit, if there is one.</summary>
/// <param name="Speed">As a raw number.</param>
/// <param name="Color">As a raw number.</param>
public sealed record WalkAlong(
    [property: JsonRequired] int CharacterId,
    [property: JsonRequired] int FromX,
    [property: JsonRequired] int FromY,
    [property: JsonRequired] int Speed,
    [property: JsonRequired] int Color,
    WalkMove[] Moves) : StageStep;

/// <summary>The sprite of a character walks from where its unit is, and is not seen any more.</summary>
/// <param name="Speed">As a raw number.</param>
/// <param name="Color">As a raw number.</param>
public sealed record WalkAway(
    [property: JsonRequired] int CharacterId,
    [property: JsonRequired] int ToX,
    [property: JsonRequired] int ToY,
    [property: JsonRequired] int Speed,
    [property: JsonRequired] int Color) : StageStep;

/// <summary>Nothing else happens until every sprite arrives or stops.</summary>
public sealed record WaitForWalkers : StageStep;

/// <summary>The sprites that stopped go on.</summary>
public sealed record ResumeWalkers : StageStep;

/// <summary>
/// Nothing else happens until what the steps before began is over. Sprites that walk can go on: they have their own
/// <see cref="WaitForWalkers"/>.
/// </summary>
public sealed record WaitForScene : StageStep;

/// <summary>
/// A fight whose outcome is already written: a critical hit that defeats the target. It does not change the units, but the
/// rules that wait for a <see cref="CharacterFell"/> run.
/// </summary>
/// <param name="X">Where the attacker goes.</param>
/// <param name="Dialogue">Where the ROM has what they say when it starts.</param>
/// <param name="DeathDialogue">Where the ROM has the last words of the target.</param>
public sealed record StageFight(
    [property: JsonRequired] int AttackerId,
    [property: JsonRequired] int TargetId,
    [property: JsonRequired] int X,
    [property: JsonRequired] int Y,
    [property: JsonRequired] int Dialogue,
    [property: JsonRequired] int DeathDialogue) : StageStep;

/// <summary>A character is no longer seen on the map, because it is inside a castle.</summary>
/// <param name="Castle">The number of its location.</param>
public sealed record GoIntoCastle([property: JsonRequired] int CharacterId, [property: JsonRequired] int Castle) : StageStep;

/// <summary>The cursor goes to a character.</summary>
public sealed record PointAt([property: JsonRequired] int CharacterId) : StageStep;

/// <summary>One of <see cref="ChapterData.StartingUnits"/> is seen for the first time.</summary>
/// <param name="Unit">Its place in the list, counted from 0.</param>
/// <param name="Walk">Null if it just appears on its tile.</param>
public sealed record ShowUnit([property: JsonRequired] int Unit, ArrivalWalk? Walk) : StageStep;

/// <summary>The rest of <see cref="ChapterData.StartingUnits"/> appears.</summary>
public sealed record ShowOtherUnits : StageStep;

/// <param name="Amount">
/// How many tiles, how many frames of a pause, or the new speed as a raw number. 0 for the rest.
/// </param>
public sealed record WalkMove([property: JsonRequired] WalkAction Action, int Amount = 0);

public enum WalkAction
{
    Left,
    Right,
    Up,
    Down,
    UpLeft,
    DownLeft,
    UpRight,
    DownRight,
    Pause,

    /// <summary>Stays until <see cref="ResumeWalkers"/>.</summary>
    Stop,
    ChangeSpeed,
    FaceLeft,
    FaceRight,
    FaceUp,
    FaceDown,
}
