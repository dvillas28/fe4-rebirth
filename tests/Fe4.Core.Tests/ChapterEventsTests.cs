using System.Text.Json;
using Fe4.Core.Data;

namespace Fe4.Core.Tests;

public sealed class ChapterEventsTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());

    private static readonly ChapterData Chapter = new(
        10,
        8,
        [
            new("軍", 0, [Allegiance.Own, Allegiance.Enemy]),
            new(null, null, [Allegiance.Enemy, Allegiance.Own]),
        ],
        [new(0, LocationKind.Castle, "城", 2, 3), new(1, LocationKind.Village, null, 9, 7)],
        [new(1, 2, 3, 0, false, null, null), new(69, 9, 0, 1, true, 4, 0)],
        [new(69, 9, 0, 1, false, 7, 13)]);

    private static readonly TileChange Bridge = new(3, 4, [[5]]);

    private string FilePath => Path.Combine(_folder, "chapters", "test-events.json");

    public static TheoryData<string, ChapterEvents> InvalidEvents => new()
    {
        { "army 2, which does not exist", With(new GiveCastle(2, 0)) },
        { "location 1, which is not a castle", With(new GiveCastle(1, 1)) },
        { "location 1, which is not a castle", With(new GuardCastle(1, 1)) },
        { "location 5, which is not a castle", With(new GoIntoCastle(1, 5)) },
        { "army 9, which does not exist", With(Arrival with { Army = 9 }) },
        { "uses (10, 3), off the 10x8 map", With(Arrival with { X = 10 }) },
        { "uses (0, 8), off the 10x8 map", With(Arrival with { FromY = 8 }) },
        { "unit 1 of a group of 1", With(new ArriveFromGroup(1, null)) },
        { "unit 2 of a group of 2", With(new ShowUnit(2, null)) },
        { "uses (10, 1), off", With(new ArriveFromGroup(0, new ArrivalWalk(10, 1, 4, 2))) },
        { "the event 80, but they go from 0 to 79", With(new Remember(80)) },
        { "the event -1", With(new Forget(-1)) },
        { "the lasting event 256", With(new RememberForever(256)) },
        { "the event 81", With(new IfHappened(81, [], [])) },
        { "the event 82", With(new IfHappened(1, [new Remember(82)], [])) },
        { "the event 83", With(new IfHappened(1, [], [new Remember(83)])) },
        { "the event 90", With() with { Rules = [new EventRule(new PhaseBegan(1, 1), 90, [], [])] } },
        { "the event 91", With() with { Rules = [new EventRule(null, null, [new EventCheck(91, true)], [])] } },
        { "cannot happen only once", With() with { Rules = [new EventRule(null, 3, [], [])] } },
        { "the event 92", With() with { MapChanges = [new MapChangeRule(92, Bridge)] } },
        { "off the 10x8 map", With() with { MapChanges = [new MapChangeRule(1, Bridge with { X = 10 })] } },
        { "the tile 1024, which does not exist", With() with { MapChanges = [new MapChangeRule(1, new TileChange(0, 0, [[1024]]))] } },
        { "the event 93", With() with { Talks = [new TalkPair(93, 1, 2)] } },
        { "Character 1 has the lasting event 256", With() with { HomeLines = [new HomeLines(1, 2, 3, 256)] } },
        { "different things at home", With() with { HomeLines = [new HomeLines(1, 2, 3, null), new HomeLines(1, 4, 5, null)] } },
        { "The opening has FadeInWorldMap, which only a narration", With() with { Opening = [new FadeInWorldMap()] } },
        { "The opening changes the battle with Leave", With() with { Opening = [new Leave(1)] } },
    };

    private static Arrive Arrival => new(7, Army: 0, FromX: 0, FromY: 0, X: 3, Y: 3, Speed: 4, Color: 2, IsLeader: false, Ai: null);

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void SavedEventsLoadTheSame()
    {
        WalkMove[] moves = [new(WalkAction.UpLeft, 3), new(WalkAction.Stop)];
        EventStep[] steps =
        [
            new Remember(1), new Forget(2), new RememberForever(200), new IfHappened(3, [new Leave(4)], [new EndChapter()]),
            new ChangeMap(), Arrival, new ArriveFromGroup(0, new ArrivalWalk(1, 2, 3, 4)), new ArriveRestOfGroup(), new Leave(5),
            new GiveCastle(1, 0), new GuardCastle(6, 0), new GiveItem(null, 7, 1), new GiveItem(8, 9, 2), new WantToTalk(1, 2),
            new PayForCastles(), new EndChapter(), new Speak(10), new Speak(11, FightMoment.Before, Music: 12),
            new Speak(13, Backdrop: new Backdrop(1, 2, 3)), new SpeakAtHome(1, 2, 3, 4, new Backdrop(0, 3, 2)), new ShowCastleName(14, 1, 150), new PlayMusic(15), new ResumeMusic(),
            new PlaySound(16), new Pause(17), new FadeOut(2), new FadeIn(3), new PlaceCamera(1, 2), new ScrollCamera(3, 4, 5),
            new ScrollCameraAlong(moves, 1), new WalkAlong(18, 1, 2, 3, 4, moves), new WalkAway(19, 1, 2, 3, 4),
            new WaitForWalkers(), new ResumeWalkers(), new StageFight(20, 21, 1, 2, 22, 23), new GoIntoCastle(24, 0),
            new PointAt(25), new ShowUnit(1, null), new ShowOtherUnits(), new WaitForScene(),
        ];
        Occurrence[] occurrences =
        [
            new CastleSeized(0, 1), new HomeCastleEntered(1, 0), new VillageVisited(null, 1), new CharactersTalked(1, 2),
            new CharactersFought(0, null, null, 3), new CharacterFell(4, null), new CharacterLost(5, 0), new PhaseBegan(null, 1),
            new CaptiveReturned(1),
        ];
        Assert.Equal(KnownIn<EventStep>().Where(type => !type.IsSubclassOf(typeof(WorldMapStep))).ToHashSet(), steps.Select(step => step.GetType()).ToHashSet());
        Assert.Equal(KnownIn<Occurrence>(), occurrences.Select(occurrence => occurrence.GetType()).ToHashSet());
        var events = new ChapterEvents(
            [.. steps.OfType<StageStep>()],
            [
                new EventRule(null, null, [new EventCheck(1, false), new EventCheck(2, true)], steps),
                .. occurrences.Select((occurrence, i) => new EventRule(occurrence, i, [], [])),
            ],
            [new MapChangeRule(4, Bridge)],
            [new TalkPair(5, 1, 2)],
            [new HomeLines(1, 2, 3, null), new HomeLines(4, 5, 6, 7)]);
        events.Save(FilePath);

        var loaded = ChapterEvents.Load(FilePath, Chapter);

        // What the file loses would also be missing here, so the types of everything are compared on their own.
        Assert.Equal(JsonSerializer.Serialize(events), JsonSerializer.Serialize(loaded));
        Assert.Equal(occurrences, loaded.Rules.Skip(1).Select(rule => rule.When));
        Assert.Equal(steps.Where(IsFlat), loaded.Rules[0].Then.Where(IsFlat));
        Assert.Equal(steps.Length, loaded.Rules[0].Then.Length);

        // Those that have a list inside are only equal if they are the same object.
        static bool IsFlat(EventStep step) => step is not (IfHappened or WalkAlong or ScrollCameraAlong);
        static HashSet<Type> KnownIn<T>() =>
            [.. typeof(T).Assembly.GetTypes().Where(type => type.IsSubclassOf(typeof(T)) && !type.IsAbstract)];
    }

    [Theory]
    [MemberData(nameof(InvalidEvents), DisableDiscoveryEnumeration = true)]
    public void InvalidEventsAreRejected(string problem, ChapterEvents events)
    {
        events.Save(FilePath);

        var error = Assert.Throws<InvalidDataException>(() => ChapterEvents.Load(FilePath, Chapter));

        Assert.Contains(problem, error.Message);
        Assert.Contains("Run the extractor again", error.Message);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("not json")]
    [InlineData("""{"opening": [{"step": "dance"}], "rules": [], "mapChanges": [], "talks": [], "homeLines": []}""")]
    [InlineData("""{"opening": [{"step": "pause"}], "rules": [], "mapChanges": [], "talks": [], "homeLines": []}""")]
    [InlineData("""{"opening": [{"step": "scrollCameraAlong", "speed": 1}], "rules": [], "mapChanges": [], "talks": [], "homeLines": []}""")]
    [InlineData("""{"opening": [], "rules": [{"if": []}], "mapChanges": [], "talks": [], "homeLines": []}""")]
    [InlineData("""{"opening": [], "rules": [{"then": []}], "mapChanges": [], "talks": [], "homeLines": []}""")]
    [InlineData("""{"opening": [], "rules": [], "mapChanges": [], "talks": []}""")]
    [InlineData("""{"opening": [], "rules": [], "mapChanges": [], "talks": [], "homeLines": [{"characterId": 1}]}""")]
    [InlineData("""{"opening": [], "rules": [], "mapChanges": [{"event": 1}], "talks": [], "homeLines": []}""")]
    public void FileThatIsNotOfEventsIsRejected(string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, text);

        Assert.Throws<InvalidDataException>(() => ChapterEvents.Load(FilePath, Chapter));
    }

    [Fact]
    public void WhatARuleDoesNotSayCanBeAnything()
    {
        Assert.True(new CastleSeized(0, 1).Covers(new CastleSeized(0, 1)));
        Assert.False(new CastleSeized(0, 1).Covers(new CastleSeized(1, 1)));
        Assert.False(new CastleSeized(0, 1).Covers(new CastleSeized(0, 2)));
        Assert.True(new PhaseBegan(null, 1).Covers(new PhaseBegan(7, 1)));
        Assert.False(new PhaseBegan(7, 1).Covers(new PhaseBegan(8, 1)));
        Assert.False(new CharacterLost(1, null).Covers(new CharacterFell(1, 2)));
        Assert.False(new CharactersTalked(1, 2).Covers(new CharactersTalked(2, 1)));
    }

    [Fact]
    public void ItDoesNotMatterWhoStartsAFight()
    {
        var rule = new CharactersFought(0, null, null, 64);

        Assert.True(rule.Covers(new CharactersFought(0, 7, 1, 64)));
        Assert.True(rule.Covers(new CharactersFought(1, 64, 0, 7)));
        Assert.False(rule.Covers(new CharactersFought(1, 7, 0, 64)));
        Assert.False(rule.Covers(new CharactersFought(2, 7, 1, 64)));
    }

    /// <summary>A rule with some steps, and nothing else.</summary>
    private static ChapterEvents With(params EventStep[] steps) =>
        new([], [new EventRule(new PhaseBegan(1, 1), null, [], steps)], [], [], []);

    [Fact]
    public void MissingFieldIsNamed()
    {
        With(new Pause(1)).Save(FilePath);
        MissingField.Check(FilePath, json => json["rules"]![0], "then",
            () => ChapterEvents.Load(FilePath, Chapter));
    }

    [Fact]
    public void MissingStepDiscriminatorIdentifiesTheFileAndRecovery()
    {
        new ChapterEvents([new Pause(1)], [], [], [], []).Save(FilePath);
        var message = MissingField.Check(FilePath, json => json["opening"]![0], "step",
            () => ChapterEvents.Load(FilePath, Chapter));
        Assert.Contains("$.opening[0]", message);
    }

    [Fact]
    public void MissingOccurrenceDiscriminatorIdentifiesTheRule()
    {
        With(new Pause(1)).Save(FilePath);
        var message = MissingField.Check(FilePath, json => json["rules"]![0]!["when"], "what",
            () => ChapterEvents.Load(FilePath, Chapter));
        Assert.Contains("$.rules[0].when", message);
    }
}
