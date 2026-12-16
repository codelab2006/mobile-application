using Godot;

namespace GameApplication;

// 记录动作开始时的目标，后续转身和鼠标移动不会改写本次使用。
public readonly struct ItemUseContext(Player user, Vector2 target, Vector2I cell)
{
    public Player User { get; } = user;
    public Vector2 Target { get; } = target;
    public Vector2I Cell { get; } = cell;
}
