using Godot;

namespace GameApplication;

public static class WheelInput
{
    public static float Steps(InputEvent input, StringName positive, StringName negative, bool mapOpen = false)
    {
        float amount = input is InputEventMouseButton button ? Amount(button) : 1f;
        if (GameInput.IsPressed(input, positive, mapOpen))
            return amount;
        return GameInput.IsPressed(input, negative, mapOpen) ? -amount : 0;
    }

    private static float Amount(InputEventMouseButton button) =>
        float.IsFinite(button.Factor) && button.Factor > 0 ? button.Factor : 1f;
}
