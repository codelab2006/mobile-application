using System;
using System.Threading.Tasks;
using Godot;

namespace GameApplication;

public partial class Game : Node2D
{
    private WorldInput _input = null!;
    private Inventory _inventory = null!;

    public override async void _Ready()
    {
        ProcessMode = ProcessModeEnum.Disabled;
        SetPhysicsProcess(false);
        var loading = GetNode<CanvasLayer>("Loading");
        var status = loading.GetNode<Label>("Status");
        try
        {
            var player = GetNodeOrNull<Player>("Player")
                ?? throw new InvalidOperationException("Failed to load res://Player.tscn");
            var renderer = GetNode<WorldRenderer>("WorldRenderer");
            var lighting = GetNode<WorldLighting>("Background");
            _input = GetNodeOrNull<WorldInput>("WorldInput")
                ?? throw new InvalidOperationException("Missing WorldInput");
            _inventory = GetNode<Inventory>("InventoryLayer/Inventory");
            var map = GetNode<WorldMap>("MapLayer/WorldMap");
            var torch = player.GetNode<TorchLight>("TorchLight");
            var terrain = GetNode<TerrainCollision>("TerrainCollision");
            var camera = player.GetNode<WorldCamera>("Camera2D");
            var resources = await GameResources.LoadAsync(GetTree());
            if (!IsInstanceValid(this) || !IsInsideTree())
                return;

            player.ApplyAppearance(resources.Appearance);
            status.Text = "GAME_CREATING_WORLD";
            var world = await Task.Run(() => new World());
            if (!IsInstanceValid(this) || !IsInsideTree())
                return;

            player.Position = new Vector2(world.Width / 2f, world.HorizonY - 5 * world.CellSize);
            camera.Initialize(world);
            renderer.Initialize(world, resources.Atlases);
            lighting.Initialize(world, renderer, player, resources.Clouds);

            torch.MaskChanged += lighting.UpdateTorchMask;
            player.Initialize(world, terrain, resources.Dust);
            map.Initialize(world, player);
            _inventory.Initialize(player.Equip, DefaultInventory.Create(new ItemFactory(resources.Items)),
                resources.Slot, resources.InventoryIcon);
            _input.Initialize(world, player, _inventory);

            // Initialize 只请求重绘，等首帧绘制完成再移除遮挡。
            if (DisplayServer.GetName() != "headless")
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            if (IsInstanceValid(loading) && loading.IsInsideTree())
                StartGameplay(map, player, loading);
        }
        catch (Exception exception)
        {
            GD.PushError($"Failed to initialize the game. {exception}");
            if (IsInstanceValid(status))
                status.Text = "GAME_LOAD_FAILED";
        }
    }

    private void StartGameplay(WorldMap map, Player player, CanvasLayer loading)
    {
        // 地图只有在初始化成功后才可独立于世界暂停状态接收输入。
        map.ProcessMode = ProcessModeEnum.Always;
        player.SetPhysicsProcess(true);
        ProcessMode = ProcessModeEnum.Pausable;
        _inventory.Show();
        SetPhysicsProcess(true);
        loading.Hide();
    }

    public override void _PhysicsProcess(double delta)
    {
        _inventory.ApplyPendingInput();
        _input.ApplyPendingInput();
    }
}
