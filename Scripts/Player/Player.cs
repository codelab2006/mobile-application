using System;
using Godot;

namespace GameApplication;

public partial class Player : CharacterBody2D
{
    private readonly PlayerMovement _movement = new();
    private PlayerVisual _visual = null!;
    private ItemLight _handLight = null!;
    private Vector2 _lightOffset;
    private PlayerDust _dust = null!;
    private CollisionShape2D? _collider;
    private PlayerCollision _collision = null!;
    private World _world = null!;
    private bool _arrowHeld;
    private InventorySlots? _slots;
    private PlayerItemUse _itemUse = null!;

    public bool FacingLeft { get; private set; }

    public override void _Ready()
    {
        _visual = GetNodeOrNull<PlayerVisual>("Visual");
        _handLight = GetNodeOrNull<ItemLight>("TorchLight");
        _dust = GetNodeOrNull<PlayerDust>("Dust");
        _collider = GetNodeOrNull<CollisionShape2D>("Collider");
        SetPhysicsProcess(false);
    }

    public void Initialize(World world, TerrainCollision terrain, Texture2D dustTexture)
    {
        if (_collider is not { Disabled: false, Shape: RectangleShape2D shape })
            throw new InvalidOperationException("Player/Collider requires an enabled RectangleShape2D");
        if (_visual == null || _handLight == null || _dust == null)
            throw new InvalidOperationException("Missing Player Visual, TorchLight or Dust");
        _handLight.ValidateTexture();
        _lightOffset = _handLight.Position;
        _visual.ValidateParts();
        _world = world;
        _itemUse = new PlayerItemUse(this, _visual, _handLight, world.CellSize);
        _collision = new PlayerCollision(this, shape, terrain, world, _movement.MaxSpeed);
        _dust.Initialize(dustTexture);
    }

    public void ApplyAppearance(PlayerAppearance appearance)
    {
        _visual.ApplyAppearance(appearance);
    }

    public void ValidateEquipment(Item? item) => _handLight.ValidateSource(item as ILightSource);

    public void BindInventory(InventorySlots slots)
    {
        if (_slots != null)
            throw new InvalidOperationException("Player inventory already bound");
        slots.BindEquipment(_itemUse.Equip);
        _slots = slots;
    }

    // 绑定背包后，动作回调中的换装也必须同步当前快捷格。
    public void Equip(Item? item)
    {
        if (_slots == null)
            _itemUse.Equip(item);
        else
            _slots.SetItem(0, _slots.Selected, item);
    }

    public bool TryPlace(IPlaceable item, Vector2I cell)
    {
        var player = (Vector2I)(Position / _world.CellSize).Floor();
        return _world.Placement.TryPlace(item, cell, player, FacingLeft);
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

    public bool TryUseItem(Vector2 target, ItemActionSlot slot) => _itemUse.TryUse(target, slot);

    public void HoldItem(Vector2 target, ItemActionSlot slot, bool clicked) => _itemUse.Hold(target, slot, clicked);

    public override void _Process(double delta)
    {
        if (_world == null || !_handLight.Enabled)
            return;

        _handLight.Position = new Vector2(FacingLeft ? -_lightOffset.X : _lightOffset.X, _lightOffset.Y);
        _handLight.UpdateLight(_world);
    }

    public bool OverlapsCell(Vector2I cell) => _collision.OverlapsCell(cell);

    public override void _PhysicsProcess(double delta)
    {
        float direction = Input.GetAxis("move_left", "move_right");
        UpdatePixelStep();
        _collision.UpdateTerrain();
        float dt = (float)delta;
        bool handChanged = _itemUse.Advance(dt);
        var previousFeet = _collision.Feet;
        if (_arrowHeld)
        {
            if (handChanged)
                _visual.RefreshPose();
            _dust.Advance(dt, previousFeet, previousFeet, 0, false);
            return;
        }

        bool wasGrounded = _collision.HasSupport();
        Velocity = _movement.NextVelocity(Velocity, direction,
            wasGrounded, Input.IsActionPressed("jump"), Input.IsActionPressed("rise"), dt);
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
