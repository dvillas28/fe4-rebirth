using Godot;

namespace Fe4.Game;

/// <summary>What the player can play with.</summary>
public enum InputDevice
{
    Mouse,
    Keyboard,
    Gamepad,

    /// <summary>A finger. Godot also makes up a mouse for it, which is not one.</summary>
    Touch,
}

/// <summary>Knows with what the player did something last. It only listens, so nobody loses an input.</summary>
public partial class LastDevice : Node
{
    // In units of the window. A desk that shakes, or a hand that rests on the mouse, does not take it this far.
    private const float MouseDistance = 16;

    // The same for a stick, which never rests exactly in the middle. It is also from where one moves the cursor.
    private const float StickDistance = 0.5f;

    // Where the mouse was when the player last used something else, or null if it has not moved since.
    private Vector2? _mouseStart;

    public InputDevice Current { get; private set; } = InputDevice.Keyboard;

    // Before anybody else, because those who use an input keep it from the rest.
    public override void _EnterTree() => GetWindow().WindowInput += Read;

    public override void _ExitTree() => GetWindow().WindowInput -= Read;

    private void Read(InputEvent input)
    {
        if (DeviceOf(input) is not { } device)
        {
            return;
        }

        Current = device;
        _mouseStart = null;
    }

    private InputDevice? DeviceOf(InputEvent input)
    {
        switch (input)
        {
            case InputEventScreenTouch or InputEventScreenDrag:
            case InputEventMouse { Device: (int)InputEvent.DeviceIdEmulation }:
                return InputDevice.Touch;
            case InputEventMouseButton { Pressed: true }:
                return InputDevice.Mouse;
            // Some systems report the mouse when the window opens or moves.
            case InputEventMouseMotion motion when motion.Relative != Vector2.Zero && Current != InputDevice.Mouse:
                var place = motion.Position / GetViewport().GetFinalTransform().Scale;
                // From where this movement began, because one alone can be enough.
                _mouseStart ??= place - motion.Relative / GetViewport().GetFinalTransform().Scale;
                return place.DistanceTo(_mouseStart.Value) >= MouseDistance ? InputDevice.Mouse : null;
            // These also go with keys that are not for the game, as to change to another window.
            case InputEventKey { Pressed: true, Keycode: not (Key.Alt or Key.Meta or Key.Ctrl) }:
                return InputDevice.Keyboard;
            case InputEventJoypadButton { Pressed: true }:
            case InputEventJoypadMotion stick when Math.Abs(stick.AxisValue) >= StickDistance:
                return InputDevice.Gamepad;
            default:
                return null;
        }
    }
}
