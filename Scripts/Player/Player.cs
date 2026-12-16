using System;
using Godot;

namespace GameApplication;

public partial class Player : CharacterBody2D
{
    private readonly PlayerMovement _movement = new();
    private PlayerVisual _visual = null!;
    private TorchLight _torchLight = null!;
    private Vector2 _lightOffset;
    private PlayerDust _dust = null!;
    private CollisionShape2D? _collider;
    private PlayerCollision _collision = null!;
    private World _world = null!;
    private bool _arrowHeld;
    private readonly ItemUsePlayback _playback = new();
    private Item? _equipped;

    public override void _Ready()
    {
        _visual = GetNodeOrNull<PlayerVisual>("Visual");
        _torchLight = GetNodeOrNull<TorchLight>("TorchLight");
        _dust = GetNodeOrNull<PlayerDust>("Dust");
        _collider = GetNodeOrNull<CollisionShape2D>("Collider");
        SetPhysicsProcess(false);
    }

    public void Initialize(World world, TerrainCollision terrain, Texture2D dustTexture)
    {
        if (_collider is not { Disabled: false, Shape: RectangleShape2D shape })
            throw new InvalidOperationException("Player/Collider requires an enabled RectangleShape2D");
        if (_visual == null || _torchLight == null || _dust == null)
            throw new InvalidOperationException("Missing Player Visual, TorchLight or Dust");
        _torchLight.ValidateTexture();
        _lightOffset = _torchLight.Position;
        _visual.ValidateParts();
        _world = world;
        _collision = new PlayerCollision(this, shape, terrain, world, _movement.MaxSpeed);
        _dust.Initialize(dustTexture);
    }

    public void ApplyAppearance(PlayerAppearance appearance)
    {
        _visual.ApplyAppearance(appearance);
    }

    public void Equip(Item? item)
    {
        _playback.Cancel();
        _equipped = item;
        _visual.Equip(item, _playback);
        _torchLight.SetLightSource(item as ILightSource);
    }

    public bool TryPlace(IPlaceable item, Vector2I cell)
    {
        var player = (Vector2I)(Position / _world.CellSize).Floor();
        return _world.Placement.TryPlace(item, cell, player, _visual.FlipH);
    }

    private void FaceTarget(Vector2 target)
    {
        if (Velocity.X == 0 && target.X != Position.X)
            _visual.FlipH = target.X < Position.X;
    }

    public bool TryUseItem(Vector2 target, ItemActionSlot slot)
    {
        var action = _equipped?.GetAction(slot);
        if (action == null || (_playback.Current != null && _playback.Current != action))
            return false;

        bool previous = _visual.FlipH;
        FaceTarget(target);
        if (_playback.Current != null)
            return true;

        if (!_playback.TryStart(action, UseContext(target)))
        {
            _visual.FlipH = previous;
            return false;
        }
        _visual.RefreshPose();
        return true;
    }

    public void HoldItem(Vector2 target, ItemActionSlot slot, bool clicked)
    {
        var action = _equipped?.GetAction(slot);
        if (action == null || !action.RepeatWhileHeld)
            return;

        if (!clicked && !TryUseItem(target, slot))
            return;
        if (_playback.Current == action)
            _playback.RequestUse(action, UseContext(target), held: true);
    }

    private ItemUseContext UseContext(Vector2 target) =>
        new(this, target, (Vector2I)(target / _world.CellSize).Floor());

    public override void _Process(double delta)
    {
        if (_world == null || !_torchLight.Enabled)
            return;

        _torchLight.Position = new Vector2(_visual.FlipH ? -_lightOffset.X : _lightOffset.X, _lightOffset.Y);
        _torchLight.UpdateLight(_world);
    }

    public bool OverlapsCell(Vector2I cell) => _collision.OverlapsCell(cell);

    public override void _PhysicsProcess(double delta)
    {
        UpdatePixelStep();
        _collision.UpdateTerrain();
        float dt = (float)delta;
        bool handChanged = _playback.Advance(dt);
        var previousFeet = _collision.Feet;
        if (_arrowHeld)
        {
            if (handChanged)
                _visual.RefreshPose();
            _dust.Advance(dt, previousFeet, previousFeet, 0, false);
            return;
        }

        bool wasGrounded = _collision.HasSupport();
        Velocity = _movement.NextVelocity(Velocity, Input.GetAxis("move_left", "move_right"),
            wasGrounded, Input.IsActionPressed("jump"), Input.IsActionPressed("rise"), dt);
        _collision.Move(wasGrounded, dt);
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
