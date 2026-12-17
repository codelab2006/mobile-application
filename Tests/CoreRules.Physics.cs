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
        var movement = new PlayerMovement();
        float dt = 1f / 60;
        Check(movement.NextVelocity(Vector2.Zero, 0, true, true, false, dt).Y == -350 &&
            movement.NextVelocity(Vector2.Zero, 0, true, false, true, dt).Y == -365, "Jump adds speed after gravity");
        var world = new World();
        var terrain = new TerrainCollision();
        var player = GD.Load<PackedScene>("res://Scenes/Player.tscn").Instantiate<Player>();
        AddChild(terrain);
        AddChild(player);
        player.Initialize(world, terrain, GD.Load<Texture2D>("res://Assets/Effects/dust-puff.png"));

        Check(terrain.GetShapeOwners().Length == 35, "Default collision coverage");
        using (var wide = new RectangleShape2D { Size = new Vector2(64, 53) })
        {
            var expanded = new TerrainCollision();
            AddChild(expanded);
            _ = new PlayerCollision(player, wide, expanded, world, 800);
            Check(expanded.GetShapeOwners().Length == 49, "Wide player needs seven columns");
            expanded.Free();
        }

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
        // 脚底离地 0.5 像素，仍处于下落状态。远处编辑不应提前触发跳跃。
        foreach (var (edit, reattach) in new[] { (false, false), (true, false), (true, true) })
        {
            player.Position = new Vector2(1200, world.HorizonY - 100);
            player.Velocity = Vector2.Zero;
            await Tick(2);
            player.Position = new Vector2(1200, world.HorizonY - 30);
            player.Velocity = Vector2.Down * 170;
            await Tick(1);
            Check(!player.IsOnFloor() && player.Velocity.Y == 180, "Falling just above ground");
            if (reattach)
                RemoveChild(player);
            if (edit)
                world.AddLayer(0, 0);
            if (reattach)
                AddChild(player);
            SendKey(GetViewport(), Key.Space, true);
            await Tick(1);
            SendKey(GetViewport(), Key.Space, false);
            Check(player.IsOnFloor() && player.Velocity.Y == 0, $"No early jump, edit={edit}, reattach={reattach}");
        }

        await Land(87);
        RemoveChild(player);
        world.RemoveLayer(ground, 86);
        world.RemoveLayer(ground, 87);
        AddChild(player);
        SendKey(GetViewport(), Key.Space, true);
        SendKey(GetViewport(), Key.Space, false);
        await Tick(1);
        Check(player.Velocity.Y > 0, "Removed support while detached prevents jump");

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
        SendKey(GetViewport(), Key.Space, true);
        await Tick(1);
        SendKey(GetViewport(), Key.Space, false);
        Check(player.Velocity.Y > 0 && !player.IsOnFloor(), "No jump after stepping off platform");

        await Land(100);
        world.RemoveLayer(ground, 99);
        world.RemoveLayer(ground, 100);
        SendKey(GetViewport(), Key.Space, true);
        await Tick(1);
        SendKey(GetViewport(), Key.Space, false);
        Check(player.Velocity.Y > 0 && !player.IsOnFloor(), "Removed support cannot launch a jump");

        await Land(105);
        var torch = Torch.CreateYellow(GD.Load<Texture2D>("res://Assets/Items/torches.png"),
            GD.Load<Texture2D>("res://Assets/Player/player-hold-hand-extended-2.png"));
        var dig = new ItemUseAction(default, false, 60, [0], _ =>
        {
            world.RemoveLayer(ground, 104);
            world.RemoveLayer(ground, 105);
        });
        player.Equip(new TargetProbe(torch, dig));
        Check(player.TryUseItem(player.Position, ItemActionSlot.Primary), "Begin digging under player");
        SendKey(GetViewport(), Key.Space, true);
        await Tick(1);
        SendKey(GetViewport(), Key.Space, false);
        Check(!world.IsSolid(ground, 104) && !world.IsSolid(ground, 105) &&
            player.Velocity.Y > 0 && !player.IsOnFloor(), "Completion removes support before jump");
        player.Equip(null);

        await Land(110);
        world.RemoveLayer(ground, 110);
        SendKey(GetViewport(), Key.Space, true);
        await Tick(1);
        SendKey(GetViewport(), Key.Space, false);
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
            SendKey(GetViewport(), Key.D, true);
            await Tick(14);
            SendKey(GetViewport(), Key.D, false);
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
