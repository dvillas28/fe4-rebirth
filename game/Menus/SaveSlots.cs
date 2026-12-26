using System.Security.Cryptography;
using Fe4.Core.Saves;

namespace Fe4.Game.Menus;

/// <summary>One of the places for a saved game.</summary>
/// <param name="Number">From 1.</param>
/// <param name="Game">What it has, or null if it is empty or cannot be read.</param>
/// <param name="SavedAt">When it was saved, in universal time, which never goes back. Null if it is empty.</param>
/// <param name="Problem">Why it cannot be read, or null if it can or if it is empty.</param>
/// <param name="Fingerprint">Of what the file has, to know if it is still the same. Null if there is none or it cannot be opened.</param>
public sealed record SaveSlot(int Number, SavedGame? Game = null, DateTime? SavedAt = null, string? Problem = null, string? Fingerprint = null)
{
    public bool IsEmpty => Game is null && Problem is null;
}

/// <summary>The saved games of a folder. As in the original, there are four.</summary>
public sealed class SaveSlots(string folder)
{
    public const int Count = 4;

    // Saving takes much less than what all of them wait.
    private const int Attempts = 25;

    /// <summary>Reads them all. A file that is not usable leaves its problem in its slot.</summary>
    public IReadOnlyList<SaveSlot> Read() => [.. Enumerable.Range(1, Count).Select(Read)];

    /// <summary>
    /// Saves in a slot, unless something else has written or deleted it since it was read, and returns whether it did. Two
    /// windows of the game cannot do it at once. Throws an <see cref="IOException"/> or <see cref="UnauthorizedAccessException"/> if it cannot be written, and then the
    /// game that was there stays.
    /// </summary>
    public bool TryWrite(SaveSlot seen, SavedGame game) =>
        TryChange(seen, "replaced. Use another slot", file => SaveFile.Write(file, game));

    /// <summary>
    /// Deletes what a slot has, even if it is damaged, with the same care as <see cref="TryWrite"/>: not if something else has
    /// written or deleted it since it was read. Returns whether it did. Throws an <see cref="IOException"/> or
    /// <see cref="UnauthorizedAccessException"/> if it cannot be deleted, and then it stays.
    /// </summary>
    public bool TryDelete(SaveSlot seen) =>
        TryChange(seen, "deleted. Check its file in the folder of the saved games", File.Delete);

    /// <param name="refusal">What was not done if nobody can know what it has, and how to go on.</param>
    private bool TryChange(SaveSlot seen, string refusal, Action<string> change)
    {
        Directory.CreateDirectory(folder);
        using var turn = WaitForTurn();
        var now = Read(seen.Number);
        // The date is not enough: some disks only keep it to two seconds.
        if ((now.IsEmpty, now.Fingerprint) != (seen.IsEmpty, seen.Fingerprint))
        {
            return false;
        }

        if (now is { IsEmpty: false, Fingerprint: null })
        {
            throw new IOException($"Slot {seen.Number} cannot be opened to know what it has, so it was not {refusal}.");
        }

        change(FileOf(seen.Number));
        return true;
    }

    /// <summary>Returns the last one saved among those that can be read, or null if there is none.</summary>
    public static SaveSlot? LatestOf(IEnumerable<SaveSlot> slots) =>
        slots.Where(slot => slot.Game is not null).MaxBy(slot => slot.SavedAt);

    /// <summary>Nobody else can save or delete until it is disposed. The file stays: deleting it would let two have a turn.</summary>
    private FileStream WaitForTurn()
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return new FileStream(Path.Combine(folder, "saving.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException) when (attempt < Attempts)
            {
                Thread.Sleep(20);
            }
        }
    }

    private string FileOf(int number) => Path.Combine(folder, $"slot-{number}.json");

    private SaveSlot Read(int number)
    {
        var file = FileOf(number);
        DateTime? savedAt = null;
        string? fingerprint = null;
        try
        {
            if (!Path.Exists(file))
            {
                return new SaveSlot(number);
            }

            savedAt = File.GetLastWriteTimeUtc(file);
            // Both from the same bytes, because another game can be saved at any moment.
            var bytes = File.ReadAllBytes(file);
            fingerprint = Convert.ToHexString(SHA256.HashData(bytes));
            return new SaveSlot(number, SaveFile.Parse(bytes, file), savedAt, Fingerprint: fingerprint);
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            // The player knows the slots, and not where their files are.
            return new SaveSlot(number, null, savedAt, error.Message.Replace(file, $"Slot {number}", StringComparison.Ordinal), fingerprint);
        }
    }
}
