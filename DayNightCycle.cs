using Godot;

namespace GameApplication;

public sealed class DayNightCycle
{
    private readonly double _daySeconds = 24;
    private double _hour = 6;
    private static readonly float Sunrise = 4.5f;
    private static readonly float Sunset = 19.5f;

    // 天空和环境光共享时刻，地平线的暖色过渡窗口更短。
    private static readonly (float Hour, Color Top, float Sky, float Ambient)[] Day =
    [
        (0, new Color("060a18"), 0.35f, 0),
        (3, new Color("060a18"), 0.35f, 0),
        (3.5f, new Color("12162c"), 0.40f, 0.1f),
        (4, new Color("232641"), 0.46f, 0.28f),
        (Sunrise, new Color("404470"), 0.55f, 0.45f),
        (6, new Color("4a92da"), 0.75f, 0.85f),
        (9, new Color("32a0eb"), 0.80f, 1),
        (12, new Color("2a96e6"), 0.80f, 1),
        (15, new Color("349be6"), 0.80f, 1),
        (18, new Color("4064a4"), 0.75f, 0.85f),
        (Sunset, new Color("44305c"), 0.55f, 0.45f),
        (20, new Color("232641"), 0.46f, 0.28f),
        (20.5f, new Color("12162c"), 0.40f, 0.1f),
        (21, new Color("060a18"), 0.35f, 0),
        (24, new Color("060a18"), 0.35f, 0)
    ];

    private static readonly (float Hour, Color Color)[] Horizon =
    [
        (0, new Color("0c1222")), (3, new Color("0c1222")),
        (3.5f, new Color("28233c")), (4, new Color("5c3a4e")),
        (Sunrise, new Color("ff8c50")), (5, new Color("aad7f4")),
        (9, new Color("aad7f4")), (12, new Color("a0d4f4")),
        (15, new Color("b2d6ee")), (19, new Color("9aaec6")),
        (Sunset, new Color("d29e8a")), (20, new Color("5c4658")),
        (20.5f, new Color("28233c")), (21, new Color("0c1222")),
        (24, new Color("0c1222"))
    ];

    public (bool IsDay, float Progress) GetOrbit()
    {
        float hour = (float)_hour;
        if (hour >= Sunrise && hour < Sunset)
            return (true, (hour - Sunrise) / (Sunset - Sunrise));

        // 月球轨道跨过午夜，升起到落下使用同一段连续时间。
        float elapsed = (hour - Sunset + 24) % 24;
        return (false, elapsed / (24 - Sunset + Sunrise));
    }

    public (Color Top, Color Horizon, float Ambient) Advance(double seconds)
    {
        _hour = (_hour + seconds * 24 / _daySeconds) % 24;
        float hour = (float)_hour;
        int i = 1;
        while (Day[i].Hour < hour)
            i++;
        var start = Day[i - 1];
        var end = Day[i];
        float t = Mathf.SmoothStep(start.Hour, end.Hour, hour);
        float sky = Mathf.Lerp(start.Sky, end.Sky, t);
        float ambient = Mathf.Lerp(start.Ambient, end.Ambient, t);

        int j = 1;
        while (Horizon[j].Hour < hour)
            j++;
        var from = Horizon[j - 1];
        var to = Horizon[j];
        float blend = Mathf.SmoothStep(from.Hour, to.Hour, hour);
        return (start.Top.Lerp(end.Top, t) * sky, from.Color.Lerp(to.Color, blend) * sky, ambient);
    }
}
