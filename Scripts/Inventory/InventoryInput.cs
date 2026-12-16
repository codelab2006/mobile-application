using System;
using Godot;

namespace GameApplication;

public sealed class InventoryInput
{
    private readonly Key[] _numberKeys =
    [
        Key.Key1, Key.Key2, Key.Key3, Key.Key4, Key.Key5,
        Key.Key6, Key.Key7, Key.Key8, Key.Key9, Key.Key0
    ];

    private int _rightmostKey = -1;
    private double _wheelSteps;

    public int Columns => _numberKeys.Length;

    public bool QueueNumber(Key code)
    {
        int index = Array.IndexOf(_numberKeys, code);
        if (index < 0)
            return false;

        _rightmostKey = Math.Max(_rightmostKey, index);
        return true;
    }

    public bool QueueWheel(InputEventMouseButton wheel)
    {
        if (!wheel.Pressed || wheel.CtrlPressed)
            return false;

        float steps = WheelInput.Steps(wheel);
        if (steps == 0)
            return false;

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
    private int TargetColumn(int selected) =>
        Mathf.PosMod((_rightmostKey >= 0 ? _rightmostKey : selected)
            + (int)(Math.Truncate(_wheelSteps) % Columns), Columns);

    public (Item? Equipped, bool IsDragging) Preview(InventorySlots slots) =>
        slots.Preview(TargetColumn(slots.Selected));

    public bool Apply(InventorySlots slots)
    {
        if (_rightmostKey < 0 && Math.Abs(_wheelSteps) < 1 && !slots.HasClicks)
            return false;

        int column = TargetColumn(slots.Selected);
        _rightmostKey = -1;
        _wheelSteps %= 1;
        slots.ApplyInput(column);
        return true;
    }
}
