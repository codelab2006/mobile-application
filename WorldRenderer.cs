using System;
using Godot;

namespace GameApplication;

public partial class WorldRenderer : Node2D
{
    private readonly int _backgroundPadding = 4;
    private World? _world;
    private TerrainAtlases _atlases = null!;

    public void Initialize(World world, TerrainAtlases atlases)
    {
        _atlases = atlases;
        _world = world;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (_world != null)
            QueueRedraw();
    }

    private Rect2I GetVisibleBounds(World world)
    {
        // 将视口转换到地形局部坐标，计入背景贴图超出格子的部分。
        var view = GetGlobalTransformWithCanvas().AffineInverse() * GetViewportRect();
        var area = view.Grow(_backgroundPadding);
        var first = (Vector2I)(area.Position / world.CellSize).Floor();
        var end = (Vector2I)(area.End / world.CellSize).Ceil();
        return new Rect2I(first, end - first)
            .Intersection(new Rect2I(0, 0, world.Columns, world.Rows));
    }

    public override void _Draw()
    {
        if (_world == null)
            return;

        var bounds = GetVisibleBounds(_world);
        DrawLayer(_world, bounds, _backgroundPadding, static unit => TerrainMaterials.Get(unit.SBG));
        DrawLayer(_world, bounds, _backgroundPadding, static unit => TerrainMaterials.Get(unit.BG));
        DrawLayer(_world, bounds, 0, static unit => TerrainMaterials.Get(unit.FG));
    }

    private void DrawLayer(World world, Rect2I bounds,
        int padding, Func<WorldUnit, TerrainMaterial> getTile)
    {
        var size = Vector2.One * (world.CellSize + 2 * padding);
        var offset = -Vector2.One * padding;
        for (int row = bounds.Position.Y; row < bounds.End.Y; row++)
        {
            for (int column = bounds.Position.X; column < bounds.End.X; column++)
            {
                var tile = getTile(world[row, column]);
                if (!tile.IsDefined)
                    continue;

                var position = offset + new Vector2(column, row) * world.CellSize;
                DrawTextureRectRegion(_atlases[tile.Atlas], new Rect2(position, size), _atlases.Region(tile));
            }
        }
    }
}
