using Godot;

namespace GameApplication;

public sealed class TorchDefinition
{
    public static readonly TorchDefinition Yellow = new(0, Color.Color8(255, 215, 140));
    public static readonly TorchDefinition Blue = new(1, Color.Color8(100, 170, 255));
    public static readonly TorchDefinition Red = new(2, Color.Color8(255, 66, 76));

    // 图集行号与光色独立，同色只占用一个光照通道。
    public static readonly TorchDefinition[] All = [Yellow, Blue, Red];

    public int AtlasRow { get; }
    public Color LightColor { get; }

    private TorchDefinition(int atlasRow, Color lightColor)
    {
        AtlasRow = atlasRow;
        LightColor = lightColor;
    }
}
