using System;
using Godot;

namespace GameApplication;

// 每个游戏场景独立提供当前可接收输入的操作。独立背包只需提供实际列数。
public readonly struct InputScope(int? columns = null, Func<bool>? map = null,
    Func<bool>? inventory = null, Func<bool>? movement = null, Func<bool>? world = null, Func<bool>? camera = null,
    Func<bool>? worldKeyboard = null)
{
    public bool Allows(StringName action, bool keyboard = false)
    {
        if (action == GameInput.ToggleMap)
            return map?.Invoke() != false;
        if (action == GameInput.ZoomIn || action == GameInput.ZoomOut)
            return camera?.Invoke() != false;
        if (action == GameInput.UsePrimary || action == GameInput.UseSecondary)
            return world?.Invoke() != false && (!keyboard || worldKeyboard?.Invoke() != false);
        if (action == GameInput.MoveLeft || action == GameInput.MoveRight ||
            action == GameInput.Jump || action == GameInput.Rise)
            return movement?.Invoke() != false;

        int slot = GameInput.SlotIndex(action);
        if (slot >= 0)
            return slot < (columns ?? GameInput.SlotCount) && inventory?.Invoke() != false;
        if (action == GameInput.ToggleInventory || action == GameInput.PreviousSlot || action == GameInput.NextSlot)
            return inventory?.Invoke() != false;
        return true;
    }
}
