using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace GameApplication;

public partial class Game : Node2D
{
    private World? _world;
    private Player _player = null!;
    private Camera2D _camera = null!;
    private Inventory _inventory = null!;
    private bool _useHeld;
    private Item? _pressedItem;
    private Vector2? _pendingUsePosition;
    private bool _editMode;
    private readonly List<(Vector2I Cell, MouseButton Button)> _pendingEdits = [];
    private readonly float _zoomStep = 0.25f;
    private readonly float _maxZoom = 4f;

    public override async void _Ready()
    {
        var loading = GetNode<CanvasLayer>("Loading");
        var status = loading.GetNode<Label>("Status");
        var renderer = GetNode<WorldRenderer>("WorldRenderer");
        var lighting = GetNode<WorldLighting>("Background/Sky");
        _inventory = GetNode<Inventory>("InventoryLayer/Inventory");
        var map = GetNode<WorldMap>("MapLayer/WorldMap");
        _player = GetNode<Player>("Player");
        var terrain = GetNode<TerrainCollision>("TerrainCollision");
        _camera = _player.GetNode<Camera2D>("Camera2D");
        try
        {
            var resources = await GameResources.LoadAsync(GetTree());
            if (!IsInstanceValid(this) || !IsInsideTree())
                return;

            var (sbg, bg, fg) = resources.Atlases;
            _player.ApplyAppearance(resources.Appearance);
            status.Text = "GAME_CREATING_WORLD";
            var world = await Task.Run(() => new World());
            if (!IsInstanceValid(this) || !IsInsideTree())
                return;

            _player.Position = new Vector2(world.Width / 2f, world.HorizonY - 5 * world.CellSize);
            _camera.LimitEnabled = true;
            _camera.LimitLeft = 0;
            _camera.LimitTop = 0;
            _camera.LimitRight = world.Width;
            _camera.LimitBottom = world.Height;
            _camera.ForceUpdateScroll();
            renderer.Initialize(world, sbg, bg, fg);
            lighting.Initialize(world, renderer, _player, resources.Clouds);

            // Initialize 只请求重绘，等首帧绘制完成再移除遮挡。
            if (DisplayServer.GetName() != "headless")
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            if (IsInstanceValid(loading) && loading.IsInsideTree())
            {
                _player.Initialize(world, terrain, lighting, resources.Dust);
                map.Initialize(world, _player);
                _inventory.Initialize(_player.Equip, resources.Items.CreateDefaultInventory(),
                    resources.Slot, resources.InventoryIcon);
                _world = world;
                loading.Hide();
            }
        }
        catch (Exception exception)
        {
            GD.PushError($"Failed to initialize the game. {exception}");
            if (IsInstanceValid(status))
                status.Text = "GAME_LOAD_FAILED";
        }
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

    public override void _PhysicsProcess(double delta)
    {
        if (_world == null)
            return;

        _inventory.ApplyPendingInput();
        if (_inventory.IsDragging)
        {
            ResetWorldInput();
            return;
        }

        // 同帧后续选格可能改变拖拽结果，等道具栏结算后再按点击顺序编辑。
        foreach (var (cell, button) in _pendingEdits)
        {
            if (button == MouseButton.Left)
                _world.AddLayer(cell.Y, cell.X, allowForeground: !_player.OverlapsCell(cell));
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
            return;
        }
        if (key.Keycode != Key.F10)
            return;

        // 固定时脱离玩家的变换，恢复跟随时回到玩家的局部原点。
        _camera.TopLevel = !_camera.TopLevel;
        _camera.Position = _camera.TopLevel
            ? new Vector2(_world.Width / 2f, _world.Height / 2f)
            : Vector2.Zero;
        _camera.ForceUpdateScroll();
        GetViewport().SetInputAsHandled();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_world == null || @event is not InputEventMouseButton { Pressed: true } click)
            return;

        if (click.CtrlPressed && click.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
        {
            float direction = click.ButtonIndex == MouseButton.WheelUp ? 1f : -1f;
            float steps = click.Factor > 0 ? click.Factor : 1f;
            float zoom = Mathf.Clamp(_camera.Zoom.X + direction * steps * _zoomStep, 1f, _maxZoom);
            _camera.Zoom = Vector2.One * zoom;
            _camera.ForceUpdateScroll();
            GetViewport().SetInputAsHandled();
            return;
        }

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
