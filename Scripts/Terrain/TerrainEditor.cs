using System;
using Godot;

namespace GameApplication;

// 玩家发起的编辑统一处理身体占用和拆除顺序，World 仍负责地形数据约束。
public sealed class TerrainEditor(World world, Func<Vector2I, bool> overlapsPlayer, Func<bool>? canEdit = null)
{
    public void Advance(Vector2I cell)
    {
        if (canEdit?.Invoke() != false && world.Contains(cell.Y, cell.X))
            world.AdvanceEdit(cell.Y, cell.X, allowForeground: !overlapsPlayer(cell));
    }

    public void Remove(Vector2I cell)
    {
        if (canEdit?.Invoke() != false && !world.Placement.TryRemove(cell))
            world.RemoveLayer(cell.Y, cell.X);
    }
}
