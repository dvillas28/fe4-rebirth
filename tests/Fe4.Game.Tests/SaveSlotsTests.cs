using Fe4.Core.Rules.Ai;
using Fe4.Core.Saves;
using Fe4.Game.Menus;

namespace Fe4.Game.Tests;

public sealed class SaveSlotsTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"fe4-slots-{Guid.NewGuid():N}");

    private SaveSlots Slots => new(_folder);

    [Fact]
    public void AFolderThatDoesNotExistHasFourEmptySlots()
    {
        var slots = Slots.Read();

        Assert.Equal([1, 2, 3, 4], slots.Select(slot => slot.Number));
        Assert.All(slots, slot => Assert.True(slot.IsEmpty));
        Assert.Null(SaveSlots.LatestOf(slots));
    }

    [Fact]
    public void AGameIsReadFromTheSlotWhereItWasSaved()
    {
        Slots.Write(3, GameAt(turn: 7));

        var slots = Slots.Read();

        Assert.Equal(7, slots[2].Game!.Turn);
        Assert.NotNull(slots[2].SavedAt);
        Assert.Equal([1, 2, 4], slots.Where(slot => slot.IsEmpty).Select(slot => slot.Number));
    }

    [Fact]
    public void TheLatestIsTheLastSavedAndNotTheOneWithMoreTurns()
    {
        Slots.Write(1, GameAt(turn: 9));
        Slots.Write(4, GameAt(turn: 2));
        File.SetLastWriteTime(FileOf(1), new DateTime(2026, 12, 25, 10, 0, 0));
        File.SetLastWriteTime(FileOf(4), new DateTime(2026, 12, 26, 10, 0, 0));

        Assert.Equal(4, SaveSlots.LatestOf(Slots.Read())!.Number);
    }

    /// <summary>When the clocks go back, a later game can have an earlier local time.</summary>
    [Fact]
    public void TheDateIsInUniversalTime()
    {
        var date = new DateTime(2026, 4, 5, 3, 5, 0, DateTimeKind.Utc);
        Slots.Write(1, GameAt(turn: 1));
        File.SetLastWriteTimeUtc(FileOf(1), date);

        var savedAt = Slots.Read()[0].SavedAt!.Value;

        Assert.Equal((date, DateTimeKind.Utc), (savedAt, savedAt.Kind));
    }

    [Fact]
    public void ASlotHasChangedIfSomethingElseWritesOrDeletesIt()
    {
        var empty = Slots.Read()[0];
        Assert.False(Slots.HasChanged(empty));

        Slots.Write(1, GameAt(turn: 1));
        Assert.True(Slots.HasChanged(empty));
        var used = Slots.Read()[0];
        Assert.False(Slots.HasChanged(used));

        File.Delete(FileOf(1));
        Assert.True(Slots.HasChanged(used));
    }

    [Fact]
    public void ADamagedGameSaysSoInItsSlotAndTheRestCanBeRead()
    {
        Slots.Write(1, GameAt(turn: 3));
        Slots.Write(2, GameAt(turn: 4));
        File.WriteAllText(FileOf(2), "{");
        File.SetLastWriteTime(FileOf(2), DateTime.Now.AddDays(1));

        var slots = Slots.Read();

        Assert.False(slots[1].IsEmpty);
        Assert.Null(slots[1].Game);
        Assert.StartsWith("Slot 2 is damaged", slots[1].Problem);
        Assert.DoesNotContain(_folder, slots[1].Problem);
        Assert.Equal(1, SaveSlots.LatestOf(slots)!.Number);
    }

    [Fact]
    public void AFolderInPlaceOfTheFileIsAProblemAndNotAnEmptySlot()
    {
        Directory.CreateDirectory(FileOf(1));

        Assert.NotNull(Slots.Read()[0].Problem);
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private string FileOf(int number) => Path.Combine(_folder, $"slot-{number}.json");

    private static SavedGame GameAt(int turn) => new()
    {
        Chapter = "prologue",
        Turn = turn,
        LuckTable = new int[55],
        LuckPosition = 0,
        Ai = new AiMemory([], 0),
        OpenAreas = 0,
        NextUnitId = 0,
        ReplacedTiles = [],
        CastleOwners = [],
        GoldLeft = [],
        DestroyedLocations = [],
        ClosedVillages = [],
        TakenDrops = [],
        PastEvents = [],
        LastingEvents = [],
        LeaderlessGroups = [],
        SecondhandStock = [],
        Units = [],
    };
}
