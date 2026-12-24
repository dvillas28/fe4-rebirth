using Fe4.Core.Data;

namespace Fe4.Core.Rules;

/// <summary>Works out how well a unit handles each type of weapon.</summary>
public static class WeaponRanks
{
    /// <summary>Returns the class's rank, raised by holy blood. <see cref="WeaponRank.Holy"/> is the original's star.</summary>
    public static WeaponRank Of(
        ClassData unitClass, IReadOnlyList<HolyBlood> blood, WeaponType type, HolyBloodData holyBlood)
    {
        var rank = unitClass.WeaponRanks[type];
        if (rank == WeaponRank.None)
        {
            // Blood does not teach a weapon that the class cannot use.
            return rank;
        }

        // The original goes from the last bloodline to the first and stops when a minor one reaches A,
        // even if a major one was still to come.
        foreach (var carried in blood.OrderByDescending(carried => carried.Bloodline))
        {
            if (holyBlood.Of(carried.Bloodline).WeaponType != type)
            {
                continue;
            }

            if (carried.IsMajor)
            {
                return WeaponRank.Holy;
            }

            if (rank is WeaponRank.A or WeaponRank.B)
            {
                return WeaponRank.A;
            }

            rank = WeaponRank.B;
        }

        return rank;
    }
}
