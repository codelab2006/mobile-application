using System;
using System.Collections.Generic;
using Godot;

namespace GameApplication;

public sealed class WorldPlacement
{
    private readonly World _world;
    private readonly int _range = 5;
    private readonly Dictionary<Vector2I, PlacedObject> _occupied = [];

    public event Action<PlacedObject>? Placed;
    public event Action<PlacedObject>? Removed;

    public WorldPlacement(World world)
    {
        _world = world;
        _world.CellChanged += CheckSupport;
    }

    public PlacedObject? GetAt(Vector2I cell) => _occupied.GetValueOrDefault(cell);

    public bool TryPlace(IPlaceable item, Vector2I target, Vector2I player, bool facingLeft)
    {
        var definition = item.Placement;
        var size = definition.Size;
        if (!_world.Contains(target.Y, target.X) || !_world.Contains(player.Y, player.X) ||
            !InRange(target, player) || size.X > _world.Columns || size.Y > _world.Rows)
            return false;

        bool solid = _world.IsSolid(target.Y, target.X);
        var first = facingLeft ? AttachmentSide.LeftWall : AttachmentSide.RightWall;
        var second = facingLeft ? AttachmentSide.RightWall : AttachmentSide.LeftWall;
        // 点击实体时它是支撑格。点击空位时它必须在物体的底行。
        var bottom = solid ? target + Vector2I.Up : target;
        var left = solid ? target + Vector2I.Right : target;
        var right = solid ? target + Vector2I.Left : target;
        return TrySide(AttachmentSide.Floor, bottom) ||
            TrySide(first, facingLeft ? left : right) ||
            TrySide(second, facingLeft ? right : left) ||
            (!solid && TrySide(AttachmentSide.BackWall, target));

        bool TrySide(AttachmentSide side, Vector2I anchor)
        {
            if ((definition.AllowedSides & side) == 0)
                return false;

            int offset = side switch
            {
                AttachmentSide.LeftWall => 0,
                AttachmentSide.RightWall => size.X - 1,
                _ => (size.X - 1) / 2
            };
            var bounds = new Rect2I(anchor - new Vector2I(offset, size.Y - 1), size);
            if (!CanPlace(bounds, side, player))
                return false;

            var placed = new PlacedObject(item, bounds, side);
            for (int y = bounds.Position.Y; y < bounds.End.Y; y++)
                for (int x = bounds.Position.X; x < bounds.End.X; x++)
                    _occupied.Add(new Vector2I(x, y), placed);
            Placed?.Invoke(placed);
            return true;
        }
    }

    private bool InRange(Vector2I cell, Vector2I player) =>
        Math.Abs(cell.X - player.X) <= _range && Math.Abs(cell.Y - player.Y) <= _range;

    private bool CanPlace(Rect2I bounds, AttachmentSide side, Vector2I player)
    {
        if (bounds.Position.X < 0 || bounds.Position.Y < 0 ||
            bounds.Position.X > _world.Columns - bounds.Size.X || bounds.Position.Y > _world.Rows - bounds.Size.Y ||
            !InRange(bounds.Position, player) || !InRange(bounds.End - Vector2I.One, player))
            return false;

        for (int y = bounds.Position.Y; y < bounds.End.Y; y++)
            for (int x = bounds.Position.X; x < bounds.End.X; x++)
                if (_world.IsSolid(y, x) || _occupied.ContainsKey(new Vector2I(x, y)))
                    return false;
        return Supported(bounds, side);
    }

    private bool Supported(Rect2I bounds, AttachmentSide side)
    {
        int bottom = bounds.End.Y - 1;
        if (side == AttachmentSide.LeftWall)
            return Solid(bottom, bounds.Position.X - 1);
        if (side == AttachmentSide.RightWall)
            return Solid(bottom, bounds.End.X);

        // 地面支撑整条底边，背景墙只检查占用区域的底行。
        for (int x = bounds.Position.X; x < bounds.End.X; x++)
        {
            if (side == AttachmentSide.Floor ? !Solid(bottom + 1, x) : _world[bottom, x].BG == UnitBG.None)
                return false;
        }
        return true;
    }

    // 碰撞系统把越界视为实体，但边界不能作为放置支撑。
    private bool Solid(int row, int column) => _world.Contains(row, column) && _world.IsSolid(row, column);

    public bool TryRemove(Vector2I cell)
    {
        if (GetAt(cell) is not { } placed)
            return false;

        var bounds = placed.Bounds;
        for (int y = bounds.Position.Y; y < bounds.End.Y; y++)
            for (int x = bounds.Position.X; x < bounds.End.X; x++)
                _occupied.Remove(new Vector2I(x, y));
        Removed?.Invoke(placed);
        return true;
    }

    private void CheckSupport(int row, int column)
    {
        var cell = new Vector2I(column, row);
        Check(cell);
        Check(cell + Vector2I.Up);
        Check(cell + Vector2I.Left);
        Check(cell + Vector2I.Right);

        void Check(Vector2I occupied)
        {
            if (GetAt(occupied) is { } placed && !Supported(placed.Bounds, placed.Side))
                TryRemove(occupied);
        }
    }
}
