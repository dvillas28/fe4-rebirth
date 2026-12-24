namespace Fe4.Core.Tests;

/// <summary>Gives the numbers it is told, and fails if a rule asks for more.</summary>
internal sealed class FixedNumbers(params int[] numbers) : IRandomNumbers
{
    private readonly Queue<int> _numbers = new(numbers);

    /// <summary>How many nobody has asked for.</summary>
    public int Left => _numbers.Count;

    public int Next() => _numbers.Dequeue();
}
