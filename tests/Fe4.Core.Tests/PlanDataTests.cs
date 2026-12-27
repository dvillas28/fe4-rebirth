using Fe4.Core.Data;

namespace Fe4.Core.Tests;

public sealed class PlanDataTests : IDisposable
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

    private string FilePath => Path.Combine(_folder, "chapters", "test-plans.json");

    public static TheoryData<string, PlanData> InvalidPlans => new()
    {
        { "needs 2 armies, but has 1", new PlanData([new Dictionary<int, PlanStep[]>()]) },
        { "group 9, but they go from 1 to 8", With(9, new AttackFoes()) },
        { "in group 7 of army 1, which has no plan", new PlanData([Empty, new Dictionary<int, PlanStep[]> { [4] = [] }]) },
        { "location 5, which is not a castle", With(1, new AttackCastle(5, 1)) },
        { "location 1, which is not a castle", With(1, new DefendCastle(1, 1)) },
        { "location 1, which is not a castle", With(1, new IfTurnReached(2, [new IfEventHappened(3, [new AttackCastle(1, 1)])])) },
    };

    private static Dictionary<int, PlanStep[]> Empty => [];

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void SavedPlansLoadTheSame()
    {
        PlanStep[] steps =
        [
            new AttackCastle(0, 1), new DefendCastle(0, 5), new RaidVillages(), new AttackFoes(), new AttackOrHold(), new TalkTo(3),
            new SetMode(7), new IfTurnReached(5, [new AttackFoes()]), new IfEventHappened(6, [new AttackOrHold(), new SetMode(2)]),
        ];
        var known = typeof(PlanStep).Assembly.GetTypes().Where(type => type.IsSubclassOf(typeof(PlanStep)));
        Assert.Equal(known.ToHashSet(), steps.Select(step => step.GetType()).ToHashSet());
        var plans = With(1, steps);
        plans.Save(FilePath);

        var loaded = PlanData.Load(FilePath, Chapter);

        Assert.Equal(plans.Armies[1].Keys, loaded.Armies[1].Keys);
        Assert.Equal(Text(steps), Text(loaded.Armies[1][1]));

        // The steps that have others inside are only equal if they are the same object.
        static string Text(PlanStep[] steps) => string.Join("; ", steps.Select(step => step switch
        {
            IfTurnReached turn => $"{turn.Turn}: [{Text(turn.Then)}]",
            IfEventHappened happened => $"event {happened.Event}: [{Text(happened.Then)}]",
            _ => step.ToString(),
        }));
    }

    [Theory]
    [MemberData(nameof(InvalidPlans), DisableDiscoveryEnumeration = true)]
    public void InvalidPlansAreRejected(string problem, PlanData plans)
    {
        plans.Save(FilePath);

        var error = Assert.Throws<InvalidDataException>(() => PlanData.Load(FilePath, Chapter));

        Assert.Contains(problem, error.Message);
        Assert.Contains("Run the extractor again", error.Message);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("not json")]
    [InlineData("""{"armies": [{}, {"4": [{"step": "dance"}], "7": []}]}""")]
    [InlineData("""{"armies": [{}, {"4": [{"step": "attackCastle", "castle": 0}], "7": []}]}""")]
    [InlineData("""{"armies": [{}, {"4": [{"step": "ifTurnReached", "turn": 1}], "7": []}]}""")]
    public void FileThatIsNotOfPlansIsRejected(string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, text);

        Assert.Throws<InvalidDataException>(() => PlanData.Load(FilePath, Chapter));
    }

    /// <summary>Returns plans that only have something to check in one group.</summary>
    private static PlanData With(int group, params PlanStep[] steps) =>
        new([Empty, new Dictionary<int, PlanStep[]> { [4] = [], [7] = [], [group] = steps }]);

    [Theory]
    [InlineData("step")]
    [InlineData("then")]
    public void MissingFieldIsNamed(string field)
    {
        With(4, new IfTurnReached(1, [new AttackFoes()])).Save(FilePath);
        MissingField.Check(FilePath, json => json["armies"]![1]!["4"]![0], field,
            () => PlanData.Load(FilePath, Chapter));
    }
}
