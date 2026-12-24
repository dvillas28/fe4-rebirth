namespace Fe4.Core;

/// <summary>
/// The original's random numbers: a table of 55 that is read in order and mixed again when it runs out.
/// The same state always gives the same sequence.
/// </summary>
public sealed class RandomNumbers : IRandomNumbers
{
    private readonly int[] _table;
    private int _position;

    /// <summary>Continues the sequence from a state.</summary>
    public RandomNumbers(RandomState state)
    {
        _table = [.. state.Table];
        _position = state.Position;
    }

    private RandomNumbers(int[] table) => _table = table;

    /// <summary>A copy of the current state, which later rolls do not change.</summary>
    public RandomState State => new(_table, _position);

    /// <summary>
    /// Starts the sequence the original has whenever the console is turned on or reset. It is always the same one,
    /// and its first roll skips the table's first number.
    /// </summary>
    public static RandomNumbers AtPowerOn()
    {
        const int last = RandomState.TableSize - 1;
        var table = new int[RandomState.TableSize];

        // Each number is the difference of the two before it. Steps of 21 visit every other entry once.
        // The last entry keeps the original's seed, which is always 0.
        var (previous, current) = (table[last], 1);
        for (var i = 1; i <= last; i++)
        {
            table[(i * 21 - 1) % RandomState.TableSize] = current;
            (previous, current) = (current, Subtract(previous, current));
        }

        var numbers = new RandomNumbers(table);
        for (var i = 0; i < 3; i++)
        {
            numbers.Mix();
        }

        return numbers;
    }

    public int Next()
    {
        _position++;
        if (_position == _table.Length)
        {
            Mix();
            _position = 0;
        }

        return Subtract(_table[_position], 1);
    }

    /// <summary>Subtracts from each entry the one 31 places ahead, which for most has already been mixed.</summary>
    private void Mix()
    {
        for (var i = 0; i < _table.Length; i++)
        {
            _table[i] = Subtract(_table[i], _table[(i + 31) % _table.Length]);
        }
    }

    /// <summary>Subtracts two numbers from 0 to 99, going back to 99 below 0.</summary>
    private static int Subtract(int a, int b) => (a - b + 100) % 100;
}
