using System.Collections.Immutable;

namespace Fe4.Core;

/// <summary>Where <see cref="RandomNumbers"/> is in its sequence. A saved game keeps it.</summary>
public sealed class RandomState
{
    /// <summary>How many numbers the table has.</summary>
    public const int TableSize = 55;

    /// <param name="table">55 numbers from 0 to 99.</param>
    /// <param name="position">The entry the last roll used, from 0 to 54.</param>
    public RandomState(IReadOnlyList<int> table, int position)
    {
        if (table.Count != TableSize)
        {
            throw new ArgumentException($"The table has {table.Count} numbers, not {TableSize}.", nameof(table));
        }

        for (var i = 0; i < TableSize; i++)
        {
            if (table[i] is < 0 or > 99)
            {
                throw new ArgumentException($"Number {i} of the table is {table[i]}, not from 0 to 99.", nameof(table));
            }
        }

        if (position is < 0 or >= TableSize)
        {
            throw new ArgumentOutOfRangeException(
                nameof(position), position, $"The position must be from 0 to {TableSize - 1}.");
        }

        Table = [.. table];
        Position = position;
    }

    public ImmutableArray<int> Table { get; }

    /// <summary>The entry the last roll used. The next roll uses the one after it.</summary>
    public int Position { get; }
}
