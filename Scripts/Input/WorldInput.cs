using System;
using System.Collections.Generic;
using Godot;

namespace GameApplication;

public partial class WorldInput : Node2D
{
    private World? _world;
    private InputScope _scope;
    private Player _player = null!;
    private Inventory _inventory = null!;
    private Action<Vector2, ItemActionSlot> _useQueuedItem = null!;

    private readonly struct WorldClick(EquipmentSnapshot equipment, Vector2 target, ItemActionSlot slot, bool editing)
    {
        public EquipmentSnapshot Equipment { get; } = equipment;
        public Vector2 Target { get; } = target;
        public ItemActionSlot Slot { get; } = slot;
        public bool Editing { get; } = editing;
    }

    // 转向与连用分别记录。换装只取消连用，仍按住的键可继续控制朝向。
    private sealed class HeldAction(ItemActionSlot slot)
    {
        private readonly Dictionary<InputButton, EquipmentSnapshot> _sources = [];

        public bool Clicked { get; set; }

        public void Press(InputButton button, EquipmentSnapshot equipment)
        {
            if (equipment.Item?.GetAction(slot) is { RepeatWhileHeld: true })
                _sources[button] = equipment;
        }

        public void Release(InputButton button) => _sources.Remove(button);

        public void Apply(Player player, Inventory inventory, long settledRevision, Vector2? target)
        {
            // 长按必须同时匹配背包结算结果和回调后的装备。
            foreach (var (button, source) in _sources)
                if (source.Revision != settledRevision || !inventory.MatchesEquipment(source))
                    _sources.Remove(button);

            if (_sources.Count != 0 && target is Vector2 point)
                player.HoldItem(point, slot, Clicked);
        }

        public void Reset() => _sources.Clear();
    }

    private readonly HashSet<InputButton> _pressed = [];
    private readonly HeldAction _primary = new(ItemActionSlot.Primary);
    private readonly HeldAction _secondary = new(ItemActionSlot.Secondary);
    private readonly Queue<WorldClick> _clicks = new();

    public bool IsEditing { get; private set; }

    public void Initialize(World world, Player player, Inventory inventory, Action<Vector2, ItemActionSlot> useQueuedItem,
        InputScope scope = default)
    {
        if (IsInstanceValid(_player))
        {
            _player.TreeExiting -= ResetWorldInput;
            ResetWorldInput();
        }
        // 玩家与世界输入是兄弟节点，单独移除玩家也要丢弃旧点击和长按。
        player.TreeExiting += ResetWorldInput;
        _scope = scope;
        _world = world;
        _player = player;
        _inventory = inventory;
        _useQueuedItem = useQueuedItem;
    }

    public bool CanReceiveInput => _world != null && GameInput.IsActive(this) && GameInput.IsActive(_player);

    private HeldAction Held(ItemActionSlot slot) => slot == ItemActionSlot.Primary ? _primary : _secondary;

    public void ResetWorldInput()
    {
        StopHolding();
        _clicks.Clear();
    }

    private void StopHolding()
    {
        if (IsInstanceValid(_player))
            _player.StopRepeating();
        _pressed.Clear();
        _primary.Reset();
        _secondary.Reset();
    }

    public override void _Notification(int what)
    {
        // 地图暂停时可能收不到松键事件。保留当前动画，关图后需重新按下才能连用。
        if (GameInput.CancelsInput(what))
            ResetWorldInput();
    }

    private ItemActionSlot? GetSlot(InputEvent input)
    {
        if (GameInput.IsPressed(input, GameInput.UsePrimary, scope: _scope))
            return ItemActionSlot.Primary;
        if (GameInput.IsPressed(input, GameInput.UseSecondary, scope: _scope))
            return ItemActionSlot.Secondary;
        return null;
    }

    public override void _Input(InputEvent @event)
    {
        // 即使在 UI 上松开、或修饰键先松开，也按原按键清理长按。
        if (_pressed.Count == 0 || @event.IsPressed() || InputButton.From(@event) is not { } button)
            return;
        _pressed.Remove(button);
        _primary.Release(button);
        _secondary.Release(button);
    }

    public void ApplyPendingInput()
    {
        if (_world == null)
            return;

        if (!CanReceiveInput || _inventory.IsDragging)
        {
            ResetWorldInput();
            return;
        }

        var bounds = new Rect2(0, 0, _world.Width, _world.Height);
        // 回调换装可能与已撤销的预览版本相同，先固定背包结算时的版本。
        long settledRevision = _inventory.EquipmentRevision;
        _primary.Clicked = _secondary.Clicked = false;
        while (_clicks.TryDequeue(out var click))
        {
            if (!bounds.HasPoint(click.Target))
                continue;

            _player.FaceTarget(click.Target);
            if (click.Editing)
                ApplyEdit(_world, click);
            else if (click.Equipment.Item != null && click.Equipment.Revision == settledRevision &&
                _inventory.MatchesEquipment(click.Equipment))
            {
                Held(click.Slot).Clicked = true;
                _useQueuedItem(click.Target, click.Slot);
            }
        }

        if (_pressed.Count == 0)
            return;

        var current = GetPointerTarget();
        if (current is Vector2 point && bounds.HasPoint(point))
            _player.FaceTarget(point);
        else
            current = null;
        _primary.Apply(_player, _inventory, settledRevision, current);
        _secondary.Apply(_player, _inventory, settledRevision, current);
    }

    private void ApplyEdit(World world, WorldClick click)
    {
        var cell = world.PositionToCell(click.Target);
        if (click.Slot == ItemActionSlot.Primary)
            _player.Terrain.Advance(cell);
        else
            _player.Terrain.Remove(cell);
    }

    public bool CanTargetPointer() => GetPointerTarget().HasValue;

    private Vector2? GetPointerTarget(InputEventMouse? mouse = null)
    {
        // 鼠标点击已经经过 GUI 分发，按事件坐标处理。键盘和长按使用当前指针。
        if (mouse == null && GetViewport().GuiGetHoveredControl() != null)
            return null;

        var pointer = mouse?.Position ?? GetViewport().GetMousePosition();
        return GetViewportRect().HasPoint(pointer) ? MakeCanvasPositionLocal(pointer) : null;
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (!CanReceiveInput || @event is not InputEventKey { Pressed: true, Echo: false } key)
            return;

        if (key.Keycode == Key.F7)
        {
            // 已入队的点击按各自发生时的模式执行。
            StopHolding();
            IsEditing = !IsEditing;
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!CanReceiveInput || InputButton.From(@event) is not { } button ||
            !@event.IsPressed() || @event.IsEcho() || GetSlot(@event) is not { } slot)
            return;

        var (equipment, dragging) = _inventory.PreviewEquipment();
        if (dragging || GetPointerTarget(@event as InputEventMouse) is not Vector2 point)
            return;

        GetViewport().SetInputAsHandled();
        _clicks.Enqueue(new WorldClick(equipment, point, slot, IsEditing));
        _pressed.Add(button);
        if (!IsEditing)
            Held(slot).Press(button, equipment);
    }
}
