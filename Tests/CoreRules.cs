#if TOOLS
using System;
using System.Threading.Tasks;
using Godot;

namespace GameApplication.Tests;

public partial class CoreRules : Node
{
    public override async void _Ready()
    {
        try
        {
            bool expectFailure = Array.Exists(OS.GetCmdlineUserArgs(), arg => arg == "--expect-load-failure");
            var game = GD.Load<PackedScene>("res://Game.tscn").Instantiate<Game>();
            AddChild(game);
            var loading = game.GetNode<CanvasLayer>("Loading");
            var status = loading.GetNode<Label>("Status");
            var inventory = game.GetNode<Inventory>("InventoryLayer/Inventory");
            ulong deadline = Time.GetTicksMsec() + 10000;
            while (loading.Visible && status.Text != "GAME_LOAD_FAILED" && Time.GetTicksMsec() < deadline)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            if (expectFailure)
            {
                Check(loading.Visible && status.Text == "GAME_LOAD_FAILED", "Missing texture must keep failure overlay");
                Check(!inventory.Visible && !game.GetNode<Player>("Player").IsPhysicsProcessing(),
                    "Failed initialization must not start gameplay");
            }
            else
            {
                Check(!loading.Visible && inventory.Visible && inventory.GetNode<TextureButton>("Toggle").TextureNormal != null,
                    "Inventory must be ready on startup");
                TestWorld();
                TestDayNight();
                TestPlayback();
                await TestGame(game, inventory);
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
        world.AddLayer(0, 1);
        world.AddLayer(0, 1);
        Check(world.IsSolid(0, 1), "Foreground collision");
        world.RemoveLayer(0, 1);
        Check(!world.IsSolid(0, 1) && world[0, 1].BG == UnitBG.Dirt, "Foreground removed first");
        world.RemoveLayer(0, 1);
        Check(world.HasTerrain(0, 1) && world[0, 1].BG == UnitBG.None, "Background removed second");
        world.RemoveLayer(0, 1);
        world.RemoveLayer(0, 1);
        Check(!world.HasTerrain(0, 1) && changes == 6 && world.Revision == 6, "Only actual edits notify");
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

    private static void TestPlayback()
    {
        int completed = 0;
        var drink = ItemUseAction.Drink(default, () => completed++);
        var playback = new ItemUsePlayback();
        Check(!playback.TryStart(null) && playback.TryStart(drink), "Only usable equipment can start");
        Check(!playback.TryStart(drink) && playback.RotationDegrees == -75, "No overlapping actions");
        playback.Advance(1f / 18);
        Check(playback.RotationDegrees == -85, "Drink frame two");
        playback.Cancel();
        playback.Advance(1);
        Check(completed == 0 && playback.TryStart(drink), "Cancel without completion");
        playback.Advance(2f / 18);
        Check(playback.RotationDegrees == -95 && completed == 0, "Drink frame three");
        playback.Advance(1f / 18);
        playback.Advance(1);
        Check(completed == 1 && playback.Current == null, "Complete exactly once");
        var custom = new ItemUseAction(default, true, 2, [20, 40]);
        Check(playback.TryStart(custom) && playback.Advance(0.5f) && playback.RotationDegrees == 40,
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
        Click(true);
        await Tick(22);
        Check(equipment.RotationDegrees < -170, "Held swing repeats");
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
        GetViewport().PushInput(new InputEventKey { Keycode = key, Pressed = true }, true);
        GetViewport().PushInput(new InputEventKey { Keycode = key }, true);
    }

    private void Click(bool pressed)
    {
        GetViewport().PushInput(new InputEventMouseButton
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
