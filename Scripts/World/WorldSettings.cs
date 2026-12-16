using System;

namespace GameApplication;

public sealed class WorldSettings
{
    public static readonly WorldSettings Default = new(1200, 4200, 16);

    public int Rows { get; }
    public int Columns { get; }
    public int CellSize { get; }
    public int HorizonRow { get; }

    public WorldSettings(int rows, int columns, int cellSize, int? horizonRow = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rows);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(columns);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(cellSize);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(rows, int.MaxValue / cellSize);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(columns, int.MaxValue / cellSize);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(rows, Array.MaxLength / columns);
        HorizonRow = horizonRow ?? rows / 2;
        if (HorizonRow < 0 || HorizonRow >= rows)
            throw new ArgumentOutOfRangeException(nameof(horizonRow));

        Rows = rows;
        Columns = columns;
        CellSize = cellSize;
    }
}
