using System.Text.Json.Serialization;

namespace Fe4.Core.Data;

/// <summary>
/// Something in a battle that the events of a chapter can wait for. In a <see cref="EventRule"/>, what is null can be
/// anything. When it happens, everything has a value.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "what")]
[JsonDerivedType(typeof(CastleSeized), "castleSeized")]
[JsonDerivedType(typeof(HomeCastleEntered), "homeCastleEntered")]
[JsonDerivedType(typeof(CaptiveReturned), "captiveReturned")]
[JsonDerivedType(typeof(VillageVisited), "villageVisited")]
[JsonDerivedType(typeof(CharactersTalked), "charactersTalked")]
[JsonDerivedType(typeof(CharactersFought), "charactersFought")]
[JsonDerivedType(typeof(CharacterFell), "characterFell")]
[JsonDerivedType(typeof(CharacterLost), "characterLost")]
[JsonDerivedType(typeof(PhaseBegan), "phaseBegan")]
public abstract record Occurrence
{
    /// <summary>Whether something that happened is what this waits for.</summary>
    public abstract bool Covers(Occurrence happened);

    /// <summary>Who does it, by its number as a character. An event can give it something.</summary>
    public virtual int? Actor() => null;

    private protected static bool Fits(int? expected, int? actual) => expected is null || expected == actual;
}

/// <summary>An army took a castle and its unit has already ended its action.</summary>
/// <param name="Castle">The number of its location.</param>
public sealed record CastleSeized(int? Army, int? Castle) : Occurrence
{
    public override bool Covers(Occurrence happened) =>
        happened is CastleSeized other && Fits(Army, other.Army) && Fits(Castle, other.Castle);
}

/// <summary>A unit went into its army's own castle.</summary>
/// <param name="Castle">The number of its location.</param>
public sealed record HomeCastleEntered(int? CharacterId, int? Castle) : Occurrence
{
    public override int? Actor() => CharacterId;

    public override bool Covers(Occurrence happened) =>
        happened is HomeCastleEntered other && Fits(CharacterId, other.CharacterId) && Fits(Castle, other.Castle);
}

/// <summary>The player freed a prisoner, which is already in its army's castle. It comes before <see cref="CastleSeized"/>.</summary>
public sealed record CaptiveReturned(int? CharacterId) : Occurrence
{
    public override int? Actor() => CharacterId;

    public override bool Covers(Occurrence happened) =>
        happened is CaptiveReturned other && Fits(CharacterId, other.CharacterId);
}

/// <param name="Village">The number of its location.</param>
public sealed record VillageVisited(int? CharacterId, int? Village) : Occurrence
{
    public override int? Actor() => CharacterId;

    public override bool Covers(Occurrence happened) =>
        happened is VillageVisited other && Fits(CharacterId, other.CharacterId) && Fits(Village, other.Village);
}

/// <param name="CharacterId">Who starts it.</param>
public sealed record CharactersTalked(int? CharacterId, int? TargetId) : Occurrence
{
    public override int? Actor() => CharacterId;

    public override bool Covers(Occurrence happened) =>
        happened is CharactersTalked other && Fits(CharacterId, other.CharacterId) && Fits(TargetId, other.TargetId);
}

/// <summary>Two units are about to exchange strikes. It does not matter who attacks.</summary>
public sealed record CharactersFought(int? Army, int? CharacterId, int? OtherArmy, int? OtherCharacterId) : Occurrence
{
    public override int? Actor() => CharacterId;

    public override bool Covers(Occurrence happened) => happened is CharactersFought other
        && (Fits(other) || Fits(new(other.OtherArmy, other.OtherCharacterId, other.Army, other.CharacterId)));

    private bool Fits(CharactersFought other) => Fits(Army, other.Army)
        && Fits(CharacterId, other.CharacterId)
        && Fits(OtherArmy, other.OtherArmy)
        && Fits(OtherCharacterId, other.OtherCharacterId);
}

/// <summary>A strike left someone without HP. The fight is not over yet.</summary>
public sealed record CharacterFell(int? CharacterId, int? KillerId) : Occurrence
{
    public override int? Actor() => CharacterId;

    public override bool Covers(Occurrence happened) =>
        happened is CharacterFell other && Fits(CharacterId, other.CharacterId) && Fits(KillerId, other.KillerId);
}

/// <summary>Someone defeated is no longer on the map, whether it died or not.</summary>
public sealed record CharacterLost(int? CharacterId, int? Army) : Occurrence
{
    public override int? Actor() => CharacterId;

    public override bool Covers(Occurrence happened) =>
        happened is CharacterLost other && Fits(CharacterId, other.CharacterId) && Fits(Army, other.Army);
}

/// <summary>The phase of an army begins, whether or not it has units. Nobody has been healed yet.</summary>
public sealed record PhaseBegan(int? Turn, int? Army) : Occurrence
{
    public override bool Covers(Occurrence happened) =>
        happened is PhaseBegan other && Fits(Turn, other.Turn) && Fits(Army, other.Army);
}
