using System;

namespace GameApplication;

public sealed class World
{
    private readonly WorldUnit[,] _units = new WorldUnit[1200, 4200];

    public event Action<int, int>? CellChanged;

    public int Revision { get; private set; }
    public int Rows => _units.GetLength(0);
    public int Columns => _units.GetLength(1);
    public int HorizonRow => Rows / 2;

    public int CellSize { get; } = 16;
    public int Width => Columns * CellSize;
    public int Height => Rows * CellSize;
    public int HorizonY => HorizonRow * CellSize;

    public WorldUnit this[int row, int column] => _units[row, column];

    public World()
    {
        // 地表以上保留数组默认值，三层均为 None。
        var ground = new WorldUnit(UnitSBG.Black, UnitBG.Dirt, UnitFG.Dirt);
        for (int row = HorizonRow; row < Rows; row++)
        {
            for (int column = 0; column < Columns; column++)
                _units[row, column] = ground;
        }
    }

    public bool HasTerrain(int row, int column)
    {
        // 地块按 SBG、BG、FG 逐层添加，SBG 最后移除。
        return Contains(row, column) && _units[row, column].SBG != UnitSBG.None;
    }

    public bool IsSolid(int row, int column)
    {
        return !Contains(row, column) || _units[row, column].FG != UnitFG.None;
    }

    public void AddLayer(int row, int column, bool allowForeground = true)
    {
        if (!Contains(row, column))
            return;

        ref var unit = ref _units[row, column];
        if (unit.SBG == UnitSBG.None)
            unit = new WorldUnit(UnitSBG.Black, unit.BG, unit.FG);
        else if (unit.BG == UnitBG.None)
            unit = new WorldUnit(unit.SBG, UnitBG.Dirt, unit.FG);
        else if (allowForeground && unit.FG == UnitFG.None)
            unit = new WorldUnit(unit.SBG, unit.BG, UnitFG.Dirt);
        else
            return;

        Revision++;
        CellChanged?.Invoke(row, column);
    }

    public void RemoveLayer(int row, int column)
    {
        if (!Contains(row, column))
            return;

        ref var unit = ref _units[row, column];
        if (unit.FG != UnitFG.None)
            unit = new WorldUnit(unit.SBG, unit.BG, UnitFG.None);
        else if (unit.BG != UnitBG.None)
            unit = new WorldUnit(unit.SBG, UnitBG.None, unit.FG);
        else if (unit.SBG != UnitSBG.None)
            unit = default;
        else
            return;

        Revision++;
        CellChanged?.Invoke(row, column);
    }

    private bool Contains(int row, int column)
    {
        return row >= 0 && row < Rows && column >= 0 && column < Columns;
    }
}
