using System;
using System.Collections.Generic;
using Godot;

namespace GameApplication;

public partial class PlacedTorch : Node2D
{
    private AnimatedSprite2D _flame = null!;
    private PlacedLightMap? _lights;
    public ItemLight Light { get; private set; } = null!;

    public static void Register(PlacedObjectFactory objects, Node parent, ItemResources resources,
        ItemFactory items, PlacedLightMap lights)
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

        var frames = new Dictionary<(int Row, bool Wall), SpriteFrames>();
        foreach (var definition in TorchDefinition.All)
        {
            if (frames.ContainsKey((definition.AtlasRow, false)))
                continue;
            var torch = items.CreateTorch(definition);
            frames.Add((torch.AtlasRow, false), torch.CreatePlacedFrames(resources[ItemAtlas.VerticalTorches]));
            frames.Add((torch.AtlasRow, true), torch.CreatePlacedFrames(resources[ItemAtlas.WallTorches]));
        }

        objects.Register<Torch, PlacedTorch>(scene, (node, torch, placed, cellSize) =>
        {
            var animation = frames[(torch.AtlasRow, IsWall(placed.Side))];
            node.Initialize(placed, cellSize, animation, torch, lights);
        });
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
        _lights = lights;
        lights.Register(Light);
    }

    public override void _ExitTree()
    {
        _lights?.Unregister(Light);
    }
}
