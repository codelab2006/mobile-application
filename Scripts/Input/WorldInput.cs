using System.Collections.Generic;
using Godot;

namespace GameApplication;

public partial class WorldInput : Node2D
{
    private World? _world;
    private Player _player = null!;
    private Inventory _inventory = null!;

    private readonly struct WorldClick(Item? item, Vector2 target, ItemActionSlot slot, bool editing)
    {
        public Item? Item { get; } = item;
        public Vector2 Target { get; } = target;
        public ItemActionSlot Slot { get; } = slot;
        public bool Editing { get; } = editing;
    }

    // 转向跟踪两个世界按键，只有允许连用的道具才记录重复动作。
    private MouseButtonMask _worldButtons;
    private WorldClick? _held;
    private readonly Queue<WorldClick> _clicks = new();
    private bool _editMode;

    public void Initialize(World world, Player player, Inventory inventory)
    {
        _world = world;
        _player = player;
        _inventory = inventory;
    }

    private void ResetWorldInput()
    {
        StopHolding();
        _clicks.Clear();
    }

    private void StopHolding()
    {
        _worldButtons = 0;
        _held = null;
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

    private static MouseButtonMask ButtonMask(ItemActionSlot slot) =>
        slot == ItemActionSlot.Primary ? MouseButtonMask.Left : MouseButtonMask.Right;

    public override void _Input(InputEvent @event)
    {
        // 即使在 UI 上松开也要停止连用，保留两次物理更新之间的短点击。
        if (@event is not InputEventMouseButton { Pressed: false } release || GetSlot(release.ButtonIndex) is not { } slot)
            return;

        _worldButtons &= ~ButtonMask(slot);
        if (slot == _held?.Slot)
            _held = null;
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

        var bounds = new Rect2(0, 0, _world.Width, _world.Height);
        bool clickedHeldSlot = false;
        while (_clicks.TryDequeue(out var click))
        {
            if (!bounds.HasPoint(click.Target))
                continue;

            _player.FaceTarget(click.Target);
            if (click.Editing)
                ApplyEdit(_world, click);
            else if (click.Item != null && click.Item == _inventory.Equipped)
            {
                clickedHeldSlot |= click.Slot == _held?.Slot;
                _player.TryUseItem(click.Target, click.Slot);
            }
        }

        // 开始回调可以换装，旧按键不能把连用请求传给新道具。
        if (_held?.Item != _inventory.Equipped)
            _held = null;

        if (_worldButtons == 0 || GetHeldTarget(bounds) is not Vector2 current)
            return;

        _player.FaceTarget(current);
        if (_held is { } held)
            _player.HoldItem(current, held.Slot, clickedHeldSlot);
    }

    private void ApplyEdit(World world, WorldClick click)
    {
        var cell = (Vector2I)(click.Target / world.CellSize).Floor();
        if (click.Slot == ItemActionSlot.Primary)
            world.AdvanceEdit(cell.Y, cell.X, allowForeground: !_player.OverlapsCell(cell));
        else if (!world.Placement.TryRemove(cell))
            world.RemoveLayer(cell.Y, cell.X);
    }

    private Vector2? GetHeldTarget(Rect2 bounds)
    {
        if (GetViewport().GuiGetHoveredControl() != null)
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
            // 已入队的点击按各自发生时的模式执行。
            StopHolding();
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
        var command = new WorldClick(item, point, slot, _editMode);
        _clicks.Enqueue(command);
        _worldButtons |= ButtonMask(slot);
        if (!_editMode && item?.GetAction(slot) is { RepeatWhileHeld: true })
            _held = command;
    }
}
