using System;
using System.Collections.Generic;

namespace GameApplication;

public sealed class InventorySlots(int rows, int columns)
{
    private readonly Item?[,] _items = new Item?[rows, columns];
    private readonly List<(int Row, int Column, bool Expanded)> _clicks = [];
    private Action<Item?>? _equip;

    // 装备提交只有一个接收方，事件仅通知已经提交的结果。
    public event Action<Item?>? EquipmentChanged;
    public int Selected { get; private set; }
    public Item? Equipped => _items[0, Selected];
    public Item? Dragged { get; private set; }
    public bool HasClicks => _clicks.Count != 0;
    public Item? this[int row, int column] => _items[row, column];

    public void BindEquipment(Action<Item?> equip)
    {
        if (_equip != null)
            throw new InvalidOperationException("Equipment already bound");
        equip(Equipped);
        _equip = equip;
    }

    public void SetItem(int row, int column, Item? item)
    {
        if (_items[row, column] == item)
            return;

        bool selected = row == 0 && column == Selected;
        if (selected)
            _equip?.Invoke(item);
        _items[row, column] = item;
        if (selected)
            EquipmentChanged?.Invoke(item);
    }

    public void QueueClick(int row, int column, bool expanded)
    {
        _clicks.Add((row, column, expanded));
    }

    public void ClearClicks() => _clicks.Clear();

    public (Item? Equipped, bool IsDragging) Preview(int column)
    {
        if (!HasClicks)
            return (_items[0, column], Dragged != null);

        // 槽位点击和世界点击在同一物理帧时，预览点击当时的装备，不提前提交交换。
        var preview = (Item?[,])_items.Clone();
        var (selected, dragged) = ResolveClicks(preview, column);
        return (preview[0, selected], dragged != null);
    }

    public void ApplyInput(int column)
    {
        // 在副本上结算交换，拒绝装备时仅消费点击，保留原槽位和拖拽物品。
        var items = HasClicks ? (Item?[,])_items.Clone() : _items;
        var (selected, dragged) = ResolveClicks(items, column);
        ClearClicks();
        var next = items[0, selected];
        bool changed = Equipped != next;
        if (changed)
            _equip?.Invoke(next);

        if (items != _items)
            Array.Copy(items, _items, items.Length);
        Selected = selected;
        Dragged = dragged;
        if (changed)
            EquipmentChanged?.Invoke(next);
    }

    private (int Selected, Item? Dragged) ResolveClicks(Item?[,] items, int selected)
    {
        var dragged = Dragged;
        foreach (var (row, column, expanded) in _clicks)
        {
            if (!expanded && column != selected)
                selected = column;
            else
                (items[row, column], dragged) = (dragged, items[row, column]);
        }
        return (selected, dragged);
    }
}
