using Godot;

namespace GameApplication;

public partial class WorldLighting : ColorRect
{
    private readonly DayNightCycle _cycle = new();
    private readonly AmbientLightMap _lightMap = new();
    private readonly ShaderMaterial _ambient = new();
    private readonly ShaderMaterial _sky = new();
    private World? _world;
    private ColorRect _sun = null!;
    private ColorRect _moon = null!;

    public override void _Ready()
    {
        _sun = GetNode<ColorRect>("Sun");
        _moon = GetNode<ColorRect>("Moon");
    }

    public void Initialize(World world, CanvasItem terrain, CanvasItem playerVisual)
    {
        _world = world;
        _sky.Shader = GD.Load<Shader>("res://Sky.gdshader")
            ?? throw new System.InvalidOperationException("Failed to load sky shader.");
        _ambient.Shader = GD.Load<Shader>("res://Ambient.gdshader")
            ?? throw new System.InvalidOperationException("Failed to load ambient shader.");
        _sky.SetShaderParameter("horizon_ratio", (float)world.HorizonY / world.Height);
        Material = _sky;
        terrain.Material = playerVisual.Material = _ambient;
        UpdateLighting(world, 0);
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
        _lightMap.Update(world, view, _ambient);
    }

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
