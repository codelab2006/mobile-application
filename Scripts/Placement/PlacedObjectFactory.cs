using System;
using System.Collections.Generic;
using Godot;

namespace GameApplication;

public sealed class PlacedObjectFactory
{
    private readonly Dictionary<(int Row, bool Wall), SpriteFrames> _frames = [];
    private readonly PackedScene _torchScene;
    private readonly PlacedLightMap _lights;

    public PlacedObjectFactory(Node parent, ItemResources resources, ItemFactory factory, PlacedLightMap lights)
    {
        _lights = lights;
        _torchScene = GD.Load<PackedScene>("res://Scenes/PlacedTorch.tscn")
            ?? throw new InvalidOperationException("Missing res://Scenes/PlacedTorch.tscn");
        var probe = _torchScene.Instantiate<PlacedTorch>();
        parent.AddChild(probe);
        try
        {
            probe.Validate();
        }
        finally
        {
            probe.Free();
        }

        foreach (var torch in new[] { factory.CreateYellowTorch(), factory.CreateBlueTorch(), factory.CreateRedTorch() })
        {
            _frames[(torch.AtlasRow, false)] = torch.CreatePlacedFrames(resources[ItemAtlas.VerticalTorches]);
            _frames[(torch.AtlasRow, true)] = torch.CreatePlacedFrames(resources[ItemAtlas.WallTorches]);
        }
    }

    public Node2D Create(Node parent, PlacedObject placed, int cellSize)
    {
        if (placed.Item is not Torch torch)
            throw new NotSupportedException($"Missing placement scene for {placed.Item.GetType().Name}");

        var node = _torchScene.Instantiate<PlacedTorch>();
        parent.AddChild(node);
        bool wall = placed.Side is AttachmentSide.LeftWall or AttachmentSide.RightWall;
        node.Initialize(placed, cellSize, _frames[(torch.AtlasRow, wall)], torch, _lights);
        return node;
    }
}
