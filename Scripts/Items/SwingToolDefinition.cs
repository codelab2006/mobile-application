using System;
using Godot;

namespace GameApplication;

// 同类工具共享握姿默认值，图集行、尺寸和三个姿势可按道具单独调整。
public sealed class SwingToolDefinition
{
    public static readonly SwingToolDefinition Blade = new(ItemAtlas.Blades, scale: 1.4f,
        idle: new ItemPose(10, 4, 20), run: new ItemPose(6, -8, -10), swing: new ItemPose(12, 20, 100));
    public static readonly SwingToolDefinition Pickaxe = new(ItemAtlas.Pickaxes);
    public static readonly SwingToolDefinition Axe = new(ItemAtlas.Axes);
    public static readonly SwingToolDefinition Hammer = new(ItemAtlas.Hammers);

    public ItemAtlas Atlas { get; }
    public int Row { get; }
    public Vector2I FrameSize { get; }
    public float Scale { get; }
    public ItemPose Idle { get; }
    public ItemPose Run { get; }
    public ItemUseAction Action { get; }

    public SwingToolDefinition(ItemAtlas atlas, int row = 0, Vector2I? frameSize = null, float scale = 1,
        ItemPose? idle = null, ItemPose? run = null, ItemPose? swing = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(row);
        if (!float.IsFinite(scale) || scale <= 0)
            throw new ArgumentOutOfRangeException(nameof(scale));
        FrameSize = frameSize ?? new Vector2I(32, 32);
        if (FrameSize.X <= 0 || FrameSize.Y <= 0)
            throw new ArgumentOutOfRangeException(nameof(frameSize));

        Atlas = atlas;
        Row = row;
        Scale = scale;
        Idle = idle ?? new ItemPose(3, 6, 20);
        Run = run ?? new ItemPose(3, -2, -10);
        Action = ItemUseAction.Swing(swing ?? new ItemPose(8, 18, 100));
    }
}
