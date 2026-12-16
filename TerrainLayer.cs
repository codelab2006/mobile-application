namespace GameApplication;

// 构造入口只接受一层，default 表示空层。
public readonly struct TerrainLayer
{
    public UnitSBG SBG { get; }
    public UnitBG BG { get; }
    public UnitFG FG { get; }

    private TerrainLayer(UnitSBG sbg, UnitBG bg, UnitFG fg)
    {
        SBG = sbg;
        BG = bg;
        FG = fg;
    }

    public static TerrainLayer Backdrop(UnitSBG material) => new(material, default, default);
    public static TerrainLayer Background(UnitBG material) => new(default, material, default);
    public static TerrainLayer Foreground(UnitFG material) => new(default, default, material);
}
