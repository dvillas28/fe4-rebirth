using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;

namespace Fe4.Extractor.Tests;

public sealed class EventExtractorTests(ExtractedDataFixture fixture) : IClassFixture<ExtractedDataFixture>
{
    private const int Yngvi = 1;
    private const int Sigurd = 1;
    private const int Quan = 6;
    private const int Midir = 7;
    private const int Ethlyn = 17;
    private const int Gerrard = 64;
    private const int DiMaggio = 65;
    private const int Gandolf = 77;
    private const int Arvis = 260;

    private const int YngviTaken = 0;
    private const int BridgeRaised = 23;

    private ChapterEvents Events => fixture.PrologueEvents;

    [Fact]
    public void AbductionIsInTheFirstPhaseOfTheEnemies()
    {
        var rule = Assert.Single(Events.Rules, rule => Equals(rule.When, new PhaseBegan(1, 1)));

        Assert.Equal(2, rule.Once);
        Assert.Empty(rule.If);
        // The addresses of the texts are in the disassembly.
        Assert.Contains(new StageFight(Gandolf, Midir, 33, 25, 0xB18E93, 0xB18ECD), rule.Then);
        Assert.Equal(
            [
                new Leave(Midir), new Leave(Gandolf), new Remember(BridgeRaised), new ChangeMap(), new GiveCastle(1, Yngvi),
                new GuardCastle(DiMaggio, Yngvi),
            ],
            rule.Then.Where(step => step is not StageStep));
    }

    [Fact]
    public void TroopsOfEvansWaitForYngvi()
    {
        var rule = Assert.Single(Events.Rules, rule => Equals(rule.When, new PhaseBegan(null, 1)));

        Assert.Equal((6, new EventCheck(YngviTaken, Happened: true)), (rule.Once, Assert.Single(rule.If)));
        // Counted from 0, in the order in which they come out of the castle.
        Assert.Equal(
            [13, 10, 8, 11, 9, 7, 12, 2, 5, 0, 1, 3, 4, 6, 14],
            rule.Then.OfType<ArriveFromGroup>().Select(arrival => arrival.Unit));
        Assert.Equal(new ArriveFromGroup(14, Walk: null), rule.Then.OfType<ArriveFromGroup>().Last());
    }

    [Fact]
    public void ArmyWithoutUnitsAlsoHasAnEvent()
    {
        var rule = Assert.Single(Events.Rules, rule => Equals(rule.When, new PhaseBegan(null, 3)));

        Assert.Equal((7, new EventCheck(YngviTaken, Happened: true)), (rule.Once, Assert.Single(rule.If)));
        Assert.Contains(new Arrive(Arvis, 3, 30, 0, 32, 3, 4, 6, IsLeader: true, Ai: 1), rule.Then);
    }

    [Fact]
    public void ConversationWithArvisDependsOnAzel()
    {
        var rules = Events.Rules.Where(rule => rule.Once == 19).ToArray();
        Assert.Equal([new CharactersTalked(Sigurd, Arvis), new CharactersTalked(Arvis, Sigurd)], rules.Select(rule => rule.When));

        // The silver sword.
        Assert.Contains(new GiveItem(Sigurd, 2, 10), rules[0].Then);
        var branch = Assert.Single(rules[0].Then.OfType<IfHappened>());
        Assert.Equal(26, branch.Event);
        Assert.NotEqual(branch.Then[0], branch.Otherwise[0]);
        // Both go on with what comes next.
        Assert.Equal(branch.Then.Skip(1), branch.Otherwise.Skip(1));
        Assert.Contains(new Leave(Arvis), branch.Then);
        Assert.Equal([new TalkPair(19, Sigurd, Arvis), new TalkPair(19, Arvis, Sigurd)], Events.Talks);
    }

    [Fact]
    public void OnlyQuanAndEthlynHaveSomeoneAtHome() => Assert.Equal(
        [new HomeLines(6, 0x8CF168, 0x8CF8EF, null), new HomeLines(17, 0x8CF29E, 0x8CFA2D, 5)], Events.HomeLines);

    [Fact]
    public void WordsOfAFightAreSaidOnce()
    {
        var rule = Assert.Single(Events.Rules, rule => Equals(rule.When, new CharactersFought(0, Midir, null, Gerrard)));

        var words = Assert.IsType<IfHappened>(Assert.Single(rule.Then));
        Assert.Empty(words.Then);
        Assert.Equal([new Remember(10), new Speak(0xB0CFE7, FightMoment.Before, Music: 0x43)], words.Otherwise);
    }

    [Fact]
    public void LastRuleOfTheActionsOnlyLooksAtWhatHappened()
    {
        var rule = Assert.Single(Events.Rules, rule => rule.When is null);

        Assert.Equal([new EventCheck(30, Happened: false), new EventCheck(10, Happened: true)], rule.If);
        Assert.Equal([new Remember(30)], rule.Then);
    }

    [Fact]
    public void BridgeHasATileForEachPosition()
    {
        Assert.Equal([23, 22], Events.MapChanges.Select(rule => rule.Event));
        Assert.Equal([(12, 15, 0x2D1), (12, 15, 0xBD)], Events.MapChanges.SelectMany(rule => rule.Change.Changed));
    }

    [Fact]
    public void WalksAreRead()
    {
        var evans = Events.Rules.Single(rule => Equals(rule.When, new PhaseBegan(null, 1)));

        Assert.Equal(
            [new(WalkAction.Right, 6), new(WalkAction.Stop)], Assert.Single(evans.Then.OfType<WalkAlong>()).Moves);
        var abduction = Events.Rules.Single(rule => Equals(rule.When, new PhaseBegan(1, 1)));
        Assert.Equal(
            [new(WalkAction.FaceDown), new(WalkAction.Stop), new(WalkAction.Stop), new(WalkAction.Pause, 60), new(WalkAction.Down, 1)],
            abduction.Then.OfType<WalkAlong>().First().Moves.Take(5));
    }

    [Fact]
    public void OpeningShowsWhoIsAlreadyThere()
    {
        var start = fixture.Prologue.StartingUnits;

        Assert.Equal(new RememberForever(0), Events.Opening[0]);
        Assert.All(Events.Opening[1..], step => Assert.IsAssignableFrom<StageStep>(step));
        // Sigurd comes out of the castle.
        Assert.Contains(new ShowUnit(0, new ArrivalWalk(60, 12, 4, 2)), Events.Opening);
        Assert.Equal(
            [new ShowOtherUnits(), new PlaySound(224), new Pause(35), new WaitForScene()], Events.Opening[^4..]);
        // The first one of the group is the fourth of the chapter, because three are not in it.
        Assert.Equal(new ShowUnit(26, new ArrivalWalk(25, 22, 4, 4)), Events.Opening.OfType<ShowUnit>().First());
        Assert.Equal(37, start.Length);
    }

    /// <summary>Otherwise they would cross walls and water, because then they go straight.</summary>
    [Fact]
    public void WhoWalksInFindsAWay()
    {
        var battle = fixture.PrologueStart;
        var opening = Events.Opening.OfType<ShowUnit>().Where(show => show.Walk is not null)
            .Select(show => (battle.Unit(show.Unit).Class, Walk: show.Walk!, To: battle.Unit(show.Unit).Position)).ToArray();
        Assert.Equal(22, opening.Length);
        foreach (var (unitClass, walk, to) in opening)
        {
            var from = new Tile(walk.FromX, walk.FromY);
            var route = SceneRoute.Between(battle.Map, fixture.Terrain, unitClass.MovementType, from, to);
            Assert.All(route.SkipLast(1), tile => Assert.NotNull(
                fixture.Terrain.MoveCostOf(battle.Map.TerrainAt(tile), unitClass.MovementType)));
            Assert.Equal(to, route.Append(from).ElementAt(Math.Max(0, route.Length - 1)));
        }
    }

    [Fact]
    public void OnlyTwoCouplesAreDestined() => Assert.Equal(
        [(Sigurd, 16), (Quan, Ethlyn), (16, Sigurd), (Ethlyn, Quan)],
        fixture.Data.Characters.Where(character => character.DestinedLoverId is not null)
            .Select(character => (character.Id, character.DestinedLoverId!.Value)));

    [Fact]
    public void ReadsTheSameAfterSavingIt()
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.json");
        try
        {
            Events.Save(path);
            var text = File.ReadAllText(path);
            ChapterEvents.Load(path, fixture.Prologue).Save(path);

            Assert.Equal(text, File.ReadAllText(path));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
