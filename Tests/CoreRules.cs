#if TOOLS
using System;
using System.Threading.Tasks;
using Godot;

namespace GameApplication.Tests;

public partial class CoreRules : Node
{
    private SubViewport _viewport = null!;

    public override async void _Ready()
    {
        try
        {
            bool expectFailure = Array.Exists(OS.GetCmdlineUserArgs(), arg => arg == "--expect-load-failure");
            GetWindow().Size = new Vector2I(1600, 960);
            if (Array.Exists(OS.GetCmdlineUserArgs(), arg => arg == "--expect-scene-failure"))
            {
                var menu = GD.Load<PackedScene>("res://Menu.tscn").Instantiate<Menu>();
                AddChild(menu);
                var failure = menu.GetNode<Label>("Actions/Failure");
                Check(!failure.Visible, "Menu initially ready");
                await Tick(1);
                menu.GetNode<Button>("Actions/Start").EmitSignal(BaseButton.SignalName.Pressed);
                Check(failure.IsVisibleInTree() && failure.Text == "GAME_LOAD_FAILED", "Scene load error in menu");
                GD.Print("Core rules passed");
                GetTree().Quit();
                return;
            }
            var game = GD.Load<PackedScene>("res://Game.tscn").Instantiate<Game>();
            // 独立视口只接收测试投递的事件，桌面鼠标不能改变悬停控件。
            _viewport = new SubViewport
            {
                Size = new Vector2I(1600, 960),
                RenderTargetUpdateMode = SubViewport.UpdateMode.Always
            };
            AddChild(_viewport);
            _viewport.AddChild(game);
            var loading = game.GetNode<CanvasLayer>("Loading");
            var status = loading.GetNode<Label>("Status");
            var inventory = game.GetNode<Inventory>("InventoryLayer/Inventory");
            ulong deadline = Time.GetTicksMsec() + 10000;
            while (loading.Visible && status.Text != "GAME_LOAD_FAILED" && Time.GetTicksMsec() < deadline)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            if (expectFailure)
            {
                Check(loading.Visible && status.Text == "GAME_LOAD_FAILED", "Missing resource must keep failure overlay");
                Press(Key.F10);
                Press(Key.M);
                Mouse(MouseButton.WheelUp, new Vector2(800, 450), 2, true);
                await Tick(2);
                var camera = game.GetNodeOrNull<WorldCamera>("Player/Camera2D");
                Check(!GetTree().Paused && !game.CanProcess() && !game.GetNode<WorldMap>("MapLayer/WorldMap").CanProcess()
                    && (camera == null || (!camera.TopLevel && camera.Zoom == Vector2.One)), "Failed game ignores input");
                Check(!inventory.Visible && !game.IsPhysicsProcessing() &&
                    game.GetNodeOrNull<Player>("Player")?.IsPhysicsProcessing() != true,
                    "Failed initialization must not start gameplay");
            }
            else
            {
                Check(!loading.Visible && inventory.Visible && inventory.GetNode<TextureButton>("Toggle").TextureNormal != null,
                    "Inventory must be ready on startup");
                TestWorld();
                TestMapView();
                await TestTerrainRendering();
                TestDayNight();
                TestPlayback(game.GetNode<Player>("Player"));
                await TestGame(game, inventory);
                await TestInput(game, inventory);
                _viewport.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await Tick(1);
                await TestPhysics();
            }
            GD.Print("Core rules passed");
            GetTree().Quit();
        }
        catch (Exception exception)
        {
            GD.PushError(exception.ToString());
            GetTree().Quit(1);
        }
    }

    private static void TestWorld()
    {
        var world = new World();
        TestTerrain(world);
        TestTorchMask(world);
        int revision = world.Revision;
        int changes = 0;
        world.CellChanged += (row, column) =>
        {
            Check(row == 0 && column == 1, "Cell event coordinates");
            changes++;
        };
        Check(world.IsSolid(-1, 1) && world.IsSolid(world.HorizonRow, 1), "Boundary and ground collision");
        world.AddLayer(-1, 1);
        world.AddLayer(0, 1);
        Check(world.HasTerrain(0, 1) && world[0, 1].BG == UnitBG.None, "SBG first");
        world.AddLayer(0, 1);
        world.AddLayer(0, 1, allowForeground: false);
        Check(world[0, 1].BG == UnitBG.Dirt && !world.IsSolid(0, 1), "Blocked foreground");
        world.AdvanceEdit(0, 1, true);
        world.AdvanceEdit(0, 1, false);
        Check(world[0, 1].FG == UnitFG.Dirt && changes == 3, "First foreground is dirt, blocked edit keeps it");
        world.AdvanceEdit(0, 1, true);
        Check(world[0, 1].FG == UnitFG.Stone && world.IsSolid(0, 1) && changes == 4, "Next foreground is stone");
        world.AdvanceEdit(0, 1, true);
        Check(world[0, 1].FG == UnitFG.Stone && changes == 4 && world.Revision == revision + 4,
            "No edit beyond last foreground");
        world.RemoveLayer(0, 1);
        Check(!world.IsSolid(0, 1) && world[0, 1].BG == UnitBG.Dirt, "Foreground removed first");
        world.RemoveLayer(0, 1);
        Check(world.HasTerrain(0, 1) && world[0, 1].BG == UnitBG.None, "Background removed second");
        world.RemoveLayer(0, 1);
        world.RemoveLayer(0, 1);
        Check(!world.HasTerrain(0, 1) && changes == 7 && world.Revision == revision + 7, "Only actual edits notify");
    }

    private static void TestDayNight()
    {
        var cycle = new DayNightCycle();
        var start = cycle.Advance(0);
        Check(cycle.Advance(3).Ambient == 1, "Morning daylight");
        Check(cycle.Advance(12).Ambient == 0 && !cycle.GetOrbit().IsDay, "Night");
        cycle.Advance(3);
        Check(Mathf.IsEqualApprox(cycle.GetOrbit().Progress, 0.5f), "Midnight orbit");
        Check(cycle.Advance(6) == start, "Full cycle");
    }

    private static void TestPlayback(Player player)
    {
        var context = new ItemUseContext(player, new Vector2(45, 60), new Vector2I(2, 3));
        int completed = 0;
        var drink = ItemUseAction.Drink(default, used =>
        {
            Check(used.User == player && used.Target == context.Target && used.Cell == context.Cell, "Original target");
            completed++;
        });
        var playback = new ItemUsePlayback();
        Check(!playback.TryStart(null, context) && playback.TryStart(drink, context), "Only usable equipment can start");
        Check(!playback.TryStart(drink, default) && playback.RotationDegrees == -75, "No overlapping actions");
        playback.Advance(1f / 18);
        Check(playback.RotationDegrees == -85, "Drink frame two");
        playback.Cancel();
        playback.Advance(1);
        Check(completed == 0 && playback.TryStart(drink, context), "Cancel without completion");
        playback.Advance(2f / 18);
        Check(playback.RotationDegrees == -95 && completed == 0, "Drink frame three");
        playback.Advance(1f / 18);
        playback.Advance(1);
        Check(completed == 1 && playback.Current == null, "Complete exactly once");
        var custom = new ItemUseAction(default, true, 2, [20, 40]);
        Check(playback.TryStart(custom, context) && playback.Advance(0.5f) && playback.RotationDegrees == 40,
            "Custom frame rate and rotation");
        Check(playback.Advance(2) && playback.Current == null, "Large time step");
    }

    private static void TestSlots(Item first, Item second)
    {
        var slots = new InventorySlots(2, 2);
        slots.SetItem(0, 0, first);
        slots.SetItem(1, 1, second);
        int changes = 0;
        slots.EquipmentChanged += _ => changes++;
        slots.QueueClick(1, 1, true);
        slots.QueueClick(0, 0, true);
        Check(slots.Preview(0) == (second, true) && slots.Equipped == first && slots.Dragged == null,
            "Preview must not commit swaps");
        slots.ApplyInput(0);
        Check(slots.Equipped == second && slots.Dragged == first && changes == 1, "Commit swap once");
        slots.QueueClick(0, 1, false);
        slots.QueueClick(0, 1, false);
        slots.ApplyInput(0);
        Check(slots.Selected == 1 && slots.Equipped == first && slots.Dragged == null, "Select then place");
    }

    private async Task TestGame(Game game, Inventory inventory)
    {
        await Tick(60);
        var player = game.GetNode<Player>("Player");
        var equipment = player.GetNode<PlayerEquipment>("Visual/Composite/Parts/Equipment");
        var blade = inventory.Equipped!;
        Check(blade is Blade && blade.UseAction is { RepeatWhileHeld: true, FrameCount: 6 }, "Default blade");
        MoveMouse(new Vector2(900, 450));
        Click(true);
        await Tick(22);
        Check(equipment.RotationDegrees < -170, "Held swing repeats");
        MoveMouse(new Vector2(40, 40));
        await Tick(22);
        Check(_viewport.GuiGetHoveredControl() == inventory && equipment.RotationDegrees == 0, "UI blocks held repeat");
        MoveMouse(new Vector2(900, 450));
        await Tick(2);
        Check(_viewport.GuiGetHoveredControl() == null && equipment.RotationDegrees < -170, "Leave UI to resume");
        Click(false);
        Press(Key.Key6);
        await Tick(1);
        Check(inventory.Equipped is HealthPotion { Size: PotionSize.Large, UseAction.RepeatWhileHeld: false }
            && equipment.RotationDegrees == 0, "Switch cancels swing");
        TestSlots(blade, inventory.Equipped!);
        Click(true);
        await Tick(4);
        float angle = equipment.RotationDegrees;
        Press(Key.M);
        await Tick(20);
        Check(GetTree().Paused && Mathf.IsEqualApprox(angle, -85) && equipment.RotationDegrees == angle,
            "Map pauses drink");
        Press(Key.M);
        await Tick(12);
        Check(!GetTree().Paused && equipment.RotationDegrees == 0, "Resume and finish");
        Click(false);
        Click(true);
        await Tick(14);
        Check(equipment.RotationDegrees == 0, "Held drink does not repeat");
        Click(false);
        Press(Key.Key5);
        await Tick(1);
        Click(true);
        await Tick(2);
        Check(player.GetNode<TorchLight>("TorchLight").Enabled && equipment.RotationDegrees < -170,
            "Torch stays lit during swing");
        Click(false);
    }

    private async Task Tick(int count)
    {
        for (int i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    private void Press(Key key)
    {
        _viewport.PushInput(new InputEventKey { Keycode = key, Pressed = true }, true);
        _viewport.PushInput(new InputEventKey { Keycode = key }, true);
    }

    private void Click(bool pressed)
    {
        _viewport.PushInput(new InputEventMouseButton
        {
            ButtonIndex = MouseButton.Left, Pressed = pressed, Position = new Vector2(900, 450)
        }, true);
    }

    private static void Check(bool passed, string message)
    {
        if (!passed)
            throw new InvalidOperationException(message);
    }
}
#endif
