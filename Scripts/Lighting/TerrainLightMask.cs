using System;
using System.Collections.Generic;
using Godot;

namespace GameApplication;

public sealed class TerrainLightMask
{
    private readonly Queue<(int Index, int Walls)> _pending = new();
    private byte[] _pixels = [];
    private bool[] _solid = [];
    private int _width;

    // 限制单灯两块常驻格缓存合计不超过 8 MiB，保留边缘保护格。
    private static readonly int MaxRadius = (2048 - 3) / 2;

    public static int RadiusInCells(float radius, int cellSize)
    {
        float cells = radius / cellSize;
        if (!float.IsFinite(cells) || cells <= 0 || cells > MaxRadius)
            throw new ArgumentOutOfRangeException(nameof(radius));
        return Mathf.CeilToInt(cells);
    }

    // 额外一圈用于八邻格访问。
    public static int WidthForRadius(int radius)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(radius);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(radius, MaxRadius);
        return radius * 2 + 3;
    }

    // 复用缓冲区，返回值有效至下一次计算。
    public byte[] Build(World world, Vector2I center, int radius, int wallDepth)
    {
        if (wallDepth < 0 || wallDepth >= byte.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(wallDepth));
        int width = WidthForRadius(radius);
        if (_width != width)
        {
            var pixels = new byte[width * width];
            var solid = new bool[width * width];
            _pixels = pixels;
            _solid = solid;
            _width = width;
        }

        var first = center - Vector2I.One * (width / 2);
        Array.Clear(_pixels);
        for (int y = 0; y < _width; y++)
            for (int x = 0; x < _width; x++)
                _solid[y * _width + x] = world.IsSolid(first.Y + y, first.X + x);

        // 步数仅限制传播范围。距离渐变由 PointLight2D 负责，遮罩只记录穿墙衰减。
        int source = _pixels.Length / 2;
        _pixels[source] = byte.MaxValue;
        _pending.Enqueue((source, 0));
        // 保留原有逐格向上取整的衰减。若取整会导致提前熄灭，则按累计墙厚取整。
        float loss = byte.MaxValue / (float)(wallDepth + 1);
        if (Mathf.Ceil(loss) * wallDepth < byte.MaxValue)
            loss = Mathf.Ceil(loss);
        for (int distance = 1; distance <= radius && _pending.Count > 0; distance++)
        {
            for (int remaining = _pending.Count; remaining > 0; remaining--)
                VisitNeighbors(_pending.Dequeue(), loss, wallDepth);
        }
        _pending.Clear();
        return _pixels;
    }

    private void VisitNeighbors((int Index, int Walls) path, float loss, int wallDepth)
    {
        int index = path.Index;
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                int next = index + dy * _width + dx;
                int walls = path.Walls + (_solid[next] ? 1 : 0);
                if (walls > wallDepth)
                    continue;
                int light = byte.MaxValue - (int)(walls * loss);
                if (light <= _pixels[next])
                    continue;

                // 斜向跨过封闭墙角时必须经过实体格，避免漏算墙厚。
                if (dx != 0 && dy != 0 && !_solid[index] && !_solid[next] &&
                    (_solid[index + dx] || _solid[index + dy * _width]))
                    continue;

                _pixels[next] = (byte)light;
                _pending.Enqueue((next, walls));
            }
        }
    }
}
