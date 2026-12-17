using System;
using Godot;

namespace GameApplication;

public enum ItemActionSlot { Primary, Secondary }

public abstract class Item
{
    public virtual ItemUseAction? UseAction => null;
    public virtual ItemUseAction? SecondaryAction => null;
    public ItemUseAction? GetAction(ItemActionSlot slot) => slot switch
    {
        ItemActionSlot.Primary => UseAction,
        ItemActionSlot.Secondary => SecondaryAction,
        _ => throw new ArgumentOutOfRangeException(nameof(slot))
    };

    public SpriteFrames Frames { get; }
    public Texture2D Icon { get; }
    public float Scale { get; }
    public HoldPose Idle { get; }
    public HoldPose? Run { get; }
    public bool VisibleInAir { get; }

    protected Item(SpriteFrames frames, HoldPose idle, HoldPose? run = null, float scale = 1,
        bool visibleInAir = false, Texture2D? icon = null)
    {
        Frames = frames;
        Icon = icon ?? FirstFrame(frames);
        Idle = idle;
        Run = run;
        Scale = scale;
        VisibleInAir = visibleInAir;
    }

    private static Texture2D FirstFrame(SpriteFrames frames)
    {
        ValidateFrames(frames);
        return frames.GetFrameTexture("default", 0);
    }

    private static int ValidateFrames(SpriteFrames frames)
    {
        int count = GodotObject.IsInstanceValid(frames) && frames.HasAnimation("default")
            ? frames.GetFrameCount("default") : 0;
        if (count == 0)
            throw new ArgumentException("Item requires a non-empty default animation", nameof(frames));
        return count;
    }

    // 帧资源可在创建后修改。换装前也检查非当前姿势，避免开始跑动时才发现缺失的手部贴图。
    public void ValidateDisplay()
    {
        if (!float.IsFinite(Scale) || Scale <= 0)
            throw new ArgumentException("Invalid item scale");
        ValidateTexture(Icon);
        if (!Idle.IsFinite || Run is { IsFinite: false })
            throw new ArgumentException("Invalid item hold pose");
        ValidateTexture(Idle.Hand);
        if (Run is { } run)
            ValidateTexture(run.Hand);

        int count = ValidateFrames(Frames);
        for (int frame = 0; frame < count; frame++)
            ValidateTexture(Frames.GetFrameTexture("default", frame));
    }

    private static void ValidateTexture(Texture2D texture)
    {
        if (!TextureValidation.IsValid(texture))
            throw new ArgumentException("Missing or invalid item texture");
    }

    // 图集按行区分外观，按列播放动画。背包默认使用第一帧。
    protected static SpriteFrames CreateFrames(Texture2D atlas, int row = 0, int count = 1,
        Vector2I? frameSize = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        var frames = new SpriteFrames();
        for (int column = 0; column < count; column++)
            frames.AddFrame("default", CreateFrame(atlas, row, column, frameSize));
        return frames;
    }

    protected static AtlasTexture CreateFrame(Texture2D atlas, int row, int column = 0,
        Vector2I? frameSize = null)
    {
        var size = frameSize ?? new Vector2I(32, 32);
        if (size.X <= 0 || size.Y <= 0)
            throw new ArgumentOutOfRangeException(nameof(frameSize));
        if (!TextureValidation.IsValid(atlas))
            throw new InvalidOperationException($"Missing item frame row {row}, column {column} ({size}) in invalid atlas");
        // 先按完整帧数检查行列，避免越界索引与帧尺寸相乘时溢出。
        if (row < 0 || column < 0 || row >= atlas.GetHeight() / size.Y || column >= atlas.GetWidth() / size.X)
            throw new InvalidOperationException($"Missing item frame row {row}, column {column} ({size}) in {atlas.ResourcePath}");

        return new AtlasTexture
        {
            Atlas = atlas,
            Region = new Rect2(new Vector2I(column, row) * size, size)
        };
    }
}

public readonly struct ItemPose(float x, float y, float rotationDegrees)
{
    public Vector2 Position { get; } = new(x, y);
    public float RotationDegrees { get; } = rotationDegrees;
    public bool IsFinite => Position.IsFinite() && float.IsFinite(RotationDegrees);
}

public readonly struct HoldPose(Texture2D hand, Vector2 handPosition, ItemPose item,
    float handRotationDegrees = 0, Vector2 handOffset = default)
{
    public Texture2D Hand { get; } = hand;
    public Vector2 HandPosition { get; } = handPosition;
    public float HandRotationDegrees { get; } = handRotationDegrees;
    public Vector2 HandOffset { get; } = handOffset;
    public ItemPose Item { get; } = item;
    public bool IsFinite => HandPosition.IsFinite() && HandOffset.IsFinite() &&
        float.IsFinite(HandRotationDegrees) && Item.IsFinite;

    public static HoldPose Extended(Texture2D hand, ItemPose item) => new(hand, new Vector2(-7, 4), item);
    public static HoldPose Flexed(Texture2D hand, ItemPose item) => new(hand, new Vector2(-7, 1), item);
}
