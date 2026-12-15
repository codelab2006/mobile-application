using Godot;

namespace GameApplication;

public partial class TerrainCollision : StaticBody2D
{
    // 只为玩家附近的地块复用碰撞形状，覆盖当前帧的位移和一格台阶。
    private readonly (uint Owner, bool Enabled)[,] _shapes = new (uint, bool)[7, 5];
    private Vector2I? _center;

    public void Initialize(int cellSize)
    {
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
                }
            }
        }
        _center = center;
    }
}
