using System;
using Godot;

namespace GameApplication;

public sealed class PlacementRules(World world, Func<Vector2I, PlacedObject?> getAt)
{
    private readonly int _range = 5;

    public PlacedObject? Find(IPlaceable item, Vector2I target, Vector2I player, bool facingLeft)
    {
        var definition = item.Placement;
        var size = definition.Size;
        if (!CanReach(target, player) || size.X > world.Columns || size.Y > world.Rows)
            return null;

        bool solid = world.IsSolid(target.Y, target.X);
        var first = facingLeft ? AttachmentSide.LeftWall : AttachmentSide.RightWall;
        var second = facingLeft ? AttachmentSide.RightWall : AttachmentSide.LeftWall;
        // 点击实体时它是支撑格。点击空位时它必须在物体的底行。
        var bottom = solid ? target + Vector2I.Up : target;
        var left = solid ? target + Vector2I.Right : target;
        var right = solid ? target + Vector2I.Left : target;
        return TrySide(AttachmentSide.Floor, bottom) ??
            TrySide(first, facingLeft ? left : right) ??
            TrySide(second, facingLeft ? right : left) ??
            (solid ? null : TrySide(AttachmentSide.BackWall, target));

        PlacedObject? TrySide(AttachmentSide side, Vector2I anchor)
        {
            if ((definition.AllowedSides & side) == 0)
                return null;

            int offset = side switch
            {
                AttachmentSide.LeftWall => 0,
                AttachmentSide.RightWall => size.X - 1,
                _ => (size.X - 1) / 2
            };
            var bounds = new Rect2I(anchor - new Vector2I(offset, size.Y - 1), size);
            return CanPlace(bounds, side, player) ? new PlacedObject(item, bounds, side) : null;
        }
    }

    public bool CanReach(Vector2I target, Vector2I player) =>
        world.Contains(target.Y, target.X) && world.Contains(player.Y, player.X) && InRange(target, player);

    private bool InRange(Vector2I cell, Vector2I player) =>
        Math.Abs(cell.X - player.X) <= _range && Math.Abs(cell.Y - player.Y) <= _range;

    public bool CanPlace(Rect2I bounds, AttachmentSide side, Vector2I player)
    {
        if (bounds.Position.X < 0 || bounds.Position.Y < 0 ||
            bounds.Position.X > world.Columns - bounds.Size.X || bounds.Position.Y > world.Rows - bounds.Size.Y ||
            !InRange(bounds.Position, player) || !InRange(bounds.End - Vector2I.One, player))
            return false;

        for (int y = bounds.Position.Y; y < bounds.End.Y; y++)
            for (int x = bounds.Position.X; x < bounds.End.X; x++)
                if (world.IsSolid(y, x) || getAt(new Vector2I(x, y)) != null)
                    return false;
        return Supported(bounds, side);
    }

    public bool Supported(Rect2I bounds, AttachmentSide side)
    {
        int bottom = bounds.End.Y - 1;
        if (side == AttachmentSide.LeftWall)
            return Solid(bottom, bounds.Position.X - 1);
        if (side == AttachmentSide.RightWall)
            return Solid(bottom, bounds.End.X);

        // 地面支撑整条底边，背景墙只检查占用区域的底行。
        for (int x = bounds.Position.X; x < bounds.End.X; x++)
        {
            if (side == AttachmentSide.Floor ? !Solid(bottom + 1, x) : world[bottom, x].BG == UnitBG.None)
                return false;
        }
        return true;
    }

    // 碰撞系统把越界视为实体，但边界不能作为放置支撑。
    private bool Solid(int row, int column) => world.Contains(row, column) && world.IsSolid(row, column);
}
