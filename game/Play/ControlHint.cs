using Fe4.Game.Menus;

namespace Fe4.Game.Play;

/// <summary>Something that a button does now, for the <see cref="Map.ControlStrip"/>.</summary>
/// <param name="Row">Where the names of its buttons come from. A device whose short name is null does not show it.</param>
/// <param name="Text">What it does.</param>
/// <param name="IsAvailable">Whether it does it now. If not, it is not seen, but it keeps its place so that the others stay in theirs.</param>
/// <param name="Others">What else the same button does in the same screen. The place has room for all of it.</param>
public sealed record ControlHint(ControlRow Row, string Text, bool IsAvailable = true, params string[] Others)
{
    /// <summary>Whether only the buttons do it, and not the mouse.</summary>
    public bool IsNotForMouse { get; init; }

    /// <summary>Returns the name of the button, or null if the device has none.</summary>
    public string? ButtonOf(InputDevice device) => IsNotForMouse && device == InputDevice.Mouse ? null : Row.Short.For(device);

    // The others are always the same with each row and step.
    public bool Equals(ControlHint? other) => other is not null && Row == other.Row && Text == other.Text
        && IsAvailable == other.IsAvailable && IsNotForMouse == other.IsNotForMouse;

    public override int GetHashCode() => HashCode.Combine(Row, Text, IsAvailable, IsNotForMouse);
}

/// <summary>A screen that knows what its buttons do.</summary>
public interface IHinted
{
    /// <summary>
    /// What each button does now, in the order in which they are shown. One that is never available in this screen is not here. It is
    /// asked in every frame, so it has to be quick.
    /// </summary>
    IReadOnlyList<ControlHint> Hints { get; }
}
