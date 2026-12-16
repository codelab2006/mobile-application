using System.Collections.Generic;
using Godot;

namespace GameApplication;

public partial class WorldInput : Node2D
{
    private World? _world;
    private Player _player = null!;
    private Inventory _inventory = null!;
    private Item? _heldItem;
    private ItemActionSlot _heldSlot;
    private readonly List<(Item Item, Vector2 Target, ItemActionSlot Slot)> _pendingUses = [];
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
        _heldItem = null;
        _pendingUses.Clear();
    }

    public override void _Notification(int what)
    {
        // 地图暂停时可能收不到松键事件。保留当前动画，关图后需重新按下才能连用。
        if (what == NotificationPaused || what == NotificationApplicationFocusOut)
            ResetWorldInput();
    }

    private static ItemActionSlot? GetSlot(MouseButton button) => button switch
    {
        MouseButton.Left => ItemActionSlot.Primary,
        MouseButton.Right => ItemActionSlot.Secondary,
        _ => null
    };

    public override void _Input(InputEvent @event)
    {
        // 即使在 UI 上松开也要停止连用，保留两次物理更新之间的短点击。
        if (@event is InputEventMouseButton { Pressed: false } release && GetSlot(release.ButtonIndex) == _heldSlot)
            _heldItem = null;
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
            else if (!_world.Placement.TryRemove(cell))
                _world.RemoveLayer(cell.Y, cell.X);
        }
        _pendingEdits.Clear();

        var equipped = _inventory.Equipped;
        if (_heldItem != equipped)
            _heldItem = null;

        // 背包结算后才知道哪些点击有效。首次点击锁定目标，后续点击只更新朝向。
        var bounds = new Rect2(0, 0, _world.Width, _world.Height);
        bool accepted = false;
        foreach (var use in _pendingUses)
        {
            if (use.Item != equipped || !bounds.HasPoint(use.Target))
                continue;

            accepted |= _player.TryUseItem(use.Target, use.Slot);
        }
        _pendingUses.Clear();

        // 被拒绝的次操作不能挤掉当前动作在结束帧的连用请求。
        if (GetHeldTarget(bounds) is Vector2 current)
            _player.HoldItem(current, _heldSlot, accepted);
    }

    private Vector2? GetHeldTarget(Rect2 bounds)
    {
        if (_heldItem == null || GetViewport().GuiGetHoveredControl() != null)
            return null;

        var mouse = GetViewport().GetMousePosition();
        var current = MakeCanvasPositionLocal(mouse);
        return GetViewportRect().HasPoint(mouse) && bounds.HasPoint(current) ? current : null;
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

        if (GetSlot(click.ButtonIndex) is not { } slot)
            return;

        GetViewport().SetInputAsHandled();
        var (item, dragging) = _inventory.PreviewInput();
        if (dragging || !GetViewportRect().HasPoint(click.Position))
            return;

        var point = MakeCanvasPositionLocal(click.Position);
        if (!_editMode)
        {
            var action = item?.GetAction(slot);
            if (item == null || action == null)
                return;
            if (action.RepeatWhileHeld)
            {
                _heldItem = item;
                _heldSlot = slot;
            }
            _pendingUses.Add((item, point, slot));
            return;
        }

        var cell = (Vector2I)(point / _world.CellSize).Floor();
        _pendingEdits.Add((cell, click.ButtonIndex));
    }
}
