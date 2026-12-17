using Godot;

namespace GameApplication;

public sealed class PlayerCollision
{
    private readonly CharacterBody2D _body;
    private readonly RectangleShape2D _shape;
    private readonly TerrainCollision _terrain;
    private readonly World _world;
    private Vector2 _lastPhysicsPosition;
    private int _terrainRevision;
    private bool _lastMoveGrounded;

    public Vector2 Feet => _body.GlobalPosition + Vector2.Down * (_shape.Size.Y / 2);

    public PlayerCollision(CharacterBody2D body, RectangleShape2D shape, TerrainCollision terrain,
        World world, float maxSpeed)
    {
        _body = body;
        _shape = shape;
        _terrain = terrain;
        _world = world;
        float travel = maxSpeed / Engine.PhysicsTicksPerSecond;
        var reach = new Vector2(travel, Mathf.Max(travel, world.CellSize) + body.FloorSnapLength);
        var extent = shape.Size / 2 + reach + Vector2.One * body.SafeMargin;
        terrain.Initialize(world.CellSize, (Vector2I)(extent / world.CellSize).Ceil());
    }

    public void UpdateTerrain() => _terrain.UpdateAround(_world, _body.Position);

    public bool OverlapsCell(Vector2I cell)
    {
        var bounds = new Rect2(_body.Position - _shape.Size / 2, _shape.Size);
        return bounds.Intersects(_world.CellBounds(cell));
    }

    public void StepPixel(Vector2 offset)
    {
        var half = _shape.Size / 2;
        _body.Position = (_body.Position + offset).Clamp(half, new Vector2(_world.Width, _world.Height) - half);
    }

    public bool HasSupport()
    {
        // 重挂会清空引擎的接地标记。只允许上次实际接地的角色重新探测支撑。
        if (!_lastMoveGrounded)
            return false;
        if (_body.IsOnFloor() && _lastPhysicsPosition == _body.GlobalPosition && _terrainRevision == _world.Revision)
            return true;

        return _body.TestMove(_body.GlobalTransform, Vector2.Down * _body.SafeMargin * 2);
    }

    public void Move(bool wasGrounded, float dt)
    {
        float horizontal = _body.Velocity.X;
        bool walking = wasGrounded && _body.Velocity.Y >= 0 && horizontal != 0;
        var forward = new Vector2(horizontal * dt, 0);
        bool steppedUp = walking && _body.TestMove(_body.GlobalTransform, forward) && CanStepUp(forward);
        if (steppedUp)
        {
            _body.Position += Vector2.Up * _world.CellSize;
            // 先水平跨过棱角，避免重力使角色撞到台阶侧面。
            _body.Velocity = new Vector2(horizontal, 0);
        }

        _body.MoveAndSlide();
        if (steppedUp && !_body.IsOnFloor())
        {
            // 恰好落在棱角时，沿前进方向补足安全边距，让脚底与台阶接触。
            _body.MoveAndCollide(Vector2.Right * Mathf.Sign(horizontal) * _body.SafeMargin);
            _body.ApplyFloorSnap();
        }
        if (_body.IsOnWall() && horizontal * _body.GetWallNormal().X < 0)
        {
            // 安全边距可能使角色在真正跨过台阶前一帧就触墙，保留速度到下一帧。
            var probe = forward + Vector2.Right * Mathf.Sign(horizontal) * _body.SafeMargin;
            bool approachingStep = walking && _body.IsOnFloor() && CanStepUp(probe);
            _body.Velocity = new Vector2(approachingStep ? horizontal : 0, _body.Velocity.Y);
        }
        if (_body.IsOnCeiling() && _body.Velocity.Y < 0)
            _body.Velocity = new Vector2(_body.Velocity.X, 0);

        _lastMoveGrounded = _body.IsOnFloor();
        _lastPhysicsPosition = _body.GlobalPosition;
        _terrainRevision = _world.Revision;
    }

    private bool CanStepUp(Vector2 forward)
    {
        var up = Vector2.Up * _world.CellSize;
        return !_body.TestMove(_body.GlobalTransform, up)
            && !_body.TestMove(_body.GlobalTransform.Translated(up), forward);
    }
}
