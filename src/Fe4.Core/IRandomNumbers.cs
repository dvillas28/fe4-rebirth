namespace Fe4.Core;

/// <summary>Where the rules get their luck from.</summary>
public interface IRandomNumbers
{
    /// <summary>Returns the next number, from 0 to 99.</summary>
    int Next();

    /// <summary>Returns a number from 0 to less than a limit, as the original does it: with one roll, rounding down.</summary>
    int Below(int limit) => Next() * limit / 100;
}
