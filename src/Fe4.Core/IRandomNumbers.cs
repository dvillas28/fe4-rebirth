namespace Fe4.Core;

/// <summary>Where the rules get their luck from.</summary>
public interface IRandomNumbers
{
    /// <summary>Returns the next number, from 0 to 99.</summary>
    int Next();

    /// <summary>
    /// Returns a number from 0 to less than a limit, as the original does it: with one roll, rounding down.
    /// A limit of 0 gives 0 and uses no roll. The original has no limits above 255.
    /// </summary>
    int Below(int limit)
    {
        if (limit is < 0 or > 255)
        {
            throw new ArgumentOutOfRangeException(nameof(limit), limit, "The limit must be from 0 to 255.");
        }

        return limit == 0 ? 0 : Next() * limit / 100;
    }
}
