using Godot;

namespace Fe4.Game;

internal static class AnyButton
{
    /// <summary>Whether a button of any device has just been pressed. The wheel, the sticks and the keys that only go with others are not buttons.</summary>
    internal static bool IsAnyButton(this InputEvent input) => input switch
    {
        InputEventKey key => key is { Pressed: true, Echo: false } && key.Keycode is not (Key.Shift or Key.Ctrl or Key.Alt or Key.Meta),
        InputEventMouseButton button => button.Pressed && button.ButtonIndex
            is not (MouseButton.WheelUp or MouseButton.WheelDown or MouseButton.WheelLeft or MouseButton.WheelRight),
        InputEventJoypadButton button => button.Pressed,
        _ => false,
    };
}
