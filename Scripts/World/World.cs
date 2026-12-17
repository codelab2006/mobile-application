using System;
using System.Collections.Generic;
using Godot;

namespace GameApplication;

public sealed class World
{
    private readonly WorldUnit[,] _units;
    private readonly Dictionary<Vector2I, int> _chunkRevisions = [];
    private static readonly int ChunkSize = 32;

    public event Action<int, int>? CellChanged;

    public WorldPlacement Placement { get; }
    public int Revision { get; private set; }
    public int Rows => _units.GetLength(0);
    public int Columns => _units.GetLength(1);
    public int HorizonRow { get; }
    public int CellSize { get; }
    public int Width => Columns * CellSize;
    public int Height => Rows * CellSize;
    public int HorizonY => HorizonRow * CellSize;

    public WorldUnit this[int row, int column] => _units[row, column];

    public World() : this(WorldSettings.Default) { }

    public World(WorldSettings settings)
    {
        _units = WorldGenerator.Generate(settings);
        HorizonRow = settings.HorizonRow;
        CellSize = settings.CellSize;
        Placement = new WorldPlacement(this);
    }

    // 格坐标 X 为列，Y 为行。负坐标也向下取整，边界由调用者判断。
    public Vector2I PositionToCell(Vector2 position) => PositionToCell(position, CellSize);
    public static Vector2I PositionToCell(Vector2 position, int cellSize) => (Vector2I)(position / cellSize).Floor();
    public Vector2 CellToPosition(Vector2I cell) => (Vector2)cell * CellSize;
    public Vector2 CellCenter(Vector2I cell) => CellToPosition(cell) + Vector2.One * (CellSize / 2f);
    public Rect2 CellBounds(Vector2I cell) => new(CellToPosition(cell), Vector2.One * CellSize);
    public Rect2 CellBounds(Rect2I cells) => new(CellToPosition(cells.Position), (Vector2)cells.Size * CellSize);

    public static Vector2I ChunkAt(Vector2I cell) => cell / ChunkSize;

    public bool HasChangesSince(Rect2I cells, int revision)
    {
        if (revision == Revision)
            return false;
        if (revision < 0 || revision > Revision)
            return true;

        var area = cells.Intersection(new Rect2I(0, 0, Columns, Rows));
        if (!area.HasArea())
            return false;
        var first = ChunkAt(area.Position);
        var last = ChunkAt(area.End - Vector2I.One);
        for (int y = first.Y; y <= last.Y; y++)
            for (int x = first.X; x <= last.X; x++)
                if (_chunkRevisions.GetValueOrDefault(new Vector2I(x, y)) > revision)
                    return true;
        return false;
    }

    public bool HasTerrain(int row, int column)
    {
        // 地块按 SBG、BG、FG 逐层添加，SBG 最后移除。
        return Contains(row, column) && _units[row, column].SBG != UnitSBG.None;
    }

    public bool IsSolid(int row, int column)
    {
        return !Contains(row, column) || TerrainMaterials.Get(_units[row, column].FG).IsSolid;
    }

    public void AdvanceEdit(int row, int column, bool allowForeground)
    {
        if (!Contains(row, column))
            return;

        var unit = _units[row, column];
        if (unit.FG == UnitFG.None)
        {
            AddLayer(row, column, allowForeground);
            return;
        }

        if (!allowForeground)
            return;

        var next = TerrainMaterials.NextForeground(unit.FG);
        if (next != UnitFG.None)
            SetCell(row, column, new WorldUnit(unit.SBG, unit.BG, next));
    }

    public void AddLayer(int row, int column, bool allowForeground = true)
    {
        if (!Contains(row, column))
            return;

        var unit = _units[row, column];
        var layer = unit.SBG == UnitSBG.None ? TerrainLayer.Backdrop(UnitSBG.Black)
            : unit.BG == UnitBG.None ? TerrainLayer.Background(UnitBG.Dirt)
            : TerrainLayer.Foreground(UnitFG.Dirt);
        TryAddLayer(row, column, layer, allowForeground);
    }

    // 每次只接受下一层的单种材料，避免绕过 SBG → BG → FG 的约束。
    public bool TryAddLayer(int row, int column, TerrainLayer layer, bool allowForeground = true)
    {
        if (!Contains(row, column))
            return false;

        var unit = _units[row, column];
        if (unit.SBG == UnitSBG.None && TerrainMaterials.Get(layer.SBG).IsDefined)
            SetCell(row, column, new WorldUnit(layer.SBG, default, default));
        else if (unit.SBG != UnitSBG.None && unit.BG == UnitBG.None &&
            TerrainMaterials.Get(layer.BG).IsDefined)
            SetCell(row, column, new WorldUnit(unit.SBG, layer.BG, UnitFG.None));
        else if (allowForeground && unit.BG != UnitBG.None && unit.FG == UnitFG.None &&
            TerrainMaterials.Get(layer.FG).IsDefined && Placement.GetAt(new(column, row)) == null)
            SetCell(row, column, new WorldUnit(unit.SBG, unit.BG, layer.FG));
        else
            return false;

        return true;
    }

    public void RemoveLayer(int row, int column) => TryRemoveLayer(row, column, out _);

    public bool TryRemoveLayer(int row, int column, out TerrainLayer removed)
    {
        removed = default;
        if (!HasTerrain(row, column))
            return false;

        var unit = _units[row, column];
        if (unit.FG != UnitFG.None)
        {
            removed = TerrainLayer.Foreground(unit.FG);
            SetCell(row, column, new WorldUnit(unit.SBG, unit.BG, default));
        }
        else if (unit.BG != UnitBG.None)
        {
            removed = TerrainLayer.Background(unit.BG);
            SetCell(row, column, new WorldUnit(unit.SBG, default, default));
        }
        else
        {
            removed = TerrainLayer.Backdrop(unit.SBG);
            SetCell(row, column, default);
        }
        return true;
    }

    private void SetCell(int row, int column, WorldUnit unit)
    {
        _units[row, column] = unit;
        Revision++;
        _chunkRevisions[ChunkAt(new Vector2I(column, row))] = Revision;
        var notifications = new CommitNotifications();
        notifications.Send(CellChanged, row, column);
        notifications.ThrowIfFailed();
    }

    public bool Contains(int row, int column)
    {
        return row >= 0 && row < Rows && column >= 0 && column < Columns;
    }
}
