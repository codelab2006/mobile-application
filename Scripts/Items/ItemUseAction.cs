using System;
using Godot;

namespace GameApplication;

public sealed class ItemUseAction
{
    private readonly Action<ItemUseContext>? _completed;
    private readonly float[] _angles;

    public ItemPose Pose { get; }
    public Vector2 Pivot { get; }
    public Vector2 HandPosition { get; }
    public bool RepeatWhileHeld { get; }
    public float FrameRate { get; }
    public int FrameCount => _angles.Length;

    public ItemUseAction(ItemPose pose, bool repeatWhileHeld, float frameRate, float[] angles,
        Action<ItemUseContext>? completed = null, Vector2? pivot = null, Vector2? handPosition = null)
    {
        if (!float.IsFinite(frameRate) || frameRate <= 0)
            throw new ArgumentOutOfRangeException(nameof(frameRate));
        ArgumentOutOfRangeException.ThrowIfZero(angles.Length);
        Pose = pose;
        Pivot = pivot ?? new Vector2(-5, -3);
        HandPosition = handPosition ?? new Vector2(0, 7);
        RepeatWhileHeld = repeatWhileHeld;
        FrameRate = frameRate;
        _angles = angles;
        _completed = completed;
    }

    public static ItemUseAction Swing(ItemPose pose) =>
        new(pose, true, 18, [-175, -145, -115, -85, -55, -25]);

    public static ItemUseAction Drink(ItemPose pose, Action<ItemUseContext> completed) =>
        new(pose, false, 18, [-75, -85, -95], completed);

    public float GetRotation(int frame) => _angles[frame];

    public void Complete(ItemUseContext context) => _completed?.Invoke(context);
}
