using System;
using System.Collections.Generic;
using Godot;

namespace GameApplication;

public partial class TorchLight : PointLight2D
{
    private readonly Queue<(int Index, int Light)> _pending = new();
    private readonly int _wallDepth = 5;
    private byte[] _pixels = [];
    private bool[] _solid = [];
    private int _width;
    private Vector2 _offset;
    private Vector2I _center;
    private int _revision = -1;
#if DEBUG
    private bool _showCenter;
#endif

    public override void _Ready()
    {
        _offset = Position;
    }

    public void SetLightSource(ILightSource? source)
    {
        Enabled = source != null;
        if (source != null)
            Color = source.LightColor;
#if DEBUG
        if (_showCenter)
            QueueRedraw();
#endif
    }

#if DEBUG
    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Keycode: Key.P, Pressed: true, Echo: false })
            return;

        _showCenter = !_showCenter;
        QueueRedraw();
        GetViewport().SetInputAsHandled();
    }

    public override void _Draw()
    {
        if (!_showCenter || !Enabled)
            return;

        // 直接标记点光源的局部原点，随光源一起移动和翻转。
        DrawRect(new Rect2(-2.5f, -2.5f, 5, 5), Colors.Black);
        DrawRect(new Rect2(-1.5f, -1.5f, 3, 3), Colors.Red);
    }
#endif

    public void UpdateLight(World world, bool facingLeft, WorldLighting lighting)
    {
        if (!Enabled)
            return;

        Position = new Vector2(facingLeft ? -_offset.X : _offset.X, _offset.Y);

        var center = (Vector2I)(GlobalPosition / world.CellSize).Floor();
        int radius = Mathf.CeilToInt(Texture.GetWidth() * TextureScale / (2 * world.CellSize));
        // 半径外多留一圈，连通搜索访问八邻格时不会越界。
        int width = radius * 2 + 3;
        if (_revision == world.Revision && _center == center && _width == width)
            return;

        _center = center;
        _revision = world.Revision;
        if (_width != width)
        {
            _width = width;
            _pixels = new byte[width * width];
            _solid = new bool[width * width];
        }

        var first = center - Vector2I.One * (width / 2);
        BuildMask(world, first, radius);
        using var image = Image.CreateFromData(width, width, false, Image.Format.R8, _pixels);
        lighting.UpdateTorchMask(image, first * world.CellSize, world.CellSize);
    }

    private void BuildMask(World world, Vector2I first, int radius)
    {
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
