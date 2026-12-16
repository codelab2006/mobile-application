using System.Collections.Generic;
using Godot;

namespace GameApplication;

public partial class WorldInput : Node2D
{
    private World? _world;
    private Player _player = null!;
    private Inventory _inventory = null!;
    private bool _useHeld;
    private Item? _pressedItem;
    private Vector2? _pendingUsePosition;
    private bool _editMode;
    private readonly List<(Vector2I Cell, MouseButton Button)> _pendingEdits = [];

    public void Initialize(World world, Player player, Inventory inventory)
    {
        _world = world;
        _player = player;
        _inventory = inventory;
    }

    private void ResetWorldInput()
    {
        _pendingEdits.Clear();
        _useHeld = false;
        _pressedItem = null;
        _pendingUsePosition = null;
    }

    public override void _Notification(int what)
    {
        // 地图暂停时可能收不到松键事件。保留当前动画，关图后需重新按下才能连用。
        if (what == NotificationPaused || what == NotificationApplicationFocusOut)
            ResetWorldInput();
    }

    public override void _Input(InputEvent @event)
    {
        // 即使在 UI 上松开也要停止连用，保留两次物理更新之间的短点击。
        if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false })
            _useHeld = false;
    }

    public void ApplyPendingInput()
    {
        if (_world == null)
            return;

        if (_inventory.IsDragging)
        {
            ResetWorldInput();
            return;
        }

        // 同帧后续选格可能改变拖拽结果，等道具栏结算后再按点击顺序编辑。
        foreach (var (cell, button) in _pendingEdits)
        {
            if (button == MouseButton.Left)
                _world.AdvanceEdit(cell.Y, cell.X, allowForeground: !_player.OverlapsCell(cell));
            else
                _world.RemoveLayer(cell.Y, cell.X);
        }
        _pendingEdits.Clear();

        if (_pressedItem == null)
            return;

        // 即使最终槽位没变，点击时指向的也可能是同帧的另一个道具。
        if (_pressedItem != _inventory.Equipped)
        {
            ResetWorldInput();
            return;
        }

        // 首次使用取按下时的世界坐标，后续连用跟随鼠标，每个物理帧最多处理一次。
        var target = _pendingUsePosition;
        _pendingUsePosition = null;
        if (target == null && _useHeld && GetViewport().GuiGetHoveredControl() == null)
        {
            var mouse = GetViewport().GetMousePosition();
            if (GetViewportRect().HasPoint(mouse))
                target = MakeCanvasPositionLocal(mouse);
        }

        if (!_useHeld)
            _pressedItem = null;
        if (target is not Vector2 point || !new Rect2(0, 0, _world.Width, _world.Height).HasPoint(point))
            return;

        _player.UseItem(point);
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (_world == null || @event is not InputEventKey { Pressed: true, Echo: false } key)
            return;

        if (key.Keycode == Key.F7)
        {
            ResetWorldInput();
            _editMode = !_editMode;
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_world == null || @event is not InputEventMouseButton { Pressed: true } click)
            return;

        if (click.ButtonIndex is not (MouseButton.Left or MouseButton.Right))
            return;

        GetViewport().SetInputAsHandled();
        var (item, dragging) = _inventory.PreviewInput();
        if (dragging || !GetViewportRect().HasPoint(click.Position))
            return;

        var point = MakeCanvasPositionLocal(click.Position);
        if (!_editMode)
        {
            if (click.ButtonIndex == MouseButton.Left)
            {
                if (item == null)
                {
                    ResetWorldInput();
                    return;
                }
                _useHeld = item.UseAction?.RepeatWhileHeld == true;
                _pressedItem = item;
                _pendingUsePosition = point;
            }
            return;
        }

        var cell = (Vector2I)(point / _world.CellSize).Floor();
        _pendingEdits.Add((cell, click.ButtonIndex));
    }
}
