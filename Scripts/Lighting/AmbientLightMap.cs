using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Godot;

namespace GameApplication;

public sealed class AmbientLightMap
{
    private readonly float _surface = 0.8f;
    private readonly float _minimum = 0.02f;
    private readonly Queue<int> _pending = new();
    private float[] _intensity = [];
    private float[] _decay = [];
    private byte[] _pixels = [];
    private Rect2I _bounds;
    private int _revision = -1;
    private ImageTexture? _texture;

    public void Update(World world, Rect2 view, ShaderMaterial material)
    {
        // 按最慢的背景墙衰减预留传播范围，视口之外的光源也能照进画面。
        int reach = Mathf.CeilToInt(Mathf.Log(_minimum / _surface) / Mathf.Log(TerrainMaterials.WallDecay));
        var start = world.PositionToCell(view.Position);
        var size = (Vector2I)(view.Size / world.CellSize).Ceil() + Vector2I.One;
        var required = new Rect2I(start, size).Grow(reach + 1);
        if (_bounds.Encloses(required) && !world.HasChangesSince(_bounds, _revision))
        {
            _revision = world.Revision;
            return;
        }

        // 多缓存八格，避免镜头每移动一格就重新传播。
        _bounds = required.Grow(8);
        _revision = -1;
        int width = _bounds.Size.X;
        int height = _bounds.Size.Y;
        int count = width * height;
        if (_intensity.Length != count)
        {
            _intensity = new float[count];
            _decay = new float[count];
            _pixels = new byte[count * sizeof(ushort)];
        }

        InitializeSources(world);
        Propagate(width, height);

        // 光强先平方再做双线性采样，昼夜系数在着色器中独立更新。
        var pixels = MemoryMarshal.Cast<byte, Half>(_pixels.AsSpan());
        for (int i = 0; i < count; i++)
            pixels[i] = (Half)(_intensity[i] * _intensity[i]);

        using var image = Image.CreateFromData(width, height, false, Image.Format.Rh, _pixels);
        if (_texture == null)
        {
            _texture = ImageTexture.CreateFromImage(image);
            material.SetShaderParameter("light_map", _texture);
        }
        else if (_texture.GetSize() != _bounds.Size)
            _texture.SetImage(image);
        else
            _texture.Update(image);

        var origin = world.CellToPosition(_bounds.Position);
        material.SetShaderParameter("map_rect", new Vector4(origin.X, origin.Y, width * world.CellSize, height * world.CellSize));
        _revision = world.Revision;
    }

    private static bool IsAir(World world, int row, int column)
    {
        return world.Contains(row, column) && !world.HasTerrain(row, column);
    }

    private void InitializeSources(World world)
    {
        int index = 0;
        for (int y = _bounds.Position.Y; y < _bounds.End.Y; y++)
        {
            for (int x = _bounds.Position.X; x < _bounds.End.X; x++, index++)
            {
                // 光照缓存会跨出世界边界，越界格既不发光也不传光。
                if (!world.Contains(y, x))
                {
                    _intensity[index] = 0;
                    _decay[index] = 0;
                    continue;
                }

                if (!world.HasTerrain(y, x))
                {
                    _intensity[index] = 1;
                    _decay[index] = 0;
                    continue;
                }

                _decay[index] = TerrainMaterials.Top(world[y, x]).AmbientDecay;
                bool exposed = IsAir(world, y - 1, x) || IsAir(world, y + 1, x)
                    || IsAir(world, y, x - 1) || IsAir(world, y, x + 1);
                _intensity[index] = exposed ? _surface : 0;
                if (exposed)
                    _pending.Enqueue(index);
            }
        }
    }

    private void Propagate(int width, int height)
    {
        while (_pending.TryDequeue(out int index))
        {
            float next = Math.Max(_minimum, _intensity[index] * _decay[index]);
            int x = index % width;
            int y = index / width;
            for (int row = Math.Max(0, y - 1); row <= Math.Min(height - 1, y + 1); row++)
            {
                for (int col = Math.Max(0, x - 1); col <= Math.Min(width - 1, x + 1); col++)
                {
                    int neighbor = row * width + col;
                    if (_decay[neighbor] == 0 || _intensity[neighbor] >= next)
                        continue;
                    _intensity[neighbor] = next;
                    if (next > _minimum)
                        _pending.Enqueue(neighbor);
                }
            }
        }
    }
}
