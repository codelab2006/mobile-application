using System;
using Godot;

namespace GameApplication;

public partial class PlacedTorch : Node2D
{
    private AnimatedSprite2D _flame = null!;
    private PlacedLightMap? _lights;
    public ItemLight Light { get; private set; } = null!;

    public static void Register(PlacedObjectFactory objects, Node parent, TorchResources resources,
        PlacedLightMap lights)
    {
        var scene = GD.Load<PackedScene>("res://Scenes/PlacedTorch.tscn")
            ?? throw new InvalidOperationException("Missing res://Scenes/PlacedTorch.tscn");
        var probe = scene.Instantiate<PlacedTorch>();
        try
        {
            parent.AddChild(probe);
            probe.Validate();
        }
        finally
        {
            probe.Free();
        }

        objects.Register<Torch, PlacedTorch>(scene, (node, torch, placed, cellSize) =>
        {
            var animation = resources.GetPlacedFrames(torch.AtlasRow, IsWall(placed.Side));
            node.Initialize(placed, cellSize, animation, torch, lights);
        }, torch => resources.HasRow(torch.AtlasRow));
    }

    private static bool IsWall(AttachmentSide side) =>
        side is AttachmentSide.LeftWall or AttachmentSide.RightWall;

    public override void _Ready()
    {
        _flame = GetNodeOrNull<AnimatedSprite2D>("Flame");
        Light = GetNodeOrNull<ItemLight>("TorchLight");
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
        bool wall = IsWall(placed.Side);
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
        Light.SetLightSource(torch, lights.Palette, cellSize);
        // 设置动画也可能同步移除放置层，离树后不会再收到此次注销通知。
        if (!IsInsideTree())
            return;
        _lights = lights;
        lights.Register(Light);
    }

    public override void _ExitTree()
    {
        _lights?.Unregister(Light);
    }
}
