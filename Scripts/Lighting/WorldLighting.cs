using System;
using Godot;

namespace GameApplication;

public partial class WorldLighting : CanvasLayer
{
    private readonly AmbientLightMap _lightMap = new();
    private readonly ShaderMaterial _ambient = new();
    private ImageTexture? _torchMask;
    private World? _world;
    private SkyBackground _sky = null!;

    public override void _Ready()
    {
        _sky = GetNodeOrNull<SkyBackground>("Sky");
    }

    public void Initialize(World world, CanvasItem terrain, CanvasItem player, CloudLayer[] cloudLayers)
    {
        if (_sky == null)
            throw new InvalidOperationException("Missing Background/Sky");
        _ambient.Shader = GD.Load<Shader>("res://Shaders/Ambient.gdshader")
            ?? throw new InvalidOperationException("Failed to load res://Shaders/Ambient.gdshader");
        _sky.Initialize(world, cloudLayers);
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
        var viewport = GetViewport().GetVisibleRect();
        var view = GetViewport().CanvasTransform.AffineInverse() * viewport;
        _ambient.SetShaderParameter("daylight", _sky.UpdateSky(world, view, delta));
        _lightMap.Update(world, view, _ambient);
    }
}
