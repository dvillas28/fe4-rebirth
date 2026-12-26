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
        Save(3, GameAt(turn: 7));

        var slots = Slots.Read();

        Assert.Equal(7, slots[2].Game!.Turn);
        Assert.NotNull(slots[2].SavedAt);
        Assert.Equal([1, 2, 4], slots.Where(slot => slot.IsEmpty).Select(slot => slot.Number));
    }

    [Fact]
    public void TheLatestIsTheLastSavedAndNotTheOneWithMoreTurns()
    {
        Save(1, GameAt(turn: 9));
        Save(4, GameAt(turn: 2));
        File.SetLastWriteTime(FileOf(1), new DateTime(2026, 12, 25, 10, 0, 0));
        File.SetLastWriteTime(FileOf(4), new DateTime(2026, 12, 26, 10, 0, 0));

        Assert.Equal(4, SaveSlots.LatestOf(Slots.Read())!.Number);
    }

    /// <summary>When the clocks go back, a later game can have an earlier local time.</summary>
    [Fact]
    public void TheDateIsInUniversalTime()
    {
        var date = new DateTime(2026, 4, 5, 3, 5, 0, DateTimeKind.Utc);
        Save(1, GameAt(turn: 1));
        File.SetLastWriteTimeUtc(FileOf(1), date);

        var savedAt = Slots.Read()[0].SavedAt!.Value;

        Assert.Equal((date, DateTimeKind.Utc), (savedAt, savedAt.Kind));
    }

    [Fact]
    public void ASlotThatSomethingElseWroteOrDeletedIsNotReplaced()
    {
        var empty = Slots.Read()[0];
        Assert.True(Slots.TryWrite(empty, GameAt(turn: 1)));
        Assert.False(Slots.TryWrite(empty, GameAt(turn: 2)));
        var used = Slots.Read()[0];
        Assert.Equal(1, used.Game!.Turn);

        File.Delete(FileOf(1));
        Assert.False(Slots.TryWrite(used, GameAt(turn: 2)));
        Assert.True(Slots.Read()[0].IsEmpty);
    }

    [Fact]
    public void AnotherGameWithTheSameDateIsNotReplaced()
    {
        var date = new DateTime(2026, 12, 26, 10, 0, 0, DateTimeKind.Utc);
        Save(1, GameAt(turn: 7));
        File.SetLastWriteTimeUtc(FileOf(1), date);
        var seen = Slots.Read()[0];
        Save(1, GameAt(turn: 8));
        File.SetLastWriteTimeUtc(FileOf(1), date);

        Assert.Equal(seen.SavedAt, Slots.Read()[0].SavedAt);
        Assert.False(Slots.TryWrite(seen, GameAt(turn: 9)));
        Assert.Equal(8, Slots.Read()[0].Game!.Turn);
    }

    [Fact]
    public void AFileThatCannotBeReadIsNotReplaced()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows has no permissions of this kind.");
            return;
        }

        Save(1, GameAt(turn: 7));
        File.SetUnixFileMode(FileOf(1), UnixFileMode.None);
        var seen = Slots.Read()[0];

        Assert.NotNull(seen.Problem);
        Assert.Throws<IOException>(() => Slots.TryWrite(seen, GameAt(turn: 9)));
        File.SetUnixFileMode(FileOf(1), UnixFileMode.UserRead);
        Assert.Equal(7, Slots.Read()[0].Game!.Turn);
    }

    [Fact]
    public void AGameIsDeletedAndTheRestStay()
    {
        Save(1, GameAt(turn: 1));
        Save(2, GameAt(turn: 2));

        Assert.True(Slots.TryDelete(Slots.Read()[1]));

        Assert.False(File.Exists(FileOf(2)));
        Assert.Equal([1], Slots.Read().Where(slot => !slot.IsEmpty).Select(slot => slot.Number));
        Save(2, GameAt(turn: 3));
        Assert.Equal(3, Slots.Read()[1].Game!.Turn);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("")]
    public void ADamagedGameCanBeDeleted(string content)
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(FileOf(1), content);
        var damaged = Slots.Read()[0];
        Assert.NotNull(damaged.Problem);

        Assert.True(Slots.TryDelete(damaged));
        Assert.True(Slots.Read()[0].IsEmpty);
    }

    [Fact]
    public void ASlotThatSomethingElseWroteOrDeletedIsNotDeleted()
    {
        var date = new DateTime(2026, 12, 26, 10, 0, 0, DateTimeKind.Utc);
        Save(1, GameAt(turn: 7));
        File.SetLastWriteTimeUtc(FileOf(1), date);
        var seen = Slots.Read()[0];
        Save(1, GameAt(turn: 8));
        File.SetLastWriteTimeUtc(FileOf(1), date);

        Assert.False(Slots.TryDelete(seen));
        Assert.Equal(8, Slots.Read()[0].Game!.Turn);

        var last = Slots.Read()[0];
        File.Delete(FileOf(1));
        Assert.False(Slots.TryDelete(last));
        // Whoever goes on with a deleted game does not bring it back without knowing.
        Assert.False(Slots.TryWrite(last, GameAt(turn: 9)));
        Assert.True(Slots.Read()[0].IsEmpty);
    }

    /// <summary>What it has now may not be what was shown.</summary>
    [Fact]
    public void WhatCannotBeOpenedIsNotDeleted()
    {
        Directory.CreateDirectory(FileOf(1));

        var error = Assert.Throws<IOException>(() => Slots.TryDelete(Slots.Read()[0]));

        Assert.Contains("was not deleted", error.Message);
        Assert.True(Directory.Exists(FileOf(1)));
    }

    /// <summary>One window saves over a game while another deletes it: only one can, and what is left is what it did.</summary>
    [Fact]
    public async Task ADeletionAndASaveAtOnceDoNotMix()
    {
        for (var round = 1; round <= 40; round++)
        {
            Save(1, GameAt(turn: 1));
            var seen = Slots.Read()[0];
            using var start = new Barrier(2);
            var deletion = InItsThread(() => Slots.TryDelete(seen));
            var writing = InItsThread(() => Slots.TryWrite(seen, GameAt(turn: 2)));
            var results = await Task.WhenAll(deletion, writing);

            Assert.Single(results, true);
            Assert.Equal(results[0] ? null : 2, Slots.Read()[0].Game?.Turn);
            File.Delete(FileOf(1));

            Task<bool> InItsThread(Func<bool> change) => Task.Factory.StartNew(
                () =>
                {
                    start.SignalAndWait();
                    return change();
                },
                TestContext.Current.CancellationToken,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default);
        }
    }

    /// <summary>While others save, what is shown and what is compared are of the same game.</summary>
    [Fact]
    public async Task TheFingerprintIsOfTheGameThatIsShown()
    {
        var prints = new Dictionary<int, string>();
        foreach (var turn in new[] { 7, 8 })
        {
            Save(1, GameAt(turn));
            prints[turn] = Slots.Read()[0].Fingerprint!;
        }

        var writer = Task.Run(
            () =>
            {
                for (var i = 0; i < 200; i++)
                {
                    SaveFile.Write(FileOf(1), GameAt(7 + (i % 2)));
                }
            },
            TestContext.Current.CancellationToken);
        do
        {
            // On Windows it may not open while it is being replaced.
            if (Slots.Read()[0] is { Game: { } game } slot)
            {
                Assert.Equal(prints[game.Turn], slot.Fingerprint);
            }
        }
        while (!writer.IsCompleted);
        await writer;
    }

    [Fact]
    public async Task OnlyOneOfThoseWhoSaveAtOnceInTheSameSlotDoes()
    {
        const int Writers = 4;
        for (var round = 1; round <= 20; round++)
        {
            var seen = Slots.Read()[0];
            using var start = new Barrier(Writers);
            var results = await Task.WhenAll(Enumerable.Range(0, Writers).Select(writer => Task.Factory.StartNew(
                () =>
                {
                    start.SignalAndWait();
                    return Slots.TryWrite(seen, GameAt(turn: 10 + writer));
                },
                TestContext.Current.CancellationToken,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default)));

            Assert.Single(results, true);
            Assert.Equal(10 + Array.IndexOf(results, true), Slots.Read()[0].Game!.Turn);
            File.Delete(FileOf(1));
        }
    }

    [Fact]
    public void ADamagedGameSaysSoInItsSlotAndTheRestCanBeRead()
    {
        Save(1, GameAt(turn: 3));
        Save(2, GameAt(turn: 4));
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

        var slot = Slots.Read()[0];

        Assert.NotNull(slot.Problem);
        Assert.Contains("was not replaced", Assert.Throws<IOException>(() => Slots.TryWrite(slot, GameAt(turn: 1))).Message);
        Assert.True(Directory.Exists(FileOf(1)));
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private void Save(int number, SavedGame game) => Assert.True(Slots.TryWrite(Slots.Read()[number - 1], game));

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
