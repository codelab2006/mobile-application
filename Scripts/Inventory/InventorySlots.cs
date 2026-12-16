using System;
using System.Collections.Generic;

namespace GameApplication;

public sealed class InventorySlots(int rows, int columns)
{
    private readonly Item?[,] _items = new Item?[rows, columns];
    private readonly List<(int Row, int Column, bool Expanded)> _clicks = [];

    public event Action<Item?>? EquipmentChanged;
    public int Selected { get; private set; }
    public Item? Equipped => _items[0, Selected];
    public Item? Dragged { get; private set; }
    public bool HasClicks => _clicks.Count != 0;
    public Item? this[int row, int column] => _items[row, column];

    public void SetItem(int row, int column, Item? item)
    {
        _items[row, column] = item;
        if (row == 0 && column == Selected)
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
        var previous = Equipped;
        (Selected, Dragged) = ResolveClicks(_items, column);
        ClearClicks();
        if (previous != Equipped)
            EquipmentChanged?.Invoke(Equipped);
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
