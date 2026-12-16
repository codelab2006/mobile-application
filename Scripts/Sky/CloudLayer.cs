using System;
using Godot;

namespace GameApplication;

public sealed class CloudLayer(string name, Texture2D atlas, float scale, float minSpeed, float maxSpeed)
{
    private readonly int _variants = 5;
    private readonly float _minAltitude = 216f;
    private readonly float _maxAltitude = 648f;
    private Node2D _layer = null!;
    private (Sprite2D Sprite, double Phase, float Altitude, float Speed)[] _clouds = [];

#if DEBUG
    public Rect2 DebugBounds { get; private set; }

    public void SetDebugColor(Color color) => _layer.Modulate = color;
#endif

    public void Initialize(Node2D parent, Vector2 viewportSize)
    {
        if (atlas.GetHeight() % _variants != 0)
            throw new InvalidOperationException($"Cloud atlas {name} must contain five equal-height frames.");

        _layer = new Node2D { Name = name };
        parent.AddChild(_layer);

        float width = viewportSize.X * scale;
        float cloudWidth = atlas.GetWidth();
        int count = Math.Max(1, Mathf.CeilToInt(width / (cloudWidth * 2.5f)));
        float spacing = width / count;
        int lowIndex = GD.RandRange(0, count - 1);
        _clouds = new (Sprite2D, double, float, float)[count];
        for (int i = 0; i < count; i++)
        {
            var sprite = new Sprite2D
            {
                Texture = atlas,
                Vframes = _variants,
                Frame = GD.RandRange(0, _variants - 1)
            };
            _layer.AddChild(sprite);

            float x = (i + 0.25f + GD.Randf() * 0.5f) * spacing;
            // 记录完整漂移周期中的位置，窗口尺寸变化时保留云形、速度和相对位置。
            double phase = (x + cloudWidth / 2) / (width + cloudWidth);
            float altitude = GD.Randf() * (i == lowIndex ? 0.1f : 1f);
            float speed = Mathf.Lerp(minSpeed, maxSpeed, GD.Randf());
            _clouds[i] = (sprite, phase, altitude, speed);
        }
    }

    public void Update(Vector2 viewportSize, Vector2 cameraProgress, float horizonRatio, double delta)
    {
        var size = viewportSize * scale;
        _layer.Position = -cameraProgress * (size - viewportSize);
#if DEBUG
        DebugBounds = new Rect2(_layer.Position, size);
#endif
        float horizon = size.Y * horizonRatio;
        float min = Mathf.Min(_minAltitude, horizon);
        float max = Mathf.Min(_maxAltitude, horizon);
        float width = atlas.GetWidth();
        float loopWidth = size.X + width;
        foreach (ref var cloud in _clouds.AsSpan())
        {
            // 整朵云移出右侧后，从左侧画面外重新进入。
            cloud.Phase = (cloud.Phase + delta * cloud.Speed / loopWidth) % 1;
            cloud.Sprite.Position = new Vector2(
                (float)(cloud.Phase * loopWidth) - width / 2,
                horizon - Mathf.Lerp(min, max, cloud.Altitude));
        }
    }
}
