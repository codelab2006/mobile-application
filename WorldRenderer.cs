using System;
using Godot;

namespace GameApplication;

public partial class WorldRenderer : Node2D
{
    private readonly int _tileSize = 48;
    private readonly int _backgroundPadding = 8;
    private World? _world;
    private Texture2D _sbg = null!;
    private Texture2D _bg = null!;
    private Texture2D _fg = null!;

    public void Initialize(World world, Texture2D sbg, Texture2D bg, Texture2D fg)
    {
        _sbg = sbg;
        _bg = bg;
        _fg = fg;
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
        DrawLayer(_world, bounds, _sbg, _backgroundPadding, static unit => (int)unit.SBG);
        DrawLayer(_world, bounds, _bg, _backgroundPadding, static unit => (int)unit.BG);
        DrawLayer(_world, bounds, _fg, 0, static unit => (int)unit.FG);
    }

    private void DrawLayer(World world, Rect2I bounds, Texture2D atlas,
        int padding, Func<WorldUnit, int> getTile)
    {
        var size = Vector2.One * (world.CellSize + 2 * padding);
        var offset = -Vector2.One * padding;
        for (int row = bounds.Position.Y; row < bounds.End.Y; row++)
        {
            for (int column = bounds.Position.X; column < bounds.End.X; column++)
            {
                int tile = getTile(world[row, column]);
                if (tile == 0)
                    continue;

                var position = offset + new Vector2(column, row) * world.CellSize;
                var region = new Rect2(tile * _tileSize, 0, _tileSize, _tileSize);
                DrawTextureRectRegion(atlas, new Rect2(position, size), region);
            }
        }
    }
}
