using System;
using Godot;

namespace GameApplication;

public partial class PlayerDust : Node2D
{
    private readonly float _minimumSpeed = 240f;
    private readonly float _spacing = 10f;
    private readonly Puff[] _puffs = new Puff[64];
    private float _distance;
    private Texture2D _texture = null!;

    private struct Puff
    {
        public Vector2 Position;
        public Vector2 Velocity;
        public float Size;
        public float Lifetime;
        public float Age;
    }

#if TOOLS
    public int CountActivePuffs() => Array.FindAll(_puffs, puff => puff.Age < puff.Lifetime).Length;
#endif

    public void Initialize(Texture2D texture)
    {
        _texture = texture;
    }

    public void Advance(float seconds, Vector2 previousFeet, Vector2 feet, float speed, bool grounded)
    {
        bool redraw = false;
        foreach (ref var puff in _puffs.AsSpan())
        {
            if (puff.Age >= puff.Lifetime)
                continue;
            puff.Age += seconds;
            redraw = true;
        }
        if (redraw)
            QueueRedraw();

        float distance = Mathf.Abs(feet.X - previousFeet.X);
        if (!grounded || speed < _minimumSpeed || distance < 0.01f)
        {
            _distance = 0;
            return;
        }

        float direction = Mathf.Sign(feet.X - previousFeet.X);
        for (float offset = _spacing - _distance; offset <= distance; offset += _spacing)
        {
            var origin = previousFeet.Lerp(feet, offset / distance);
            origin.X -= direction * 7;
            EmitPuff(origin, direction);
            EmitPuff(origin, direction);
            QueueRedraw();
        }
        _distance = (_distance + distance) % _spacing;
    }

    private void EmitPuff(Vector2 origin, float direction)
    {
        _puffs[FindSlot()] = new Puff
        {
            Position = origin + new Vector2(Range(-3, 3), Range(-3, -1)),
            Velocity = new Vector2(-direction * Range(12, 34), Range(-32, -14)),
            Lifetime = Range(0.5f, 0.75f),
            Size = Range(12, 20)
        };
    }

    private int FindSlot()
    {
        int oldest = 0;
        for (int i = 0; i < _puffs.Length; i++)
        {
            if (_puffs[i].Age >= _puffs[i].Lifetime)
                return i;
            if (_puffs[i].Age > _puffs[oldest].Age)
                oldest = i;
        }
        return oldest;
    }

    private static float Range(float min, float max) => (float)GD.RandRange((double)min, max);

    public override void _Draw()
    {
        foreach (var puff in _puffs)
        {
            if (puff.Age >= puff.Lifetime)
                continue;

            float progress = puff.Age / puff.Lifetime;
            float alpha = 0.55f * (1 - progress) * (1 - progress);
            var size = Vector2.One * puff.Size * (1 + progress * 1.6f);
            // 对指数衰减的速度积分，粒子生成后留在世界坐标中。
            var center = puff.Position + puff.Velocity * ((1 - Mathf.Exp(-3 * puff.Age)) / 3);
            DrawTextureRect(_texture, new Rect2(ToLocal(center) - size / 2, size), false, new Color(1, 1, 1, alpha));
        }
    }
}
