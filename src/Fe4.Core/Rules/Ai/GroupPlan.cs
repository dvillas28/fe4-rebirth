using System.Collections.Immutable;
using Fe4.Core.Battle;

namespace Fe4.Core.Rules.Ai;

/// <summary>What a group is after in a phase.</summary>
internal enum Objective
{
    None,
    TakeCastle,
    RaidVillages,
    AttackFoes,

    /// <summary>Nobody can fight, so nobody goes anywhere.</summary>
    Hold,

    /// <summary>Attack only from where each one is.</summary>
    Stand,
    Talk,
}

/// <summary>How the units of a group choose whom to attack, with the numbers of the original.</summary>
internal static class AttackMode
{
    /// <summary>Goes on without looking for a fight. If there is anyone near, it becomes <see cref="Normal"/>.</summary>
    public const int Advance = 1;
    public const int Normal = 2;

    /// <summary>The original only fights here if it is safe. The prologue never gets to choose a target with it.</summary>
    public const int Hold = 4;
    public const int Stand = 5;

    /// <summary>Like <see cref="Normal"/>, but it leaves castles alone.</summary>
    public const int AvoidCastles = 7;
}

/// <summary>An enemy as it was when the phase began.</summary>
/// <param name="Terrain">The number of the one it was on.</param>
internal sealed record Target(AiFighter Fighter, int Terrain)
{
    public int Id => Fighter.Unit.Id;

    public Tile Position => Fighter.Unit.Position;
}

/// <summary>A unit of the group whose turn it is.</summary>
internal sealed class Member(int id, AiFighter fighter, int reach)
{
    public int Id { get; } = id;

    /// <summary>With the weapon the original last looked at, which is not always the one it has equipped.</summary>
    public AiFighter Fighter { get; set; } = fighter;

    /// <summary>How far it could attack in the best terrain.</summary>
    public int Reach { get; } = reach;

    public Tile Destination { get; set; }
}

/// <summary>A group while it takes its turn.</summary>
internal sealed class Group(int number, ImmutableArray<Member> members)
{
    public int Number { get; } = number;

    public ImmutableArray<Member> Members { get; } = members;

    public int? LeaderId { get; init; }

    /// <summary>The higher it is, the less luck decides whom its units attack.</summary>
    public int Leadership { get; init; }

    public bool LostLeader { get; init; }

    /// <summary>Where its leader, or else its first unit, was when it began. From a castle, it is the gate.</summary>
    public Tile Center { get; init; }

    public bool IsCenterGuarding { get; init; }

    public bool IsFoeNear { get; set; }

    public Objective Objective { get; set; }

    public int Mode { get; set; } = AttackMode.Advance;

    /// <summary>The tiles it could go to.</summary>
    public HashSet<Tile> Goals { get; } = [];

    /// <summary>The nearest of those, or where the group is if there are none.</summary>
    public Tile Goal { get; set; }

    /// <summary>To whom <see cref="Objective.Talk"/> refers.</summary>
    public int? TalkTargetId { get; set; }

    /// <summary>The place in <see cref="Members"/> of the one whose turn it is.</summary>
    public int Current { get; set; }

    /// <summary>Whether the first turn is for someone out of order. The rest go from the beginning after it.</summary>
    public bool StartsOutOfOrder { get; set; }
}
