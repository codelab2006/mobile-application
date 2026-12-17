using System.Collections.Generic;
using Godot;

namespace GameApplication;

public readonly record struct InputButton
{
    private readonly Key _key;
    private readonly MouseButton _mouse;

    private InputButton(Key key, MouseButton mouse)
    {
        _key = key;
        _mouse = mouse;
    }

    public static InputButton? From(InputEvent input) => input switch
    {
        InputEventKey k => new(k.PhysicalKeycode != Key.None ? k.PhysicalKeycode : k.Keycode, default),
        InputEventMouseButton m => new(default, m.ButtonIndex),
        _ => null
    };
}

public sealed class PlayerInput
{
    private sealed class MovementAction(StringName name)
    {
        private readonly HashSet<InputButton> _sources = [];

        public bool Pressed => _sources.Count != 0;

        public bool Update(InputEvent input, InputButton button, InputScope scope)
        {
            if (!input.IsPressed())
                _sources.Remove(button);
            else if (GameInput.IsPressed(input, name, scope: scope))
                return _sources.Add(button);
            return false;
        }

        public void Reset() => _sources.Clear();
    }

    private readonly MovementAction _left = new(GameInput.MoveLeft);
    private readonly MovementAction _right = new(GameInput.MoveRight);
    private readonly MovementAction _jump = new(GameInput.Jump);
    private readonly MovementAction _rise = new(GameInput.Rise);
    private bool _jumpPending;

    public float Direction => (_right.Pressed ? 1 : 0) - (_left.Pressed ? 1 : 0);
    public bool Jump => _jump.Pressed;
    public bool Rise => _rise.Pressed;

    // 短按只保留到下一物理帧，长按则在每帧重新检查地面支撑。
    public bool ConsumeJump()
    {
        bool jump = _jumpPending || Jump;
        _jumpPending = false;
        return jump;
    }

    public void Update(InputEvent input, InputScope scope = default)
    {
        if (InputButton.From(input) is not { } button || input.IsEcho())
            return;
        _left.Update(input, button, scope);
        _right.Update(input, button, scope);
        _jumpPending |= _jump.Update(input, button, scope);
        _jumpPending |= _rise.Update(input, button, scope);
    }

    public void Reset()
    {
        _jumpPending = false;
        _left.Reset();
        _right.Reset();
        _jump.Reset();
        _rise.Reset();
    }
}
