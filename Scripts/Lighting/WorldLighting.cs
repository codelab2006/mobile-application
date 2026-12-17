using System;
using Godot;

namespace GameApplication;

public partial class WorldLighting : CanvasLayer
{
    private readonly AmbientLightMap _lightMap = new();
    private readonly ShaderMaterial _ambient = new();
    private World? _world;
    private SkyBackground _sky = null!;
#if DEBUG
    private ItemLight? _hand;
    private bool _showCenters;

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (_world == null || @event is not InputEventKey { Keycode: Key.P, Pressed: true, Echo: false })
            return;
        _showCenters = !_showCenters;
        if (_hand != null && IsInstanceValid(_hand))
            _hand.ShowCenter(_showCenters);
        PlacedLights.ShowCenters(_showCenters);
        GetViewport().SetInputAsHandled();
    }
#endif

    public PlacedLightMap PlacedLights { get; private set; } = null!;

    public override void _Ready()
    {
        _sky = GetNodeOrNull<SkyBackground>("Sky");
    }

    public void Initialize(World world, CanvasItem terrain, CanvasItem player, ItemLight hand,
        CloudLayer[] cloudLayers, LightPalette palette)
    {
        if (_sky == null)
            throw new InvalidOperationException("Missing Background/Sky");
        // 主着色器在 include 缺失时仍可能加载为非空资源。
        _ = GD.Load<ShaderInclude>("res://Shaders/TorchMask.gdshaderinc")
            ?? throw new InvalidOperationException("Missing Shaders/TorchMask.gdshaderinc");
        _ambient.Shader = GD.Load<Shader>("res://Shaders/Ambient.gdshader")
            ?? throw new InvalidOperationException("Failed to load res://Shaders/Ambient.gdshader");
        _sky.Initialize(world, cloudLayers);
        PlacedLights = new PlacedLightMap();
        AddChild(PlacedLights);
        PlacedLights.Initialize(world, _ambient, palette);
#if DEBUG
        _hand = hand;
#endif
        hand.SetReceiver(_ambient, composite: false, PlacedLights.Palette);
        terrain.Material = player.Material = _ambient;
        UpdateLighting(world, 0);
        _world = world;
    }

    public override void _Process(double delta)
    {
        if (_world != null)
            UpdateLighting(_world, delta);
    }

    private void UpdateLighting(World world, double delta)
    {
        var viewport = GetViewport().GetVisibleRect();
        var view = GetViewport().CanvasTransform.AffineInverse() * viewport;
        _ambient.SetShaderParameter("daylight", _sky.UpdateSky(world, view, delta));
        _lightMap.Update(world, view, _ambient);
        PlacedLights.UpdateView(view);
    }
}
