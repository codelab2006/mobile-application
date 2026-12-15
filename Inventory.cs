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

    private Texture2D _slot = null!;
    private int _selected;
    private bool _expanded;
    private ulong _numberFrame;
    private int _rightmostKey = -1;

    public override void _Ready()
    {
        _slot = GD.Load<Texture2D>("res://Assets/Inventory/slot.png");
        var toggle = GetNode<TextureButton>("Toggle");
        toggle.Position = new Vector2(_numberKeys.Length * _cellSize + 10, 0);
        toggle.Pressed += Toggle;
        GetViewport().SizeChanged += QueueRedraw;
        UpdateSize();
    }

    public override void _ExitTree()
    {
        GetViewport().SizeChanged -= QueueRedraw;
    }

    private void Toggle()
    {
        _expanded = !_expanded;
        UpdateSize();
        QueueRedraw();
    }

    private void UpdateSize()
    {
        Size = new Vector2(_numberKeys.Length, _expanded ? _rows : 1) * _cellSize;
    }

    public override void _Input(InputEvent @event)
    {
        if (!IsVisibleInTree())
            return;

        // 普通滚轮在整个视口内切换快捷格，Ctrl + 滚轮保留给世界相机。
        if (@event is InputEventMouseButton { Pressed: true, CtrlPressed: false } wheel &&
            wheel.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
        {
            int step = wheel.ButtonIndex == MouseButton.WheelUp ? -1 : 1;
            int count = _numberKeys.Length;
            Select((_selected + step + count) % count);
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
            ulong frame = Engine.GetProcessFrames();
            _rightmostKey = frame == _numberFrame ? Math.Max(_rightmostKey, index) : index;
            _numberFrame = frame;
            Select(_rightmostKey);
        }
        GetViewport().SetInputAsHandled();
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (_expanded || @event is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click)
            return;

        int column = (int)(click.Position.X / _cellSize);
        if (GetSlotRect(column, 0, GetViewportTransform().Scale).HasPoint(click.Position))
            Select(column);
    }

    private void Select(int index)
    {
        if (_selected == index)
            return;

        _selected = index;
        QueueRedraw();
    }

    private Rect2 GetSlotRect(int column, int row, Vector2 scale)
    {
        var center = (new Vector2(column, row) + Vector2.One / 2) * _cellSize;
        var size = _slot.GetSize() * (row == 0 && column == _selected ? _selectedScale : 1f);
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
                var tint = row == 0 && column == _selected ? Colors.White : Colors.Silver;
                DrawTextureRect(_slot, GetSlotRect(column, row, scale), false, tint);
            }
        }
    }
}
