using System;
using System.Collections.Generic;
using Godot;

namespace GameApplication;

// 同一行的变体共用放置动画。手持动画可被调用方修改，每个道具独立创建。
public sealed class TorchResources
{
    private readonly Texture2D _held;
    private readonly Texture2D _hand;
    private readonly Dictionary<int, (SpriteFrames Vertical, SpriteFrames Wall)> _rows = [];

    public TorchResources(Texture2D held, Texture2D hand, Texture2D vertical, Texture2D wall)
    {
        _held = held;
        _hand = hand;
        foreach (var definition in TorchDefinition.All)
        {
            int row = definition.AtlasRow;
            if (_rows.ContainsKey(row))
                continue;
            var torch = new Torch(held, hand, definition);
            _rows.Add(row, (torch.CreatePlacedFrames(vertical), torch.CreatePlacedFrames(wall)));
        }
    }

    public Torch Create(TorchDefinition definition)
    {
        if (!_rows.ContainsKey(definition.AtlasRow))
            throw new InvalidOperationException($"Unregistered torch atlas row {definition.AtlasRow}. Register it in TorchDefinition.All.");
        return new Torch(_held, _hand, definition);
    }

    public bool HasRow(int row) => _rows.ContainsKey(row);

    public SpriteFrames GetPlacedFrames(int row, bool wall)
    {
        if (!_rows.TryGetValue(row, out var frames))
            throw new InvalidOperationException($"Unregistered torch atlas row {row} for {(wall ? "wall" : "vertical")} placement.");
        return wall ? frames.Wall : frames.Vertical;
    }
}
