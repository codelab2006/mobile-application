using System;
using Godot;

namespace GameApplication;

public interface ILightSource
{
    Color LightColor { get; }
    LightSettings Settings => LightSettings.Default;
}

// 同一光色可以使用不同的照明范围、强度和穿墙深度。
public sealed class LightSettings
{
    public static readonly LightSettings Default = new(160, 0.95f, 5);

    public float Radius { get; }
    public float Energy { get; }
    public int WallDepth { get; }

    public LightSettings(float radius, float energy, int wallDepth)
    {
        if (!float.IsFinite(radius) || radius <= 0)
            throw new ArgumentOutOfRangeException(nameof(radius));
        if (!(energy > 0 && energy <= 1))
            throw new ArgumentOutOfRangeException(nameof(energy));
        // R8 遮罩为未遮挡和完全遮挡各保留一个值。
        if (wallDepth < 0 || wallDepth > byte.MaxValue - 1)
            throw new ArgumentOutOfRangeException(nameof(wallDepth));

        Radius = radius;
        Energy = energy;
        WallDepth = wallDepth;
    }
}
