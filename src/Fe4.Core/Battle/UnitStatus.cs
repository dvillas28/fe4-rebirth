namespace Fe4.Core.Battle;

/// <summary>A lasting condition. A unit has one at a time.</summary>
public enum UnitStatus
{
    Healthy = 0,

    /// <summary>Recovers all its HP when it ends.</summary>
    Cured = 1,

    /// <summary>Earns gold when it ends.</summary>
    Freelancer = 2,

    Captive = 3,
    Silence = 4,
    Sleep = 5,
    Berserk = 6,
}
