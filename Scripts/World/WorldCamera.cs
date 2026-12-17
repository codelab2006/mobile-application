using Godot;

namespace GameApplication;

public partial class WorldCamera : Camera2D
{
    private World? _world;
    private InputScope _scope;
    private readonly float _zoomStep = 0.25f;
    private readonly float _maxZoom = 4f;

    public void Initialize(World world, InputScope scope = default)
    {
        _scope = scope;
        _world = world;
        LimitEnabled = true;
        LimitLeft = 0;
        LimitTop = 0;
        LimitRight = world.Width;
        LimitBottom = world.Height;
        ForceUpdateScroll();
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (_world == null || @event is not InputEventKey { Keycode: Key.F10, Pressed: true, Echo: false })
            return;

        // 固定时脱离玩家的变换，恢复跟随时回到玩家的局部原点。
        TopLevel = !TopLevel;
        Position = TopLevel
            ? new Vector2(_world.Width / 2f, _world.Height / 2f)
            : Vector2.Zero;
        ForceUpdateScroll();
        GetViewport().SetInputAsHandled();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_world == null || !@event.IsPressed())
            return;

        float steps = WheelInput.Steps(@event, GameInput.ZoomIn, GameInput.ZoomOut, scope: _scope);
        if (steps == 0)
            return;

        Zoom = Vector2.One * Mathf.Clamp(Zoom.X + steps * _zoomStep, 1f, _maxZoom);
        ForceUpdateScroll();
        GetViewport().SetInputAsHandled();
    }
}
