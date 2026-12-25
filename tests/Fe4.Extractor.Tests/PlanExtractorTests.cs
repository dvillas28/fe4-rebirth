using Fe4.Core.Data;

namespace Fe4.Extractor.Tests;

public sealed class PlanExtractorTests(ExtractedDataFixture fixture) : IClassFixture<ExtractedDataFixture>
{
    private const int Chalphy = 0;
    private const int Yngvi = 1;
    private const int Sigurd = 1;

    private PlanData Plans => fixture.ProloguePlans;

    [Fact]
    public void OnlyTheEnemiesAndTheNamelessArmyHavePlans() =>
        Assert.Equal([0, 8, 0, 1], Plans.Armies.Select(army => army.Count));

    [Fact]
    public void FirstGroupGoesFromCastleToCastle() => Assert.Equal(
        [new AttackCastle(Yngvi, Mode: 1), new AttackCastle(Chalphy, Mode: 1), new AttackFoes()],
        Plans.Armies[1][1]);

    [Fact]
    public void PlansCanWaitForATurnOrAnEvent()
    {
        var third = Plans.Armies[1][3];
        Assert.Equal(new AttackOrHold(), third[1]);
        var turn = Assert.IsType<IfTurnReached>(third[0]);
        Assert.Equal(5, turn.Turn);
        Assert.Equal([new AttackFoes()], turn.Then);

        var happened = Assert.IsType<IfEventHappened>(Assert.Single(Plans.Armies[1][7]));
        Assert.Equal(6, happened.Event);
        Assert.Equal([new AttackOrHold()], happened.Then);
    }

    [Fact]
    public void OtherPlansAreRead()
    {
        Assert.Equal([new DefendCastle(Yngvi, Mode: 5)], Plans.Armies[1][6]);
        Assert.Equal([new RaidVillages(), new AttackFoes()], Plans.Armies[1][8]);
        Assert.Equal([new SetMode(7), new TalkTo(Sigurd)], Plans.Armies[3][1]);
    }

    [Fact]
    public void VillagesHaveGoldAndCastlesDoNot() => Assert.All(
        fixture.Prologue.Locations,
        place => Assert.Equal(place.Kind == LocationKind.Village ? 5000 : 0, place.Gold));
}
