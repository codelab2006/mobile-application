using System;
using Godot;

namespace GameApplication;

public partial class PlacedTorch : Node2D
{
    private AnimatedSprite2D _flame = null!;
    private PlacedLightMap? _lights;
    public TorchLight Light { get; private set; } = null!;

    public override void _Ready()
    {
        _flame = GetNodeOrNull<AnimatedSprite2D>("Flame");
        Light = GetNodeOrNull<TorchLight>("TorchLight");
    }

    public void Validate()
    {
        if (_flame == null || Light == null)
            throw new InvalidOperationException("Missing PlacedTorch/Flame or TorchLight");
        Light.ValidateTexture();
    }

    public void Initialize(PlacedObject placed, int cellSize, SpriteFrames frames, Torch torch, PlacedLightMap lights)
    {
        Position = placed.Bounds.Position * cellSize;
        bool wall = placed.Side is AttachmentSide.LeftWall or AttachmentSide.RightWall;
        bool flip = placed.Side == AttachmentSide.RightWall;
        float scale = cellSize / 16f;
        // 原图底部锚点为直立 (8,30)、侧挂 (1,32)，翻转时光心也要镜像。
        _flame.Position = (wall ? new Vector2(flip ? 1 : -1, 0) : new Vector2(0, 2)) * scale;
        _flame.Scale = Vector2.One * scale;
        _flame.FlipH = flip;
        _flame.SpriteFrames = frames;
        _flame.Play();
        var center = wall ? new Vector2(flip ? 6 : 10, 15) : new Vector2(8, 10);
        Light.Position = _flame.Position + center * scale;
        Light.SetLightSource(torch);
        _lights = lights;
        lights.Register(Light);
    }

    public override void _ExitTree()
    {
        _lights?.Unregister(Light);
    }
}
