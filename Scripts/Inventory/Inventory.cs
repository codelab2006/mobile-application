using System;
using Godot;

namespace GameApplication;

public partial class Inventory : Control
{
    private readonly int _rows = 6;
    private readonly int _cellSize = 40;
    private readonly float _selectedScale = 1.12f;
    private readonly Color _background = new(0.07f, 0.1f, 0.16f, 0.65f);
    private readonly Key[] _numberKeys =
    [
        Key.Key1, Key.Key2, Key.Key3, Key.Key4, Key.Key5,
        Key.Key6, Key.Key7, Key.Key8, Key.Key9, Key.Key0
    ];

    private TextureButton _toggle = null!;
    private Texture2D _slot = null!;
    private InventorySlots _slots = null!;
    private Sprite2D _draggedItem = null!;
    private bool _expanded;
    private int _rightmostKey = -1;
    private double _wheelSteps;

    public bool IsDragging => _slots.Dragged != null;
    private int TargetColumn => Mathf.PosMod((_rightmostKey >= 0 ? _rightmostKey : _slots.Selected)
        + (int)(Math.Truncate(_wheelSteps) % _numberKeys.Length), _numberKeys.Length);
    public Item? Equipped => _slots.Equipped;

    public (Item? Equipped, bool IsDragging) PreviewInput() => _slots.Preview(TargetColumn);

    public override void _Ready()
    {
        _slots = new InventorySlots(_rows, _numberKeys.Length);
        _draggedItem = GetNodeOrNull<Sprite2D>("DraggedItem");
        _toggle = GetNodeOrNull<TextureButton>("Toggle");
        if (_toggle == null || _draggedItem == null)
            return;

        _toggle.Position = new Vector2(_numberKeys.Length * _cellSize + 10, 0);
        _toggle.Pressed += Toggle;
        GetViewport().SizeChanged += RefreshView;
        UpdateSize();
    }

    public void Initialize(Action<Item?> equip, Item?[][] rows, Texture2D slot, Texture2D icon)
    {
        if (_toggle == null || _draggedItem == null)
            throw new InvalidOperationException("Missing Inventory/Toggle or Inventory/DraggedItem");
        ArgumentOutOfRangeException.ThrowIfGreaterThan(rows.Length, _rows);
        foreach (var row in rows)
            ArgumentOutOfRangeException.ThrowIfGreaterThan(row.Length, _numberKeys.Length);

        _slot = slot;
        _toggle.TextureNormal = icon;
        _slots.EquipmentChanged += equip;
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
        if (what == NotificationPaused || what == NotificationApplicationFocusOut)
        {
            ResetSelectionInput();
            _slots?.ClearClicks();
        }
        if (what == NotificationUnpaused && IsNodeReady() && IsVisibleInTree())
            RefreshView();
    }

    private void RefreshView()
    {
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
        Size = new Vector2(_numberKeys.Length, _expanded ? _rows : 1) * _cellSize;
    }

    public override void _Input(InputEvent @event)
    {
        if (!IsVisibleInTree())
            return;

        if ((IsDragging || _slots.HasClicks) && @event is InputEventMouseMotion motion)
            _draggedItem.Position = MakeCanvasPositionLocal(motion.Position);

        // 普通滚轮在整个视口内切换快捷格，Ctrl + 滚轮保留给世界相机。
        if (@event is InputEventMouseButton { Pressed: true, CtrlPressed: false } wheel &&
            wheel.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
        {
            _wheelSteps -= WheelInput.Steps(wheel);
            // 例如 0.9f + 0.1f 在双精度累计后可能略小于一格。
            double nearest = Math.Round(_wheelSteps);
            if (Math.Abs(_wheelSteps - nearest) < 1e-6)
                _wheelSteps = nearest;
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (!IsVisibleInTree() || @event is not InputEventKey { Pressed: true, Echo: false } key)
            return;

        var code = key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode;
        if (code is Key.Quoteleft or Key.Asciitilde)
            Toggle();
        else
        {
            int index = Array.IndexOf(_numberKeys, code);
            if (index < 0)
                return;

            // 同帧多个数字键按快捷栏从左到右的顺序取最右格，0 对应最后一格。
            _rightmostKey = Math.Max(_rightmostKey, index);
        }
        GetViewport().SetInputAsHandled();
    }

    private void ResetSelectionInput()
    {
        _rightmostKey = -1;
        _wheelSteps = 0;
    }

    public void ApplyPendingInput()
    {
        if (_rightmostKey < 0 && Math.Abs(_wheelSteps) < 1 && !_slots.HasClicks)
            return;

        // 先选数字键对应格，再累计滚轮位移，最后按点击顺序处理槽位。
        int column = TargetColumn;
        _rightmostKey = -1;
        _wheelSteps %= 1;
        _slots.ApplyInput(column);
        _draggedItem.Texture = _slots.Dragged?.Icon;
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click ||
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
        int rows = _expanded ? _rows : 1;
        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < _numberKeys.Length; column++)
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
