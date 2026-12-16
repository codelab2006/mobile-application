using Godot;

namespace GameApplication;

public partial class Player : CharacterBody2D
{
    private readonly float _startSpeed = 50f;
    private readonly float _acceleration = 100f;
    private readonly float _damping = 17.260925f;
    private readonly float _gravity = 600f;
    private readonly float _jumpSpeed = 360f;
    private readonly float _riseAcceleration = 900f;
    private readonly float _maxSpeed = 800f;

    private PlayerVisual _visual = null!;
    private TorchLight _torchLight = null!;
    private PlayerDust _dust = null!;
    private RectangleShape2D _shape = null!;
    private TerrainCollision _terrain = null!;
    private WorldLighting _lighting = null!;
    private World _world = null!;
    private bool _arrowHeld;

    public override void _Ready()
    {
        _visual = GetNode<PlayerVisual>("Visual");
        _torchLight = GetNode<TorchLight>("TorchLight");
        _dust = GetNode<PlayerDust>("Dust");
        _shape = (RectangleShape2D)GetNode<CollisionShape2D>("Collider").Shape;
        SetPhysicsProcess(false);
    }

    public void Initialize(World world, TerrainCollision terrain, WorldLighting lighting, Texture2D dustTexture)
    {
        _world = world;
        _terrain = terrain;
        _lighting = lighting;
        _terrain.Initialize(world.CellSize);
        _dust.Initialize(dustTexture);
        SetPhysicsProcess(true);
    }

    public void ApplyAppearance(PlayerAppearance appearance)
    {
        _visual.ApplyAppearance(appearance);
    }

    public void Equip(Item? item)
    {
        _visual.Equip(item);
        _torchLight.SetLightSource(item as ILightSource);
    }

    public void UseItem(Vector2 target)
    {
        if (!_visual.CanUseItem)
            return;

        if (Velocity.X == 0 && target.X != Position.X)
            _visual.FlipH = target.X < Position.X;
        _visual.StartItemUse();
    }

    public override void _Process(double delta)
    {
        if (_world != null)
            _torchLight.UpdateLight(_world, _visual.FlipH, _lighting);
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
        var feetOffset = Vector2.Down * (_shape.Size.Y / 2);
        var previousFeet = GlobalPosition + feetOffset;
        if (_arrowHeld)
        {
            _dust.Advance(dt, previousFeet, previousFeet, 0, false);
            return;
        }

        bool wasGrounded = IsOnFloor();
        float direction = Input.GetAxis("move_left", "move_right");
        float horizontal = UpdateHorizontalSpeed(direction, dt);
        float vertical = Velocity.Y + _gravity * dt;
        bool rising = Input.IsActionPressed("rise");
        if (IsOnFloor() && (rising || Input.IsActionPressed("jump")))
            vertical -= _jumpSpeed;
        if (rising)
            vertical -= _riseAcceleration * dt;

        Velocity = new Vector2(horizontal, Mathf.Clamp(vertical, -_maxSpeed, _maxSpeed));
        bool walking = IsOnFloor() && vertical >= 0 && horizontal != 0;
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

        _dust.Advance(dt, previousFeet, GlobalPosition + feetOffset, Mathf.Abs(Velocity.X),
            wasGrounded && IsOnFloor());
        float ratio = Mathf.Clamp((Mathf.Abs(Velocity.X) - _startSpeed) / (_maxSpeed - _startSpeed), 0, 1);
        _visual.UpdatePose(IsOnFloor(), Velocity.X, ratio, dt);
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

    private float UpdateHorizontalSpeed(float direction, float dt)
    {
        float speed = Velocity.X;
        if ((IsOnFloor() && direction == 0) || speed * direction < 0)
        {
            speed *= Mathf.Exp(-_damping * dt);
            return Mathf.Abs(speed) < 1 ? 0 : speed;
        }

        if (speed == 0)
            return direction * _startSpeed;

        return Mathf.Clamp(speed + direction * _acceleration * dt, -_maxSpeed, _maxSpeed);
    }

    private bool CanStepUp(Vector2 forward)
    {
        var up = Vector2.Up * _world.CellSize;
        return !TestMove(GlobalTransform, up) && !TestMove(GlobalTransform.Translated(up), forward);
    }
}
