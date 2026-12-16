using System;
using System.Collections.Generic;
using Godot;

namespace GameApplication;

// GL Compatibility 对同一个 CanvasItem 可接收的点光数量有限制，先在世界坐标下叠加放置光。
public partial class PlacedLightMap : SubViewport
{
    private readonly Dictionary<TorchLight, Sprite2D> _lights = [];
    private ColorRect _clear = null!;
    private ShaderMaterial _ambient = null!;
    private Shader _shader = null!;
    private int _revision = -1;
    private Rect2 _view;
#if DEBUG
    private bool _showCenters;

    public void ShowCenters(bool visible)
    {
        _showCenters = visible;
        foreach (var light in _lights.Keys)
            light.ShowCenter(visible);
    }
#endif

    public void Initialize(ShaderMaterial ambient)
    {
        _ambient = ambient;
        TorchLight.BindPalette(_ambient);
        // 乘法混合从白色开始，RGB 通道各记录一种火把的剩余照明空间。
        _clear = new ColorRect { Color = Colors.White, MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(_clear);
        _shader = GD.Load<Shader>("res://Shaders/PlacedLight.gdshader")
            ?? throw new InvalidOperationException("Missing Shaders/PlacedLight.gdshader");
        Disable3D = true;
        GuiDisableInput = true;
        TransparentBg = true;
        RenderTargetUpdateMode = UpdateMode.Disabled;
    }

    public void Register(TorchLight light)
    {
        var material = new ShaderMaterial { Shader = _shader };
        light.SetReceiver(material, composite: true);
        var energy = light.Channel * light.Energy;
        var sprite = new Sprite2D
        {
            Position = light.GlobalPosition,
            Texture = light.Texture,
            Scale = Vector2.One * light.TextureScale,
            Material = material,
            Modulate = new Color(energy.X, energy.Y, energy.Z)
        };
        AddChild(sprite);
        _lights.Add(light, sprite);
        _revision = -1;
#if DEBUG
        light.ShowCenter(_showCenters);
#endif
        if (_lights.Count == 1)
            _ambient.SetShaderParameter("placed_lights", GetTexture());
    }

    public void Unregister(TorchLight light)
    {
        if (!_lights.Remove(light, out var sprite))
            return;
        _revision = -1;
        sprite.Hide();
        sprite.QueueFree();
        if (_lights.Count == 0)
        {
            RenderTargetUpdateMode = UpdateMode.Disabled;
            _ambient.SetShaderParameter("placed_lights", default);
        }
    }

    public void UpdateView(World world, Rect2 view)
    {
        if (_lights.Count == 0)
            return;

        var origin = view.Position.Floor();
        var size = (Vector2I)view.Size.Ceil() + Vector2I.One;
        var area = new Rect2(origin, size);
        if (_revision == world.Revision && _view == area)
            return;

        _revision = world.Revision;
        _view = area;
        foreach (var (light, sprite) in _lights)
        {
            bool visible = area.Grow(light.Radius).HasPoint(sprite.Position);
            if (sprite.Visible != visible)
                sprite.Visible = visible;
            if (visible)
                light.UpdateLight(world);
        }
        RenderTargetUpdateMode = UpdateMode.Once;
        if (Size != size)
            Size = size;
        _clear.Position = origin;
        _clear.Size = size;
        CanvasTransform = new Transform2D(0, -origin);
        _ambient.SetShaderParameter("placed_rect", new Vector4(origin.X, origin.Y, size.X, size.Y));
    }
}
