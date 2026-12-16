using Godot;

namespace GameApplication;

public partial class Player : CharacterBody2D
{
    private readonly PlayerMovement _movement = new();
    private Vector2 _lastPhysicsPosition;
    private PlayerVisual _visual = null!;
    private TorchLight _torchLight = null!;
    private PlayerDust _dust = null!;
    private RectangleShape2D _shape = null!;
    private TerrainCollision _terrain = null!;
    private World _world = null!;
    private bool _arrowHeld;
    private int _terrainRevision;
    private readonly ItemUsePlayback _playback = new();
    private ItemUseAction? _action;

    public override void _Ready()
    {
        _visual = GetNode<PlayerVisual>("Visual");
        _torchLight = GetNode<TorchLight>("TorchLight");
        _dust = GetNode<PlayerDust>("Dust");
        _shape = (RectangleShape2D)GetNode<CollisionShape2D>("Collider").Shape;
        SetPhysicsProcess(false);
    }

    public void Initialize(World world, TerrainCollision terrain, Texture2D dustTexture)
    {
        _world = world;
        _terrain = terrain;
        _terrain.Initialize(world.CellSize);
        _dust.Initialize(dustTexture);
    }

    public void ApplyAppearance(PlayerAppearance appearance)
    {
        _visual.ApplyAppearance(appearance);
    }

    public void Equip(Item? item)
    {
        _playback.Cancel();
        _action = item?.UseAction;
        _visual.Equip(item, _playback);
        _torchLight.SetLightSource(item as ILightSource);
    }

    public void UseItem(Vector2 target)
    {
        if (_action == null)
            return;

        if (Velocity.X == 0 && target.X != Position.X)
            _visual.FlipH = target.X < Position.X;
        var cell = (Vector2I)(target / _world.CellSize).Floor();
        if (_playback.TryStart(_action, new ItemUseContext(this, target, cell)))
            _visual.RefreshPose();
    }

    public override void _Process(double delta)
    {
        if (_world != null)
            _torchLight.UpdateLight(_world, _visual.FlipH);
    }

    public bool OverlapsCell(Vector2I cell)
    {
        var bounds = new Rect2(Position - _shape.Size / 2, _shape.Size);
        return bounds.Intersects(new Rect2(cell * _world.CellSize, Vector2.One * _world.CellSize));
    }

    public override void _PhysicsProcess(double delta)
    {
        UpdatePixelStep();
        _terrain.UpdateAround(_world, Position);
        float dt = (float)delta;
        bool handChanged = _playback.Advance(dt);
        var feetOffset = Vector2.Down * (_shape.Size.Y / 2);
        var previousFeet = GlobalPosition + feetOffset;
        if (_arrowHeld)
        {
            if (handChanged)
                _visual.RefreshPose();
            _dust.Advance(dt, previousFeet, previousFeet, 0, false);
            return;
        }

        bool wasGrounded = HasSupport();
        Velocity = _movement.NextVelocity(Velocity, Input.GetAxis("move_left", "move_right"),
            wasGrounded, Input.IsActionPressed("jump"), Input.IsActionPressed("rise"), dt);
        float horizontal = Velocity.X;
        bool walking = wasGrounded && Velocity.Y >= 0 && horizontal != 0;
        var forward = new Vector2(horizontal * dt, 0);
        bool steppedUp = walking && TestMove(GlobalTransform, forward) && CanStepUp(forward);
        if (steppedUp)
        {
            Position += Vector2.Up * _world.CellSize;
            // 先水平跨过棱角，避免重力使角色撞到台阶侧面。
            Velocity = new Vector2(horizontal, 0);
        }

        MoveAndSlide();
        if (steppedUp && !IsOnFloor())
        {
            // 恰好落在棱角时，沿前进方向补足安全边距，让脚底与台阶接触。
            MoveAndCollide(Vector2.Right * Mathf.Sign(horizontal) * SafeMargin);
            ApplyFloorSnap();
        }
        if (IsOnWall() && horizontal * GetWallNormal().X < 0)
        {
            // 安全边距可能使角色在真正跨过台阶前一帧就触墙，保留速度到下一帧。
            var probe = forward + Vector2.Right * Mathf.Sign(horizontal) * SafeMargin;
            bool approachingStep = walking && IsOnFloor() && CanStepUp(probe);
            Velocity = new Vector2(approachingStep ? horizontal : 0, Velocity.Y);
        }
        if (IsOnCeiling() && Velocity.Y < 0)
            Velocity = new Vector2(Velocity.X, 0);

        _lastPhysicsPosition = GlobalPosition;
        _dust.Advance(dt, previousFeet, GlobalPosition + feetOffset, Mathf.Abs(Velocity.X),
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
        var halfSize = _shape.Size / 2;
        Position = (Position + offset).Clamp(halfSize, new Vector2(_world.Width, _world.Height) - halfSize);
    }

    private bool HasSupport()
    {
        // 直接微调、传送或编辑地形后，上一帧的接地结果可能失效。
        if (_lastPhysicsPosition == GlobalPosition && _terrainRevision == _world.Revision)
            return IsOnFloor();

        _terrainRevision = _world.Revision;
        return TestMove(GlobalTransform, Vector2.Down * FloorSnapLength);
    }

    private bool CanStepUp(Vector2 forward)
    {
        var up = Vector2.Up * _world.CellSize;
        return !TestMove(GlobalTransform, up) && !TestMove(GlobalTransform.Translated(up), forward);
    }
}
