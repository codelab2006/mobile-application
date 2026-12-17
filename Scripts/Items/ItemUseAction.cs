using System;
using Godot;

namespace GameApplication;

public sealed class ItemUseAction
{
    private readonly float[] _angles;

    public ItemUseEffect Effect { get; }
    public ItemPose Pose { get; }
    public Vector2 Pivot { get; }
    public Vector2 HandPosition { get; }
    public bool RepeatWhileHeld { get; }
    public bool RestartOnClick { get; }
    public float FrameRate { get; }
    public int FrameCount => _angles.Length;

    public ItemUseAction(ItemPose pose, bool repeatWhileHeld, float frameRate, float[] angles,
        Action<ItemUseContext>? completed = null, Vector2? pivot = null, Vector2? handPosition = null,
        Func<ItemUseContext, bool>? tryBegin = null, bool restartOnClick = false)
        : this(new ItemUseEffect(tryBegin, completed), pose, repeatWhileHeld, frameRate, angles,
            pivot, handPosition, restartOnClick)
    {
    }

    public ItemUseAction(ItemUseEffect effect, ItemPose pose, bool repeatWhileHeld, float frameRate,
        float[] angles, Vector2? pivot = null, Vector2? handPosition = null, bool restartOnClick = false)
    {
        ArgumentNullException.ThrowIfNull(effect);
        if (!float.IsFinite(frameRate) || frameRate <= 0)
            throw new ArgumentOutOfRangeException(nameof(frameRate));
        if (!pose.IsFinite)
            throw new ArgumentOutOfRangeException(nameof(pose));
        if (pivot is { } center && !center.IsFinite())
            throw new ArgumentOutOfRangeException(nameof(pivot));
        if (handPosition is { } hand && !hand.IsFinite())
            throw new ArgumentOutOfRangeException(nameof(handPosition));
        ArgumentNullException.ThrowIfNull(angles);
        ArgumentOutOfRangeException.ThrowIfZero(angles.Length);
        // 播放期间只读取已验证的角度，调用方可继续编辑原数组。
        _angles = (float[])angles.Clone();
        foreach (float angle in _angles)
            if (!float.IsFinite(angle))
                throw new ArgumentOutOfRangeException(nameof(angles));

        Pose = pose;
        Pivot = pivot ?? new Vector2(-5, -3);
        HandPosition = handPosition ?? new Vector2(0, 7);
        RepeatWhileHeld = repeatWhileHeld;
        RestartOnClick = restartOnClick;
        FrameRate = frameRate;
        Effect = effect;
    }

    public static ItemUseAction Swing(ItemPose pose) =>
        new(pose, true, 18, [-175, -145, -115, -85, -55, -25]);

    public static ItemUseAction Drink(ItemPose pose, Action<ItemUseContext> completed) =>
        new(pose, false, 18, [-75, -85, -95], completed);

    public static ItemUseAction Place(IPlaceable item, ItemPose pose, bool repeatWhileHeld = false) =>
        new(ItemUseEffect.Place(item), pose, repeatWhileHeld, 18, [-135, -90, -45]);

    public bool TryBegin(ItemUseContext context, Action? onCommitted = null) =>
        Effect.TryBegin(context, () =>
        {
            onCommitted?.Invoke();
            return true;
        });

    public float GetRotation(int frame) => _angles[frame];

    public void Complete(ItemUseContext context) => Effect.Complete(context);
}
