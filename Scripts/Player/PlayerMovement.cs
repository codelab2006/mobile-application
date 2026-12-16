using Godot;

namespace GameApplication;

public sealed class PlayerMovement
{
    private readonly float _startSpeed = 50f;
    private readonly float _acceleration = 100f;
    private readonly float _damping = 17.260925f;
    private readonly float _gravity = 600f;
    private readonly float _jumpSpeedDelta = 360f;
    private readonly float _riseAcceleration = 900f;
    public float MaxSpeed { get; } = 800f;

    public Vector2 NextVelocity(Vector2 velocity, float direction, bool grounded, bool jump, bool rise, float dt)
    {
        float horizontal = HorizontalSpeed(velocity.X, direction, dt, grounded);
        float vertical = velocity.Y + _gravity * dt;
        if (grounded && (rise || jump))
            vertical -= _jumpSpeedDelta;
        if (rise)
            vertical -= _riseAcceleration * dt;

        return new Vector2(horizontal, Mathf.Clamp(vertical, -MaxSpeed, MaxSpeed));
    }

    public float RunRatio(float horizontalSpeed) =>
        Mathf.Clamp((Mathf.Abs(horizontalSpeed) - _startSpeed) / (MaxSpeed - _startSpeed), 0, 1);

    private float HorizontalSpeed(float speed, float direction, float dt, bool grounded)
    {
        if ((grounded && direction == 0) || speed * direction < 0)
        {
            speed *= Mathf.Exp(-_damping * dt);
            return Mathf.Abs(speed) < 1 ? 0 : speed;
        }

        if (speed == 0)
            return direction * _startSpeed;

        return Mathf.Clamp(speed + direction * _acceleration * dt, -MaxSpeed, MaxSpeed);
    }
}
