using System;
using System.Collections.Generic;
using Godot;

namespace GameApplication;

public partial class WorldInput : Node2D
{
    private World? _world;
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

        public void Apply(Player player, Inventory inventory, Vector2? target)
        {
            // 预览装备可能在同帧内切回。仅在槽位和点击回调结算后淘汰不匹配的来源。
            foreach (var (button, source) in _sources)
                if (!inventory.MatchesEquipment(source))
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

    public void Initialize(World world, Player player, Inventory inventory, Action<Vector2, ItemActionSlot> useQueuedItem)
    {
        _world = world;
        _player = player;
        _inventory = inventory;
        _useQueuedItem = useQueuedItem;
    }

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

    private static ItemActionSlot? GetSlot(InputEvent input)
    {
        if (GameInput.IsPressed(input, GameInput.UsePrimary))
            return ItemActionSlot.Primary;
        if (GameInput.IsPressed(input, GameInput.UseSecondary))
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

        if (_inventory.IsDragging)
        {
            ResetWorldInput();
            return;
        }

        var bounds = new Rect2(0, 0, _world.Width, _world.Height);
        _primary.Clicked = _secondary.Clicked = false;
        while (_clicks.TryDequeue(out var click))
        {
            if (!bounds.HasPoint(click.Target))
                continue;

            _player.FaceTarget(click.Target);
            if (click.Editing)
                ApplyEdit(_world, click);
            else if (click.Equipment.Item != null && _inventory.MatchesEquipment(click.Equipment))
            {
                Held(click.Slot).Clicked = true;
                _useQueuedItem(click.Target, click.Slot);
            }
        }

        if (_pressed.Count == 0)
            return;

        var current = GetHeldTarget(bounds);
        if (current is Vector2 point)
            _player.FaceTarget(point);
        _primary.Apply(_player, _inventory, current);
        _secondary.Apply(_player, _inventory, current);
    }

    private void ApplyEdit(World world, WorldClick click)
    {
        var cell = world.PositionToCell(click.Target);
        if (click.Slot == ItemActionSlot.Primary)
            _player.Terrain.Advance(cell);
        else
            _player.Terrain.Remove(cell);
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
            IsEditing = !IsEditing;
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_world == null || InputButton.From(@event) is not { } button ||
            !@event.IsPressed() || @event.IsEcho() || GetSlot(@event) is not { } slot)
            return;

        GetViewport().SetInputAsHandled();
        var (equipment, dragging) = _inventory.PreviewEquipment();
        var pointer = @event is InputEventMouse mouse ? mouse.Position : GetViewport().GetMousePosition();
        if (dragging || !GetViewportRect().HasPoint(pointer) ||
            (@event is not InputEventMouse && GetViewport().GuiGetHoveredControl() != null))
            return;

        var point = MakeCanvasPositionLocal(pointer);
        _clicks.Enqueue(new WorldClick(equipment, point, slot, IsEditing));
        _pressed.Add(button);
        if (!IsEditing)
            Held(slot).Press(button, equipment);
    }
}
