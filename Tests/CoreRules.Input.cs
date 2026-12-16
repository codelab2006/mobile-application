#if TOOLS
using System.Threading.Tasks;
using Godot;

namespace GameApplication.Tests;

public partial class CoreRules
{
    private void MoveMouse(Vector2 position)
    {
        using var motion = new InputEventMouseMotion { Position = position };
        _viewport.PushInput(motion, true);
    }

    private void Mouse(MouseButton button, Vector2 position, float factor = 1, bool ctrl = false)
    {
        using var input = new InputEventMouseButton
        {
            ButtonIndex = button, Position = position, Factor = factor, CtrlPressed = ctrl, Pressed = true
        };
        _viewport.PushInput(input, true);
        input.Pressed = false;
        _viewport.PushInput(input, true);
    }

    private sealed class TargetProbe(Item source, ItemUseAction action)
        : Item(source.Frames, source.Idle, source.Run)
    {
        public override ItemUseAction UseAction { get; } = action;
    }

    private async Task TestPause(Game game)
    {
        var map = game.GetNode<WorldMap>("MapLayer/WorldMap");
        Press(Key.M);
        Check(map.Visible && GetTree().Paused, "Map requests pause");
        using (game.Pause.Request())
        {
            Press(Key.Escape);
            await Tick(2);
            Check(!map.Visible && GetTree().Paused, "Closing map preserves another pause");
            Press(Key.M);
            Check(!map.Visible, "Paused gameplay cannot open the map");
        }
        Check(!GetTree().Paused, "Final request resumes gameplay");

        Press(Key.M);
        var other = game.Pause.Request();
        other.Dispose();
        other.Dispose();
        Check(GetTree().Paused, "Repeated release preserves map pause");
        map.QueueFree();
        await Tick(2);
        Check(!GetTree().Paused, "Removing an open map releases pause");

        GetTree().Paused = true;
        game.Pause.Request().Dispose();
        Check(GetTree().Paused, "Preserve pre-existing pause");
        GetTree().Paused = false;
    }

    private async Task TestFacing(Game game, Inventory inventory)
    {
        var player = game.GetNode<Player>("Player");
        var visual = player.GetNode<PlayerVisual>("Visual");
        var layer = game.GetNode<PlacementLayer>("Placements");
        var left = new Vector2(744, 515);
        var right = new Vector2(1100, 450);
        await Tick(12);
        Mouse(MouseButton.Right, left);
        Mouse(MouseButton.Right, right);
        await Tick(1);
        Check(!player.FacingLeft && !visual.FlipH && layer.GetChildCount() == 2, "Last click faces right without a second placement");
        Mouse(MouseButton.Left, left);
        await Tick(1);
        Check(player.FacingLeft && visual.FlipH, "Blocked swing can turn during placement");
        await Tick(12);
        Mouse(MouseButton.Right, right);
        await Tick(1);
        Check(!visual.FlipH && layer.GetChildCount() == 2, "Out-of-range placement still turns");
        Press(Key.Key0);
        Mouse(MouseButton.Left, left);
        await Tick(1);
        Check(inventory.Equipped == null && visual.FlipH, "Empty hand can turn");
        using var hold = new InputEventMouseButton { ButtonIndex = MouseButton.Right, Position = left, Pressed = true };
        _viewport.PushInput(hold, true);
        await Tick(1);
        MoveMouse(right);
        await Tick(1);
        Check(!visual.FlipH, "Empty hand follows held right button");
        MoveMouse(new Vector2(40, 40));
        await Tick(1);
        Check(!visual.FlipH, "Held pointer over inventory does not turn");
        MoveMouse(left);
        await Tick(1);
        Check(visual.FlipH, "Held pointer turns again after leaving inventory");
        hold.Pressed = false;
        _viewport.PushInput(hold, true);
        MoveMouse(right);
        await Tick(1);
        Check(visual.FlipH, "Pointer movement after release does not turn");
        Press(Key.F7);
        Mouse(MouseButton.Right, right);
        await Tick(1);
        Check(!visual.FlipH, "Edit click turns");
        Press(Key.F7);
        Input.ActionPress("move_right");
        Mouse(MouseButton.Right, left);
        await Tick(3);
        Input.ActionRelease("move_right");
        Check(!visual.FlipH && player.Velocity.X > 0, "Movement overrides opposite click on start");
        Mouse(MouseButton.Left, left);
        await Tick(1);
        Check(!visual.FlipH && player.Velocity.X > 0, "Coasting blocks click turn");
        await Tick(20);
        Mouse(MouseButton.Left, left);
        Press(Key.F7);
        await Tick(1);
        Check(visual.FlipH, "Stationary click before F7 is preserved");
        Press(Key.F7);
        Input.ActionPress("jump");
        Mouse(MouseButton.Right, right);
        await Tick(1);
        Input.ActionRelease("jump");
        Check(!visual.FlipH && player.Velocity.Y < 0, "Vertical jump allows click turn");
        Input.ActionPress("rise");
        Click(true);
        await Tick(1);
        MoveMouse(left);
        await Tick(1);
        Click(false);
        Input.ActionRelease("rise");
        Check(visual.FlipH && player.Velocity.X == 0 && player.Velocity.Y < 0, "Vertical flight allows click turn");
        await Tick(42);
        Mouse(MouseButton.Right, right);
        await Tick(1);
        Check(!visual.FlipH && player.Velocity.X == 0 && player.Velocity.Y > 0, "Vertical fall allows click turn");
        await Tick(40);
        Mouse(MouseButton.Left, left);
        await Tick(1);
        Mouse(MouseButton.Left, new Vector2(320, 40));
        await Tick(1);
        Check(visual.FlipH, "Inventory click does not turn");

        // 在玩家右侧搭一堵两格高的墙，顶部无法站立放置，两侧均可挂。
        Press(Key.Key5);
        Input.ActionPress("move_right");
        await Tick(2);
        Input.ActionRelease("move_right");
        Check(!player.FacingLeft && player.Velocity.X > 0, "Facing right before reversal");
        var wall = (player.Position / 16).Floor() + new Vector2(3, -1);
        var pointer = player.GetCanvasTransform() * (wall * 16 + Vector2.One * 8);
        Press(Key.F7);
        for (int i = 0; i < 3; i++)
        {
            Mouse(MouseButton.Left, pointer);
            Mouse(MouseButton.Left, pointer + Vector2.Up * 16);
        }
        Press(Key.F7);
        Input.ActionPress("move_left");
        int count = layer.GetChildCount();
        Mouse(MouseButton.Right, pointer);
        await Tick(1);
        Input.ActionRelease("move_left");
        Check(player.FacingLeft && visual.FlipH && layer.GetChildCount() == count + 1 &&
            layer.GetChild<PlacedTorch>(count).Position.X == (wall.X - 1) * 16,
            "Placement uses right-facing click before movement reverses facing");
    }

    private async Task TestInput(Game game, Inventory inventory)
    {
        var player = game.GetNode<Player>("Player");
        var visual = player.GetNode<PlayerVisual>("Visual");
        var equipment = visual.GetNode<PlayerEquipment>("Composite/Parts/Equipment");
        var camera = player.GetNode<WorldCamera>("Camera2D");
        var center = _viewport.GetVisibleRect().Size / 2;
        var right = center + Vector2.Right * 100;

        Press(Key.Key1);
        Mouse(MouseButton.WheelUp, right);
        await Tick(1);
        Check(inventory.Equipped == null, "Wrap to empty tenth slot");
        Mouse(MouseButton.WheelDown, right);
        await Tick(1);
        Check(inventory.Equipped is Blade, "Wrap back to first slot");
        Mouse(MouseButton.WheelUp, right, 0.75f);
        await Tick(1);
        Mouse(MouseButton.WheelDown, right, 0.75f);
        await Tick(1);
        Check(inventory.Equipped is Blade, "Opposite fractional scroll cancels");

        Press(Key.Key6);
        Mouse(MouseButton.WheelUp, right, 3);
        await Tick(1);
        Check(inventory.Equipped is Axe, "Three wheel steps");
        Mouse(MouseButton.WheelDown, right, 0.25f);
        await Tick(1);
        Check(inventory.Equipped is Axe, "No premature fractional step");
        Mouse(MouseButton.WheelDown, right, 0.75f);
        await Tick(1);
        Check(inventory.Equipped is Hammer, "Fraction across ticks");
        Mouse(MouseButton.WheelUp, right, 0.9f);
        await Tick(1);
        Mouse(MouseButton.WheelUp, right, 0.1f);
        await Tick(1);
        Check(inventory.Equipped is Axe, "Decimal steps reach one slot");
        Mouse(MouseButton.WheelDown, right, 0);
        await Tick(1);
        Check(inventory.Equipped is Hammer, "Direction-only wheel");
        Mouse(MouseButton.WheelUp, right, 2, true);
        await Tick(1);
        Check(camera.Zoom.X == 1.5f && inventory.Equipped is Hammer, "Ctrl zoom bypasses slots");
        Press(Key.F10);
        Check(camera.TopLevel && camera.Zoom.X == 1.5f, "Fixed camera keeps zoom");
        Press(Key.F10);
        Mouse(MouseButton.WheelDown, right, 2, true);

        // 先点击第三格，随后数字键选中第四格，滚轮回退一格，槽位点击应拿起铁斧。
        Mouse(MouseButton.Left, new Vector2(120, 40));
        Press(Key.Key4);
        Press(Key.Key1);
        Mouse(MouseButton.WheelUp, right);
        Mouse(MouseButton.Left, right);
        await Tick(1);
        Check(inventory.IsDragging && inventory.Equipped == null, "Resolve key, wheel, then slot");
        Mouse(MouseButton.Left, new Vector2(120, 40));
        await Tick(1);
        Mouse(MouseButton.Left, right);
        Press(Key.Key8);
        await Tick(1);
        Check(inventory.Equipped is HealthPotion && !inventory.IsDragging && equipment.RotationDegrees == 0,
            "Changed equipment rejects earlier click");

        Press(Key.Key1);
        Mouse(MouseButton.WheelDown, right, 4);
        Mouse(MouseButton.Left, new Vector2(320, 40));
        Mouse(MouseButton.Left, right);
        await Tick(4);
        Check(inventory.Equipped is HealthPotion && !visual.FlipH && Mathf.IsEqualApprox(equipment.RotationDegrees, -85),
            "World click uses final slot");
        Mouse(MouseButton.Left, center - Vector2.Right * 100);
        await Tick(1);
        Check(visual.FlipH && Mathf.IsEqualApprox(equipment.RotationDegrees, -85), "Turn without restarting");
        await Tick(5);
        Check(equipment.RotationDegrees == 0, "Original drink duration");

        // 用可观察的完成回调检查送达玩家的目标，保留背包中的原始道具。
        ItemUseContext? completed = null;
        var potion = inventory.Equipped!;
        player.Equip(new TargetProbe(potion, ItemUseAction.Drink(default, used => completed = used)));
        var left = center - Vector2.Right * 100;
        var first = game.GetNode<WorldInput>("WorldInput").MakeCanvasPositionLocal(left);
        Mouse(MouseButton.Left, left);
        Mouse(MouseButton.Left, right);
        await Tick(11);
        Check(completed?.Target == first && !visual.FlipH, "First target and last facing in one tick");
        player.Equip(potion);

        Mouse(MouseButton.WheelUp, right, 0.75f);
        await Tick(1);
        Press(Key.M);
        await Tick(2);
        var map = game.GetNode<WorldMap>("MapLayer/WorldMap");
        Mouse(MouseButton.WheelUp, center, 9);
        var pointer = center + new Vector2(70, 80);
        var anchor = map.CellAt(pointer);
        Mouse(MouseButton.WheelUp, pointer, 1.5f);
        Check(map.CellAt(pointer).DistanceTo(anchor) < 0.001f &&
            map.CellAt(center).DistanceTo(anchor) > 1, "Map zoom preserves pointer anchor");
        Press(Key.F10);
        Press(Key.Key2);
        Press(Key.Escape);
        await Tick(3);
        Check(!camera.TopLevel && inventory.Equipped is HealthPotion, "Map consumes gameplay input");
        Mouse(MouseButton.WheelUp, right, 0.25f);
        await Tick(1);
        Check(inventory.Equipped is HealthPotion, "Map clears pending fractional scroll");
    }
}
#endif
