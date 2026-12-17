using System;
using System.Collections.Generic;

namespace GameApplication;

public sealed class InventorySlots
{
    private readonly Item?[,] _items;
    private readonly List<(int Row, int Column, bool Expanded)> _clicks = [];
    private readonly CommitQueue<Item?> _notifications = new();
    private Action<Item?>? _equip;

    public InventorySlots(int rows, int columns)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rows);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(columns);
        _items = new Item?[rows, columns];
    }

    public int Rows => _items.GetLength(0);
    public int Columns => _items.GetLength(1);

    // 装备提交只有一个接收方，事件仅通知已经提交的结果。
    public event Action<Item?>? EquipmentChanged;
    public bool IsCommitting { get; private set; }
    public long EquipmentRevision { get; private set; }
    public int Selected { get; private set; }
    public Item? Equipped => _items[0, Selected];
    public EquipmentSnapshot CurrentEquipment => new(Equipped, EquipmentRevision);
    public Item? Dragged { get; private set; }
    public bool HasClicks => _clicks.Count != 0;
    public Item? this[int row, int column] => _items[row, column];

    // 一次结算最多产生一次装备提交。预览不改变真实版本。
    public EquipmentSnapshot PreviewEquipment(Item? item) =>
        new(item, EquipmentRevision + (item == Equipped ? 0 : 1));

    public bool MatchesEquipment(EquipmentSnapshot snapshot) =>
        snapshot.Revision == EquipmentRevision && snapshot.Item == Equipped;

    public void BindEquipment(Action<Item?> equip)
    {
        ArgumentNullException.ThrowIfNull(equip);
        if (_equip != null || IsCommitting)
            throw new InvalidOperationException("Equipment already bound or binding");
        CommitEquipment(equip, Equipped);
        _equip = equip;
    }

    public void UnbindEquipment(Action<Item?> equip)
    {
        if (_equip == equip)
            _equip = null;
    }

    // 更新角色外观会同步触发 Godot 信号。接收方返回前禁止改写槽位，提交后的通知仍允许换装。
    private void CommitEquipment(Action<Item?>? equip, Item? item)
    {
        if (equip == null)
            return;

        IsCommitting = true;
        try
        {
            equip(item);
        }
        finally
        {
            IsCommitting = false;
        }
    }

    public void SetItem(int row, int column, Item? item)
    {
        if (IsCommitting || _items[row, column] == item)
            return;

        bool selected = row == 0 && column == Selected;
        if (selected)
            CommitEquipment(_equip, item);
        _items[row, column] = item;
        if (selected)
            NotifyEquipmentChanged(item);
    }

    public void QueueClick(int row, int column, bool expanded)
    {
        if (IsCommitting || row < 0 || row >= Rows || column < 0 || column >= Columns || (!expanded && row != 0))
            return;
        _clicks.Add((row, column, expanded));
    }

    private void ValidateColumn(int column)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(column);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(column, Columns);
    }

    public void ClearClicks() => _clicks.Clear();

    public (Item? Equipped, bool IsDragging) Preview(int column)
    {
        ValidateColumn(column);
        if (!HasClicks)
            return (_items[0, column], Dragged != null);

        // 槽位点击和世界点击在同一物理帧时，预览点击当时的装备，不提前提交交换。
        var preview = (Item?[,])_items.Clone();
        var (selected, dragged) = ResolveClicks(preview, column);
        return (preview[0, selected], dragged != null);
    }

    public void ApplyInput(int column)
    {
        if (IsCommitting)
            return;

        ValidateColumn(column);
        // 在副本上结算交换，拒绝装备时仅消费点击，保留原槽位和拖拽物品。
        var items = HasClicks ? (Item?[,])_items.Clone() : _items;
        var (selected, dragged) = ResolveClicks(items, column);
        ClearClicks();
        var next = items[0, selected];
        bool changed = Equipped != next;
        if (changed)
            CommitEquipment(_equip, next);

        if (items != _items)
            Array.Copy(items, _items, items.Length);
        Selected = selected;
        Dragged = dragged;
        if (changed)
            NotifyEquipmentChanged(next);
    }

    private void NotifyEquipmentChanged(Item? item)
    {
        EquipmentRevision++;
        _notifications.Publish(EquipmentChanged, item);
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
