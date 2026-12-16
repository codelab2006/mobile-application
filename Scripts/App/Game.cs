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
        Label? status = null;
        try
        {
            var loading = GetNodeOrNull<CanvasLayer>("Loading")
                ?? throw new InvalidOperationException("Missing Loading");
            status = loading.GetNodeOrNull<Label>("Status")
                ?? throw new InvalidOperationException("Missing Loading/Status");
            var player = GetNodeOrNull<Player>("Player")
                ?? throw new InvalidOperationException("Failed to load res://Scenes/Player.tscn");
            var renderer = GetNodeOrNull<WorldRenderer>("WorldRenderer")
                ?? throw new InvalidOperationException("Missing WorldRenderer");
            var lighting = GetNodeOrNull<WorldLighting>("Background")
                ?? throw new InvalidOperationException("Missing Background");
            _input = GetNodeOrNull<WorldInput>("WorldInput")
                ?? throw new InvalidOperationException("Missing WorldInput");
            _inventory = GetNodeOrNull<Inventory>("InventoryLayer/Inventory")
                ?? throw new InvalidOperationException("Missing InventoryLayer/Inventory");
            var map = GetNodeOrNull<WorldMap>("MapLayer/WorldMap")
                ?? throw new InvalidOperationException("Missing MapLayer/WorldMap");
            var torch = player.GetNodeOrNull<TorchLight>("TorchLight")
                ?? throw new InvalidOperationException("Missing TorchLight");
            var terrain = GetNodeOrNull<TerrainCollision>("TerrainCollision")
                ?? throw new InvalidOperationException("Missing TerrainCollision");
            var camera = player.GetNodeOrNull<WorldCamera>("Camera2D")
                ?? throw new InvalidOperationException("Missing Camera2D");
            var resources = await GameResources.LoadAsync(GetTree());
            if (!IsInstanceValid(this) || !IsInsideTree())
                return;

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
            player.ApplyAppearance(resources.Appearance);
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
            if (status != null && IsInstanceValid(status))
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
