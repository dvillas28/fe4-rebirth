using Fe4.Core.Saves;

namespace Fe4.Game.Menus;

/// <summary>One of the places for a saved game.</summary>
/// <param name="Number">From 1.</param>
/// <param name="Game">What it has, or null if it is empty or cannot be read.</param>
/// <param name="SavedAt">When it was saved, in universal time, which never goes back. Null if it is empty.</param>
/// <param name="Problem">Why it cannot be read, or null if it can or if it is empty.</param>
public sealed record SaveSlot(int Number, SavedGame? Game = null, DateTime? SavedAt = null, string? Problem = null)
{
    public bool IsEmpty => Game is null && Problem is null;
}

/// <summary>The saved games of a folder. As in the original, there are four.</summary>
public sealed class SaveSlots(string folder)
{
    public const int Count = 4;

    /// <summary>Reads them all. A file that is not usable leaves its problem in its slot.</summary>
    public IReadOnlyList<SaveSlot> Read() => [.. Enumerable.Range(1, Count).Select(Read)];

    /// <summary>
    /// Throws an <see cref="IOException"/> or <see cref="UnauthorizedAccessException"/> if it cannot be written, and then the
    /// game that was there stays.
    /// </summary>
    public void Write(int number, SavedGame game) => SaveFile.Write(FileOf(number), game);

    /// <summary>Whether something else has written or deleted a slot since it was read.</summary>
    public bool HasChanged(SaveSlot slot) => Read(slot.Number).SavedAt != slot.SavedAt;

    /// <summary>Returns the last one saved among those that can be read, or null if there is none.</summary>
    public static SaveSlot? LatestOf(IEnumerable<SaveSlot> slots) =>
        slots.Where(slot => slot.Game is not null).MaxBy(slot => slot.SavedAt);

    private string FileOf(int number) => Path.Combine(folder, $"slot-{number}.json");

    private SaveSlot Read(int number)
    {
        var file = FileOf(number);
        DateTime? savedAt = null;
        try
        {
            if (!Path.Exists(file))
            {
                return new SaveSlot(number);
            }

            savedAt = File.GetLastWriteTimeUtc(file);
            return new SaveSlot(number, SaveFile.Read(file), savedAt);
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            // The player knows the slots, and not where their files are.
            return new SaveSlot(number, null, savedAt, error.Message.Replace(file, $"Slot {number}", StringComparison.Ordinal));
        }
    }
}
