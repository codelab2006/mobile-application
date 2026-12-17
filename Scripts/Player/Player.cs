using System;
using Godot;

namespace GameApplication;

public partial class Player : CharacterBody2D
{
    private readonly PlayerInput _input = new();
    private readonly PlayerMovement _movement = new();
    private PlayerVisual _visual = null!;
    private ItemLight _handLight = null!;
    private Vector2 _lightOffset;
    private PlayerDust _dust = null!;
    private CollisionShape2D? _collider;
    private PlayerCollision _collision = null!;
    private World _world = null!;
    private bool _arrowHeld;
    private InputScope _scope;
    private InventorySlots? _slots;
    private PlayerActionRules _rules = null!;
    private PlayerItemUse _itemUse = null!;

    public bool CanUseItem => _rules?.CanUseItem == true;

    public TerrainEditor Terrain { get; private set; } = null!;
    public bool FacingLeft { get; private set; }

    public override void _Ready()
    {
        _visual = GetNodeOrNull<PlayerVisual>("Visual");
        _handLight = GetNodeOrNull<ItemLight>("TorchLight");
        _dust = GetNodeOrNull<PlayerDust>("Dust");
        _collider = GetNodeOrNull<CollisionShape2D>("Collider");
        SetPhysicsProcess(false);
    }

    public void Initialize(World world, TerrainCollision terrain, Texture2D dustTexture, Func<bool>? isEditing = null,
        InputScope scope = default)
    {
        if (_collider is not { Disabled: false, Shape: RectangleShape2D shape })
            throw new InvalidOperationException("Player/Collider requires an enabled RectangleShape2D");
        if (_visual == null || _handLight == null || _dust == null)
            throw new InvalidOperationException("Missing Player Visual, TorchLight or Dust");
        _handLight.ValidateTexture();
        _lightOffset = _handLight.Position;
        _visual.ValidateParts();
        _scope = scope;
        _world = world;
        _rules = new PlayerActionRules(this, world, () => _slots, isEditing);
        _itemUse = new PlayerItemUse(this, _visual, _handLight, world.CellSize);
        _collision = new PlayerCollision(this, shape, terrain, world, _movement.MaxSpeed);
        Terrain = new TerrainEditor(world, OverlapsCell, () => _rules.CanAct);
        _dust.Initialize(dustTexture);
    }

    public void ApplyAppearance(PlayerAppearance appearance)
    {
        _visual.ApplyAppearance(appearance);
    }

    public void ValidateEquipment(Item? item)
    {
        item?.ValidateDisplay();
        _handLight.ValidateSource(item as ILightSource, _world.CellSize);
    }

    public void BindInventory(InventorySlots slots)
    {
        if (_slots != null)
            throw new InvalidOperationException("Player inventory already bound");
        // 首次同步装备时，信号回调也必须经过同一个背包的提交保护。
        _slots = slots;
        try
        {
            slots.BindEquipment(_itemUse.Equip);
        }
        catch
        {
            _slots = null;
            throw;
        }
    }

    // 绑定背包后，动作回调中的换装也必须同步当前快捷格。
    public void Equip(Item? item)
    {
        if (_slots == null)
            _itemUse.Equip(item);
        else
            _slots.SetItem(0, _slots.Selected, item);
    }

    public bool TryPlace(IPlaceable item, Vector2I cell, Action? onCommitted = null, Func<bool>? canCommit = null) =>
        _rules?.TryPlace(item, cell, onCommitted, canCommit) == true;

    public void BindWorldInput(WorldInput input, Inventory inventory)
    {
        // 只有已按普通模式入队的点击走此入口。公开操作及长按始终使用实时模式。
        var clickRules = new PlayerActionRules(this, _world, () => _slots);
        input.Initialize(_world, this, inventory, (target, slot) => _itemUse.TryUse(target, slot, clickRules), _scope);
    }

    public void FaceTarget(Vector2 target)
    {
        if (Velocity.X != 0 || target.X == Position.X)
            return;

        SetFacing(target.X < Position.X);
    }

    private void SetFacing(bool left)
    {
        FacingLeft = left;
        _visual.FlipH = left;
    }

    public bool IsUsingItem => _itemUse?.IsPlaying == true;

    // 返回本次使用是否提交。提交后的通知可能已经换装并取消动画。
    public bool TryUseItem(Vector2 target, ItemActionSlot slot) => CanUseItem && _itemUse.TryUse(target, slot);

    public void HoldItem(Vector2 target, ItemActionSlot slot, bool clicked)
    {
        if (CanUseItem)
            _itemUse.Hold(target, slot, clicked);
    }

    public void StopRepeating() => _itemUse?.StopRepeating();

    public override void _Process(double delta)
    {
        if (_world == null || !_handLight.Enabled)
            return;

        _handLight.Position = new Vector2(FacingLeft ? -_lightOffset.X : _lightOffset.X, _lightOffset.Y);
        _handLight.UpdateLight(_world);
    }

    public bool OverlapsCell(Vector2I cell) => _collision.OverlapsCell(cell);

    public override void _Input(InputEvent @event)
    {
        if (_world != null)
            _input.Update(@event, _scope);
    }

    public override void _Notification(int what)
    {
        // 临时离树仍保留装备同步，只有销毁时才释放背包持有的接收方。
        if (what == NotificationPredelete && _slots != null)
        {
            _slots.UnbindEquipment(_itemUse.Equip);
            _slots = null;
        }
        if (GameInput.CancelsInput(what))
        {
            _input.Reset();
            StopRepeating();
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        UpdatePixelStep();
        float dt = (float)delta;
        // 完成回调可能在提交地形变化后抛出异常，仍需结算碰撞并刷新动作姿势。
        bool handChanged = true;
        try
        {
            handChanged = _itemUse.Advance(dt);
        }
        finally
        {
            if (_rules.CanContinuePhysics)
                UpdateMovement(_input.Direction, dt, handChanged);
            else if (handChanged && IsInstanceValid(_visual))
                _visual.RefreshPose();
        }
    }

    private void UpdateMovement(float direction, float dt, bool handChanged)
    {
        // 完成回调可能移除脚下支撑，碰撞体必须反映本帧最终地形。
        _collision.UpdateTerrain();
        var previousFeet = _collision.Feet;
        bool jump = _input.ConsumeJump();
        if (_arrowHeld)
        {
            if (handChanged)
                _visual.RefreshPose();
            _dust.Advance(dt, previousFeet, previousFeet, 0, false);
            return;
        }

        bool wasGrounded = _collision.HasSupport();
        Velocity = _movement.NextVelocity(Velocity, direction,
            wasGrounded, jump, _input.Rise, dt);
        _collision.Move(wasGrounded, dt);
        // 顶墙时即使按住移动键，水平速度也可能为零，此时保留点击朝向。
        if (Velocity.X != 0 && direction != 0)
            SetFacing(direction < 0);
        _dust.Advance(dt, previousFeet, _collision.Feet, Mathf.Abs(Velocity.X),
            wasGrounded && IsOnFloor());
        float ratio = _movement.RunRatio(Velocity.X);
        _visual.UpdatePose(IsOnFloor(), Velocity.X, ratio, dt, handChanged);
    }

    private void UpdatePixelStep()
    {
        bool left = Input.IsKeyPressed(Key.Left);
        bool right = Input.IsKeyPressed(Key.Right);
        bool up = Input.IsKeyPressed(Key.Up);
        bool down = Input.IsKeyPressed(Key.Down);
        if (!left && !right && !up && !down)
        {
            _arrowHeld = false;
            return;
        }
        if (_arrowHeld)
            return;

        _arrowHeld = true;
        Velocity = Vector2.Zero;
        var offset = new Vector2((right ? 1 : 0) - (left ? 1 : 0), (down ? 1 : 0) - (up ? 1 : 0));
        // 调试微调允许进入地块，仅限制碰撞体不能越出世界边界。
        _collision.StepPixel(offset);
    }
}
