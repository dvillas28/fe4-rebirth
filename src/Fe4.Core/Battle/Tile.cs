namespace Fe4.Core.Battle;

/// <summary>A position on the map, counted from its top left corner.</summary>
public readonly record struct Tile(int X, int Y)
{
    /// <summary>Returns how many tiles away another is, without going diagonally.</summary>
    public int DistanceTo(Tile other) => Math.Abs(X - other.X) + Math.Abs(Y - other.Y);
}
