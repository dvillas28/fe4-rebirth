using Xunit;

namespace Fe4.Core.Tests;

public class RandomNumbersTests
{
    /// <summary>
    /// The first 500 rolls after turning on the original, read from an emulator. The table is mixed 9 times.
    /// </summary>
    private static readonly int[] _original =
    [
        16, 14, 32, 14, 82, 40, 69, 97, 49, 89, 16, 84, 93, 35, 72, 40, 88, 81, 36, 43, 51, 79, 65, 18, 60,
        85, 54, 20, 48, 52, 52, 54, 79, 25, 94, 24, 39, 73, 31, 84, 49, 95, 74, 80, 74, 60, 12, 13, 17, 73,
        92, 12, 6, 83, 10, 61, 34, 6, 19, 57, 0, 95, 65, 64, 39, 20, 9, 12, 60, 11, 27, 74, 63, 62, 50,
        38, 72, 81, 7, 98, 50, 47, 0, 90, 51, 56, 88, 14, 85, 73, 14, 26, 12, 19, 56, 74, 31, 11, 29, 35,
        87, 30, 5, 18, 22, 44, 11, 15, 31, 53, 72, 19, 20, 45, 42, 73, 82, 45, 7, 64, 88, 97, 82, 24, 23,
        96, 68, 44, 39, 5, 26, 56, 49, 53, 25, 30, 26, 54, 47, 77, 73, 42, 6, 20, 84, 16, 43, 87, 95, 59,
        5, 86, 71, 23, 8, 30, 80, 51, 92, 91, 17, 56, 67, 53, 79, 29, 12, 99, 60, 25, 29, 94, 49, 47, 58,
        1, 25, 58, 15, 92, 15, 16, 51, 47, 87, 69, 88, 95, 73, 95, 17, 26, 93, 21, 47, 78, 92, 58, 61, 82,
        90, 84, 71, 2, 43, 88, 34, 23, 35, 38, 41, 84, 77, 96, 73, 90, 62, 45, 5, 0, 36, 53, 37, 77, 34,
        44, 22, 46, 3, 69, 66, 1, 22, 76, 50, 30, 38, 54, 73, 96, 6, 42, 89, 72, 58, 63, 88, 15, 86, 2,
        55, 45, 54, 91, 15, 88, 61, 94, 51, 12, 49, 79, 49, 38, 31, 98, 94, 4, 37, 9, 1, 46, 58, 2, 44,
        90, 98, 45, 61, 45, 82, 27, 94, 90, 19, 86, 51, 83, 44, 51, 35, 33, 16, 63, 94, 59, 83, 86, 27, 67,
        64, 42, 53, 40, 19, 27, 50, 63, 71, 28, 36, 77, 49, 99, 76, 15, 62, 85, 43, 71, 14, 7, 76, 69, 44,
        58, 92, 17, 82, 16, 39, 34, 73, 32, 8, 4, 77, 94, 13, 3, 23, 65, 39, 72, 36, 27, 56, 46, 18, 35,
        66, 65, 3, 10, 27, 29, 68, 20, 31, 14, 49, 55, 49, 67, 4, 70, 37, 76, 62, 48, 58, 15, 66, 7, 4,
        48, 3, 65, 41, 14, 89, 71, 85, 67, 66, 83, 84, 5, 27, 37, 66, 0, 31, 64, 44, 7, 98, 31, 67, 87,
        23, 90, 4, 3, 45, 94, 79, 35, 43, 43, 44, 62, 92, 93, 47, 48, 23, 84, 22, 96, 71, 5, 8, 74, 24,
        67, 10, 62, 61, 9, 68, 67, 21, 97, 69, 26, 78, 91, 19, 17, 59, 99, 82, 30, 65, 60, 91, 56, 39, 76,
        96, 35, 69, 57, 18, 55, 68, 6, 33, 18, 15, 87, 15, 25, 83, 44, 79, 61, 27, 86, 56, 66, 44, 45, 99,
        35, 35, 50, 55, 68, 98, 3, 28, 42, 93, 80, 51, 95, 13, 24, 46, 16, 63, 32, 60, 92, 54, 36, 30, 29,
    ];

    [Fact]
    public void GivesTheSameSequenceAsTheOriginal()
    {
        var numbers = RandomNumbers.AtPowerOn();

        Assert.Equal(_original, Take(numbers, _original.Length));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(20)]
    [InlineData(54)]
    [InlineData(55)]
    [InlineData(200)]
    public void ContinuesTheSequenceFromASavedState(int rollsBefore)
    {
        var numbers = RandomNumbers.AtPowerOn();
        Take(numbers, rollsBefore);

        var saved = numbers.State;
        Take(numbers, 150); // Neither these rolls nor those of another copy change what was saved.
        Take(new RandomNumbers(saved), 150);
        var restored = new RandomNumbers(new RandomState([.. saved.Table], saved.Position));

        Assert.Equal(_original.Skip(rollsBefore).Take(150), Take(restored, 150));
    }

    [Theory]
    [InlineData(1, 99, 0)]
    [InlineData(6, 16, 0)]
    [InlineData(6, 17, 1)]
    [InlineData(6, 99, 5)]
    [InlineData(255, 99, 252)]
    public void ALimitScalesOneRollAndRoundsDown(int limit, int roll, int expected)
    {
        IRandomNumbers numbers = Rolling(roll);

        Assert.Equal(expected, numbers.Below(limit));
        Assert.Equal(1, ((RandomNumbers)numbers).State.Position);
    }

    [Fact]
    public void ALimitOfZeroUsesNoRoll()
    {
        IRandomNumbers numbers = Rolling(50);

        Assert.Equal(0, numbers.Below(0));
        Assert.Equal(50, numbers.Next());
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(256)]
    public void RejectsALimitTheOriginalCannotUse(int limit)
    {
        IRandomNumbers numbers = Rolling(50);

        Assert.Throws<ArgumentOutOfRangeException>(() => numbers.Below(limit));
    }

    [Theory]
    [InlineData(54, 0, 0)]
    [InlineData(56, 0, 0)]
    [InlineData(55, -1, 0)]
    [InlineData(55, 100, 0)]
    [InlineData(55, 0, -1)]
    [InlineData(55, 0, 55)]
    public void RejectsAnInvalidState(int size, int number, int position)
    {
        Assert.ThrowsAny<ArgumentException>(() => new RandomState([.. Enumerable.Repeat(number, size)], position));
    }

    /// <summary>Numbers whose next roll is known. The original gives one less than its table says.</summary>
    private static RandomNumbers Rolling(int roll) =>
        new(new RandomState([.. Enumerable.Repeat((roll + 1) % 100, RandomState.TableSize)], 0));

    private static int[] Take(RandomNumbers numbers, int count) =>
        [.. Enumerable.Range(0, count).Select(_ => numbers.Next())];
}
