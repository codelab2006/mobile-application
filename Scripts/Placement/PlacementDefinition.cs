using System;
using Godot;

namespace GameApplication;

[Flags]
public enum AttachmentSide
{
    Floor = 1,
    LeftWall = 2,
    RightWall = 4,
    BackWall = 8
}

public sealed class PlacementDefinition
{
    public Vector2I Size { get; }
    public AttachmentSide AllowedSides { get; }

    public PlacementDefinition(Vector2I size, AttachmentSide allowedSides)
    {
        if (size.X <= 0 || size.Y <= 0)
            throw new ArgumentOutOfRangeException(nameof(size));
        Size = size;
        AllowedSides = allowedSides;
    }
}

public interface IPlaceable
{
    PlacementDefinition Placement { get; }
}

public sealed class PlacedObject(IPlaceable item, Rect2I bounds, AttachmentSide side)
{
    public IPlaceable Item { get; } = item;
    public Rect2I Bounds { get; } = bounds;
    public AttachmentSide Side { get; } = side;
}
