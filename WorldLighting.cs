using System;
using Godot;

namespace GameApplication;

public partial class WorldLighting : ColorRect
{
    private readonly DayNightCycle _cycle = new();
    private readonly AmbientLightMap _lightMap = new();
    private readonly ShaderMaterial _ambient = new();
    private readonly ShaderMaterial _sky = new();
    private ImageTexture? _torchMask;
    private World? _world;
    private Node2D _clouds = null!;
    private CloudLayer[] _cloudLayers = [];
    private float _horizonRatio;
    private ColorRect _sun = null!;
    private ColorRect _moon = null!;
#if DEBUG
    private readonly Color[] _layerColors = [Colors.Red, Colors.Yellow, Colors.Blue, Colors.Orange, Colors.Cyan];
    private readonly Node2D _debugOverlay = new() { Name = "SkyGuides", Visible = false };
#endif

    public override void _Ready()
    {
        _clouds = GetNode<Node2D>("../Clouds");
        _sun = GetNode<ColorRect>("Sun");
        _moon = GetNode<ColorRect>("Moon");
#if DEBUG
        // 使用屏幕坐标在地形上方、地图下方绘制，避免继承天空的视差偏移。
        var overlayLayer = new CanvasLayer { Name = "SkyDebug", Layer = 1 };
        AddChild(overlayLayer);
        overlayLayer.AddChild(_debugOverlay);
        _debugOverlay.Draw += DrawSkyGuides;
#endif
    }

    public void Initialize(World world, CanvasItem terrain, CanvasItem player, CloudLayer[] cloudLayers)
    {
        _sky.Shader = GD.Load<Shader>("res://Sky.gdshader")
            ?? throw new InvalidOperationException("Failed to load sky shader.");
        _ambient.Shader = GD.Load<Shader>("res://Ambient.gdshader")
            ?? throw new InvalidOperationException("Failed to load ambient shader.");
        _horizonRatio = (float)world.HorizonY / world.Height;
        _sky.SetShaderParameter("horizon_ratio", _horizonRatio);
        _cloudLayers = cloudLayers;
        foreach (var layer in _cloudLayers)
            layer.Initialize(_clouds, GetViewportRect().Size);
        Material = _sky;
        terrain.Material = player.Material = _ambient;
        UpdateLighting(world, 0);
        _world = world;
    }

    public void UpdateTorchMask(Image image, Vector2I origin, int cellSize)
    {
        if (_torchMask == null)
        {
            _torchMask = ImageTexture.CreateFromImage(image);
            _ambient.SetShaderParameter("torch_mask", _torchMask);
        }
        else if (_torchMask.GetSize() != image.GetSize())
            _torchMask.SetImage(image);
        else
            _torchMask.Update(image);

        var size = image.GetSize() * cellSize;
        _ambient.SetShaderParameter("torch_rect", new Vector4(origin.X, origin.Y, size.X, size.Y));
    }

    public override void _Process(double delta)
    {
        if (_world != null)
            UpdateLighting(_world, delta);
    }

    private void UpdateLighting(World world, double delta)
    {
        var viewport = GetViewportRect();
        var view = GetViewport().CanvasTransform.AffineInverse() * viewport;
        var light = _cycle.Advance(delta);
        _sky.SetShaderParameter("sky_top", light.Top);
        _sky.SetShaderParameter("horizon", light.Horizon);
        _ambient.SetShaderParameter("daylight", light.Ambient);

        // 天空相机固定为 1 倍缩放，世界相机的缩放只影响滚动进度。
        var worldSize = new Vector2(world.Width, world.Height);
        float scale = 2 * Mathf.Max(viewport.Size.X / world.Width, viewport.Size.Y / world.Height);
        Size = worldSize * scale;
        var travel = worldSize - view.Size;
        var progress = new Vector2(
            ScrollProgress(view.Position.X, travel.X),
            ScrollProgress(view.Position.Y, travel.Y));
        Position = -progress * (Size - viewport.Size);
        UpdateOrbit(world.HorizonY * scale);

        float brightness = Mathf.Lerp(0.02f, 0.95f, light.Ambient);
#if DEBUG
        if (_debugOverlay.Visible)
        {
            brightness = 1;
            _debugOverlay.QueueRedraw();
        }
#endif
        _clouds.Modulate = new Color(brightness, brightness, brightness);
        foreach (var layer in _cloudLayers)
            layer.Update(viewport.Size, progress, _horizonRatio, delta);

        _lightMap.Update(world, view, _ambient);
    }

#if DEBUG
    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (_world == null || @event is not InputEventKey { Keycode: Key.F4, Pressed: true, Echo: false })
            return;

        _debugOverlay.Visible = !_debugOverlay.Visible;
        for (int i = 0; i < _cloudLayers.Length; i++)
            _cloudLayers[i].SetDebugColor(_debugOverlay.Visible ? _layerColors[i] : Colors.White);
        GetViewport().SetInputAsHandled();
    }

    private void DrawSkyGuides()
    {
        DrawLayerGuides(new Rect2(Position, Size), Colors.White);
        for (int i = 0; i < _cloudLayers.Length; i++)
            DrawLayerGuides(_cloudLayers[i].DebugBounds, _layerColors[i]);
    }

    private void DrawLayerGuides(Rect2 bounds, Color color)
    {
        float width = 8f;
        float y = bounds.Position.Y + bounds.Size.Y * _horizonRatio;
        _debugOverlay.DrawLine(new Vector2(bounds.Position.X, y), new Vector2(bounds.End.X, y), color, width);
        _debugOverlay.DrawRect(bounds.Grow(-width / 2), color, false, width);
    }
#endif

    private static float ScrollProgress(float start, float travel)
    {
        return travel > 0 ? Mathf.Clamp(start / travel, 0, 1) : 0.5f;
    }

    private void UpdateOrbit(float horizonY)
    {
        var (isDay, progress) = _cycle.GetOrbit();
        _sun.Visible = isDay;
        _moon.Visible = !isDay;
        var body = isDay ? _sun : _moon;

        // 轨道覆盖完整天空，日月与渐变共用父节点的相机偏移。
        float angle = Mathf.Pi * progress;
        var center = new Vector2(
            Size.X * (1 - Mathf.Cos(angle)) / 2,
            horizonY - horizonY * 0.7f * Mathf.Sin(angle));
        body.Position = center - body.Size / 2;

        float elevation = 4 * progress * (1 - progress);
        float visibility = Mathf.SmoothStep(0, 0.03f, Mathf.Min(progress, 1 - progress));
        var material = (ShaderMaterial)body.Material;
        material.SetShaderParameter("elevation", Mathf.SmoothStep(0, 0.5f, elevation));
        material.SetShaderParameter("visibility", visibility);
    }
}
