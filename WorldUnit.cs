namespace GameApplication;

public enum UnitSBG : byte
{
    None,
    Black
}

public enum UnitBG : byte
{
    None,
    Dirt,
    Stone
}

public enum UnitFG : byte
{
    None,
    Dirt,
    Stone
}

public readonly struct WorldUnit(UnitSBG sbg, UnitBG bg, UnitFG fg)
{
    public UnitSBG SBG { get; } = sbg;
    public UnitBG BG { get; } = bg;
    public UnitFG FG { get; } = fg;
}
