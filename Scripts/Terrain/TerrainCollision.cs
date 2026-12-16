using Godot;

namespace GameApplication;

public partial class TerrainCollision : StaticBody2D
{
    // 只为玩家附近的地块复用碰撞形状，覆盖当前帧的位移和一格台阶。
    private (uint Owner, bool Enabled)[,] _shapes = null!;
    private Vector2I? _center;
#if DEBUG
    private bool _showCollisionCells;
    private int _cellSize;
#endif

    public void Initialize(int cellSize, Vector2I radius)
    {
        _shapes = new (uint, bool)[radius.Y * 2 + 1, radius.X * 2 + 1];
#if DEBUG
        _cellSize = cellSize;
#endif
        var shape = new RectangleShape2D { Size = Vector2.One * cellSize };
        for (int row = 0; row < _shapes.GetLength(0); row++)
        {
            for (int column = 0; column < _shapes.GetLength(1); column++)
            {
                uint owner = CreateShapeOwner(this);
                ShapeOwnerAddShape(owner, shape);
                ShapeOwnerSetDisabled(owner, true);
                _shapes[row, column].Owner = owner;
            }
        }
    }

    public void UpdateAround(World world, Vector2 position)
    {
        var center = (Vector2I)(position / world.CellSize).Floor();
        int height = _shapes.GetLength(0);
        int width = _shapes.GetLength(1);
        var first = center - new Vector2I(width / 2, height / 2);
        bool changed = _center != center;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                var cell = first + new Vector2I(x, y);
                bool solid = world.IsSolid(cell.Y, cell.X);
                ref var shape = ref _shapes[y, x];
                if (solid && (_center != center || !shape.Enabled))
                {
                    var origin = ((Vector2)cell + Vector2.One / 2) * world.CellSize;
                    ShapeOwnerSetTransform(shape.Owner, new Transform2D(0, origin));
                }

                if (shape.Enabled != solid)
                {
                    ShapeOwnerSetDisabled(shape.Owner, !solid);
                    shape.Enabled = solid;
                    changed = true;
                }
            }
        }
        _center = center;
#if DEBUG
        if (_showCollisionCells && changed)
            QueueRedraw();
#endif
    }

#if DEBUG
    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Keycode: Key.F3, Pressed: true, Echo: false })
            return;

        _showCollisionCells = !_showCollisionCells;
        QueueRedraw();
        GetViewport().SetInputAsHandled();
    }

    public override void _Draw()
    {
        if (!_showCollisionCells || _center is not Vector2I center)
            return;

        var size = new Vector2I(_shapes.GetLength(1), _shapes.GetLength(0));
        var first = center - size / 2;
        var cellSize = Vector2.One * _cellSize;
        var highlight = new Color(0f, 0.95f, 1f, 0.45f);
        var grid = new Color(0.5f, 0.94f, 1f, 0.35f);
        for (int y = 0; y < size.Y; y++)
        {
            for (int x = 0; x < size.X; x++)
            {
                var rect = new Rect2((first + new Vector2I(x, y)) * _cellSize, cellSize);
                if (_shapes[y, x].Enabled)
                    DrawRect(rect, highlight);
                DrawRect(rect, grid, false);
            }
        }
    }
#endif
}
