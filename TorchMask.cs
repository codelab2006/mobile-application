using System;
using System.Collections.Generic;
using Godot;

namespace GameApplication;

public sealed class TorchMask
{
    private readonly Queue<(int Index, int Light)> _pending = new();
    private readonly int _wallDepth = 5;
    private byte[] _pixels = [];
    private bool[] _solid = [];
    private int _width;

    // 额外一圈用于八邻格访问。
    public static int WidthForRadius(int radius)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(radius);
        return checked(radius * 2 + 3);
    }

    // 复用缓冲区，返回值有效至下一次计算。
    public byte[] Build(World world, Vector2I center, int radius)
    {
        int width = WidthForRadius(radius);
        if (_width != width)
        {
            _width = width;
            _pixels = new byte[checked(width * width)];
            _solid = new bool[checked(width * width)];
        }

        var first = center - Vector2I.One * (width / 2);
        Array.Clear(_pixels);
        for (int y = 0; y < _width; y++)
            for (int x = 0; x < _width; x++)
                _solid[y * _width + x] = world.IsSolid(first.Y + y, first.X + x);

        // 步数仅限制传播范围。距离渐变由 PointLight2D 负责，遮罩只记录穿墙衰减。
        int source = _pixels.Length / 2;
        _pixels[source] = byte.MaxValue;
        _pending.Enqueue((source, byte.MaxValue));
        int loss = Mathf.CeilToInt(byte.MaxValue / (float)(_wallDepth + 1));
        for (int distance = 1; distance <= radius && _pending.Count > 0; distance++)
        {
            for (int remaining = _pending.Count; remaining > 0; remaining--)
                VisitNeighbors(_pending.Dequeue(), loss);
        }
        _pending.Clear();
        return _pixels;
    }

    private void VisitNeighbors((int Index, int Light) path, int loss)
    {
        int index = path.Index;
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                int next = index + dy * _width + dx;
                int light = path.Light - (_solid[next] ? loss : 0);
                if (light <= _pixels[next])
                    continue;

                // 斜向跨过封闭墙角时必须经过实体格，避免漏算墙厚。
                if (dx != 0 && dy != 0 && !_solid[index] && !_solid[next] &&
                    (_solid[index + dx] || _solid[index + dy * _width]))
                    continue;

                _pixels[next] = (byte)light;
                _pending.Enqueue((next, light));
            }
        }
    }
}
