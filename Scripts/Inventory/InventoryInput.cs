using System;
using Godot;

namespace GameApplication;

public sealed class InventoryInput
{
    private int _rightmostKey = -1;
    private double _wheelSteps;

    public bool QueueSelection(InputEvent input, InventorySlots slots, InputScope? bindings = null)
    {
        var scope = bindings ?? new InputScope(slots.Columns);
        for (int i = 0; i < Math.Min(slots.Columns, GameInput.SlotCount); i++)
        {
            if (!GameInput.IsSlotPressed(input, i, scope))
                continue;
            // 换装信号同步投递的选格事件仍由背包消费，但不能进入下一帧。
            if (!slots.IsCommitting)
                _rightmostKey = Math.Max(_rightmostKey, i);
            return true;
        }
        return false;
    }

    public bool QueueWheel(InputEvent input, InventorySlots slots, InputScope? bindings = null)
    {
        var scope = bindings ?? new InputScope(slots.Columns);
        if (GameInput.IsPressed(input, GameInput.ZoomIn, scope: scope) ||
            GameInput.IsPressed(input, GameInput.ZoomOut, scope: scope))
            return false;

        float steps = WheelInput.Steps(input, GameInput.PreviousSlot, GameInput.NextSlot, scope: scope);
        if (steps == 0)
            return false;

        if (slots.IsCommitting)
            return true;

        _wheelSteps -= steps;
        // 例如 0.9f + 0.1f 在双精度累计后可能略小于一格。
        double nearest = Math.Round(_wheelSteps);
        if (Math.Abs(_wheelSteps - nearest) < 1e-6)
            _wheelSteps = nearest;
        return true;
    }

    public void Reset(InventorySlots? slots)
    {
        _rightmostKey = -1;
        _wheelSteps = 0;
        slots?.ClearClicks();
    }

    // 预览与提交共用顺序：最右数字键、滚轮、槽位点击。
    private int TargetColumn(InventorySlots slots) =>
        Mathf.PosMod((_rightmostKey >= 0 ? _rightmostKey : slots.Selected)
            + (int)(Math.Truncate(_wheelSteps) % slots.Columns), slots.Columns);

    public (Item? Equipped, bool IsDragging) Preview(InventorySlots slots) =>
        slots.Preview(TargetColumn(slots));

    public bool Apply(InventorySlots slots)
    {
        if (slots.IsCommitting || (_rightmostKey < 0 && Math.Abs(_wheelSteps) < 1 && !slots.HasClicks))
            return false;

        int column = TargetColumn(slots);
        _rightmostKey = -1;
        _wheelSteps %= 1;
        slots.ApplyInput(column);
        return true;
    }
}
