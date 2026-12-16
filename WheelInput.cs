using Godot;

namespace GameApplication;

public static class WheelInput
{
    // 向上为正。部分鼠标只报告方向，不提供滚动幅度。
    public static float Steps(InputEventMouseButton button)
    {
        float amount = float.IsFinite(button.Factor) && button.Factor > 0 ? button.Factor : 1f;
        return button.ButtonIndex switch
        {
            MouseButton.WheelUp => amount,
            MouseButton.WheelDown => -amount,
            _ => 0
        };
    }
}
