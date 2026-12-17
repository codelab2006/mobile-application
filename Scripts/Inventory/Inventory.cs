using System;
using Godot;

namespace GameApplication;

public partial class Inventory : Control
{
    private readonly int _cellSize = 40;
    private readonly float _selectedScale = 1.12f;
    private readonly Color _background = new(0.07f, 0.1f, 0.16f, 0.65f);
    private readonly InventorySlots _slots = new(6, 10);
    private readonly InventoryInput _input = new();

    private TextureButton _toggle = null!;
    private Texture2D _slot = null!;
    private Sprite2D _draggedItem = null!;
    private bool _expanded;
    private InputScope _scope;

    public int Columns => _slots.Columns;

    public long EquipmentRevision => _slots.EquipmentRevision;
    public bool IsDragging => _slots.Dragged != null;
    public Item? Equipped => _slots.Equipped;

    public (Item? Equipped, bool IsDragging) PreviewInput() => _input.Preview(_slots);

    public (EquipmentSnapshot Equipment, bool IsDragging) PreviewEquipment()
    {
        var (item, dragging) = PreviewInput();
        return (_slots.PreviewEquipment(item), dragging);
    }

    public bool MatchesEquipment(EquipmentSnapshot snapshot) => _slots.MatchesEquipment(snapshot);

    public override void _EnterTree()
    {
        GetViewport().SizeChanged += RefreshView;
        RefreshView();
    }

    public override void _Ready()
    {
        _draggedItem = GetNodeOrNull<Sprite2D>("DraggedItem");
        _toggle = GetNodeOrNull<TextureButton>("Toggle");
        if (_toggle == null || _draggedItem == null)
            return;

        _toggle.Position = new Vector2(_slots.Columns * _cellSize + 10, 0);
        _toggle.Pressed += Toggle;
        UpdateSize();
    }

    public void Initialize(Player player, Item?[][] rows, Texture2D slot, Texture2D icon,
        InputScope? scope = null)
    {
        if (_toggle == null || _draggedItem == null)
            throw new InvalidOperationException("Missing Inventory/Toggle or Inventory/DraggedItem");
        ArgumentOutOfRangeException.ThrowIfGreaterThan(rows.Length, _slots.Rows);
        foreach (var row in rows)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan(row.Length, _slots.Columns);
            foreach (var item in row)
                player.ValidateEquipment(item);
        }

        _scope = scope ?? new InputScope(Columns);
        _slot = slot;
        _toggle.TextureNormal = icon;
        player.BindInventory(_slots);
        _slots.EquipmentChanged += _ => QueueRedraw();
        for (int row = 0; row < rows.Length; row++)
        {
            for (int column = 0; column < rows[row].Length; column++)
                _slots.SetItem(row, column, rows[row][column]);
        }
    }

    public override void _ExitTree()
    {
        GetViewport().SizeChanged -= RefreshView;
    }

    public override void _Notification(int what)
    {
        if (GameInput.CancelsInput(what))
            _input.Reset(_slots);
        if (what == NotificationUnpaused && IsNodeReady() && IsVisibleInTree())
            RefreshView();
    }

    private void RefreshView()
    {
        if (_slot == null)
            return;

        // 窗口或背包尺寸变化时，即使鼠标静止，悬停控件也可能改变。
        GetViewport().UpdateMouseCursorState();
        if (IsDragging)
            _draggedItem.Position = GetLocalMousePosition();
        QueueRedraw();
    }

    private void Toggle()
    {
        _expanded = !_expanded;
        UpdateSize();
        RefreshView();
    }

    private void UpdateSize()
    {
        Size = new Vector2(_slots.Columns, _expanded ? _slots.Rows : 1) * _cellSize;
    }

    public override void _Input(InputEvent @event)
    {
        if (!IsVisibleInTree())
            return;

        if ((IsDragging || _slots.HasClicks) && @event is InputEventMouseMotion motion)
            _draggedItem.Position = MakeCanvasPositionLocal(motion.Position);

        if (@event.IsPressed() && _input.QueueWheel(@event, _slots, _scope))
            GetViewport().SetInputAsHandled();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not (InputEventKey or InputEventMouseButton) || !IsVisibleInTree() ||
            !@event.IsPressed() || @event.IsEcho())
            return;

        if (GameInput.IsPressed(@event, GameInput.ToggleInventory, scope: _scope))
            Toggle();
        else if (!_input.QueueSelection(@event, _slots, _scope))
            return;

        GetViewport().SetInputAsHandled();
    }

    public void ApplyPendingInput()
    {
        bool refresh = true;
        try
        {
            refresh = _input.Apply(_slots);
        }
        finally
        {
            // 订阅异常发生时槽位和拖拽状态可能已经提交。
            if (refresh)
            {
                _draggedItem.Texture = _slots.Dragged?.Icon;
                QueueRedraw();
            }
        }
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (_slots.IsCommitting || @event is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click ||
            !new Rect2(Vector2.Zero, Size).HasPoint(click.Position))
            return;

        int column = (int)(click.Position.X / _cellSize);
        int row = (int)(click.Position.Y / _cellSize);
        if (!GetSlotRect(column, row, GetViewportTransform().Scale).HasPoint(click.Position))
            return;

        _slots.QueueClick(row, column, _expanded);
        _draggedItem.Position = click.Position;
    }

    private Rect2 GetSlotRect(int column, int row, Vector2 scale)
    {
        var center = (new Vector2(column, row) + Vector2.One / 2) * _cellSize;
        var size = _slot.GetSize() * (row == 0 && column == _slots.Selected ? _selectedScale : 1f);
        var position = center - size / 2;
        // 窗口缩小时对齐屏幕像素，避免采样漏掉 1 像素的边框。
        if (scale.X < 1)
        {
            position = (position * scale).Floor() / scale;
            size = (size * scale).Round() / scale;
        }
        return new Rect2(position, size);
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), _background);
        var scale = GetViewportTransform().Scale;
        int rows = _expanded ? _slots.Rows : 1;
        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < _slots.Columns; column++)
            {
                var rect = GetSlotRect(column, row, scale);
                if (_slots[row, column] is Item item)
                    DrawTexture(item.Icon, rect.GetCenter() - item.Icon.GetSize() / 2);
                var tint = row == 0 && column == _slots.Selected ? Colors.White : Colors.Silver;
                DrawTextureRect(_slot, rect, false, tint);
            }
        }
    }
}
