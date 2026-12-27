namespace Fe4.Core.Data;

/// <summary>A tile of the map that shows who has a castle. The map starts with the player's in every castle.</summary>
/// <param name="X">Of the tile.</param>
/// <param name="Y">Of the tile.</param>
/// <param name="Own">The number of the tile while the player has the castle.</param>
/// <param name="Enemy">The same, for an enemy of the player.</param>
/// <param name="Allied">The same, for an ally of the player.</param>
/// <param name="Neutral">The same, for an army that is neither.</param>
public sealed record CastleBanner(int X, int Y, int Own, int Enemy, int Allied, int Neutral)
{
    /// <summary>Returns the number of the tile for what the owner is to the player.</summary>
    public int Of(Allegiance owner) => owner switch
    {
        Allegiance.Own => Own,
        Allegiance.Enemy => Enemy,
        Allegiance.Allied => Allied,
        Allegiance.Neutral => Neutral,
        _ => throw new ArgumentOutOfRangeException(nameof(owner), owner, "There is no banner for it."),
    };
}
