#if TOOLS
using System.Threading.Tasks;
using Godot;

namespace GameApplication.Tests;

public partial class CoreRules
{
    private static void Fill(World world, int row, int column)
    {
        for (int i = 0; i < 3; i++)
            world.AddLayer(row, column);
    }

    private static void TestDust(PlayerDust dust)
    {
        var step = Vector2.Right * 10;
        dust.Advance(0.05f, Vector2.Zero, step, 200, true);
        Check(dust.CountActivePuffs() == 0, "No dust below threshold");
        dust.Advance(0.04f, Vector2.Zero, step, 250, true);
        Check(dust.CountActivePuffs() == 2, "Two puffs per ten units");
        dust.Advance(0.4f, step, step, 0, false);
        Check(dust.CountActivePuffs() == 2, "Existing dust persists in air");
        dust.Advance(0.4f, step, step, 0, true);
        Check(dust.CountActivePuffs() == 0, "Dust expires after stopping");

        // 0.45 秒内生成 72 团，尚未自然消散时允许复用最老的粒子。
        for (int i = 0; i < 36; i++)
            dust.Advance(0.0125f, step * i, step * (i + 1), 800, true);
        Check(dust.CountActivePuffs() == 64, "Fast run reuses the bounded pool");
        dust.Advance(0.8f, step, step, 0, true);
        Check(dust.CountActivePuffs() == 0, "Reused particles expire");
    }

    private async Task TestPhysics()
    {
        var world = new World();
        var terrain = new TerrainCollision();
        var player = GD.Load<PackedScene>("res://Player.tscn").Instantiate<Player>();
        AddChild(terrain);
        AddChild(player);
        player.Initialize(world, terrain, GD.Load<Texture2D>("res://Assets/Effects/dust-puff.png"));

        player.SetPhysicsProcess(true);
        TestDust(player.GetNode<PlayerDust>("Dust"));

        async Task Land(int column)
        {
            player.Position = new Vector2(column * world.CellSize, world.HorizonY - 28);
            player.Velocity = Vector2.Zero;
            await Tick(8);
            Check(player.IsOnFloor(), "Land before physics test");
        }

        int ground = world.HorizonRow;
        await Land(90);
        world.RemoveLayer(ground, 90);
        world.RemoveLayer(ground, 91);
        player.Position += Vector2.Right * 11;
        await Tick(3);
        Check(player.IsOnFloor(), "Narrow support before pixel step");
        Input.ParseInputEvent(new InputEventKey { Keycode = Key.Right, Pressed = true });
        Input.FlushBufferedEvents();
        await Tick(2);
        Input.ParseInputEvent(new InputEventKey { Keycode = Key.Right });
        Input.FlushBufferedEvents();
        Check(player.Position.X > 90 * world.CellSize + 11.5f, "Pixel step cleared platform");
        Input.ActionPress("jump");
        await Tick(1);
        Input.ActionRelease("jump");
        Check(player.Velocity.Y > 0 && !player.IsOnFloor(), "No jump after stepping off platform");

        await Land(100);
        world.RemoveLayer(ground, 99);
        world.RemoveLayer(ground, 100);
        Input.ActionPress("jump");
        await Tick(1);
        Input.ActionRelease("jump");
        Check(player.Velocity.Y > 0 && !player.IsOnFloor(), "Removed support cannot launch a jump");

        await Land(110);
        world.RemoveLayer(ground, 110);
        Input.ActionPress("jump");
        await Tick(1);
        Input.ActionRelease("jump");
        Check(player.Velocity.Y < 0, "Remaining support allows a jump");

        async Task Obstacle(int column, bool high, bool ceiling)
        {
            Fill(world, ground - 1, column + 1);
            if (high)
                Fill(world, ground - 2, column + 1);
            if (ceiling)
                Fill(world, ground - 5, column);
            await Land(column);
            var start = player.Position;
            Input.ActionPress("move_right");
            await Tick(14);
            Input.ActionRelease("move_right");
            if (high || ceiling)
                Check(player.Position.X <= start.X + 4.6f && player.Position.Y > start.Y - 1,
                    $"Blocked step high={high} ceiling={ceiling}");
            else
                Check(player.Position.X > start.X + 5 && player.Position.Y < start.Y - 15, "Step up one tile");
        }

        await Obstacle(120, false, false);
        await Obstacle(130, true, false);
        await Obstacle(140, false, true);

        async Task Hit(Vector2 position, Vector2 speed, Vector2 normal, float boundary)
        {
            player.Position = position;
            player.Velocity = speed;
            await Tick(1);
            float edge = player.Position.Dot(normal) - (normal.X == 0 ? 26.5f : 11.5f);
            Check(Mathf.Abs(edge - boundary) < 0.2f && player.Velocity.Dot(normal) >= 0,
                $"Fast collision {normal} at {boundary}, got {edge}, {player.Velocity}");
        }

        await Hit(new Vector2(18, 300), Vector2.Left * 800, Vector2.Right, 0);
        await Hit(new Vector2(world.Width - 18, 300), Vector2.Right * 800, Vector2.Left, -world.Width);
        await Hit(new Vector2(200, 32), Vector2.Up * 800, Vector2.Down, 0);
        await Hit(new Vector2(200, world.HorizonY - 32), Vector2.Down * 800, Vector2.Up, -world.HorizonY);
        for (int row = world.Rows - 6; row < world.Rows; row++)
            for (int col = 10; col <= 14; col++)
                world.RemoveLayer(row, col);
        await Hit(new Vector2(200, world.Height - 32), Vector2.Down * 800, Vector2.Up, -world.Height);
    }
}
#endif
