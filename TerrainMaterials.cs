using System;

namespace GameApplication;

public enum TerrainAtlas { Backdrop, Background, Foreground }

public readonly struct TerrainMaterial(TerrainAtlas atlas, int index, uint mapColor, bool solid)
{
    public TerrainAtlas Atlas { get; } = atlas;
    public int Index { get; } = index;
    public uint MapColor { get; } = mapColor;
    public bool IsSolid { get; } = solid;
    public bool IsDefined { get; } = true;
    public float AmbientDecay => IsSolid ? 0.35f : TerrainMaterials.WallDecay;
}

public static class TerrainMaterials
{
    public static readonly float WallDecay = 0.85f;
    private static readonly UnitFG[] Foregrounds = Enum.GetValues<UnitFG>();

    public static UnitFG NextForeground(UnitFG current)
    {
        var tile = Get(current);
        if (!tile.IsDefined)
            return UnitFG.None;

        foreach (var candidate in Foregrounds)
        {
            var next = Get(candidate);
            if (next.IsDefined && next.Atlas == tile.Atlas && next.Index == tile.Index + 1)
                return candidate;
        }
        return UnitFG.None;
    }

    // 地图颜色用 RGBA8 表示，透明像素留给未探索区域。
    public static TerrainMaterial Get(UnitSBG value) => value switch
    {
        UnitSBG.Black => new(TerrainAtlas.Backdrop, 1, 0x262326ffu, false),
        _ => default
    };

    public static TerrainMaterial Get(UnitBG value) => value switch
    {
        UnitBG.Dirt => new(TerrainAtlas.Background, 1, 0x524035ffu, false),
        UnitBG.Stone => new(TerrainAtlas.Background, 2, 0x535965ffu, false),
        _ => default
    };

    public static TerrainMaterial Get(UnitFG value) => value switch
    {
        UnitFG.Dirt => new(TerrainAtlas.Foreground, 1, 0x8c6642ffu, true),
        UnitFG.Stone => new(TerrainAtlas.Foreground, 2, 0x9299a3ffu, true),
        _ => default
    };

    public static TerrainMaterial Top(WorldUnit unit) =>
        unit.FG != UnitFG.None ? Get(unit.FG) : unit.BG != UnitBG.None ? Get(unit.BG) : Get(unit.SBG);

    public static uint MapColor(WorldUnit unit) => unit.SBG == UnitSBG.None ? 0x30506effu : Top(unit).MapColor;
}
