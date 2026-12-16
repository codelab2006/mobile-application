using System;
using System.Threading.Tasks;
using Godot;

namespace GameApplication;

public partial class Game : Node2D
{
    private LoadingScreen _loading = null!;
    private WorldInput _input = null!;
    private Inventory _inventory = null!;

    public GamePause Pause { get; private set; } = null!;

    public override async void _Ready()
    {
        ProcessMode = ProcessModeEnum.Disabled;
        SetPhysicsProcess(false);
        Pause = new GamePause(GetTree());
        try
        {
            _loading = Require<LoadingScreen>("Loading");
            _loading.Validate();
            var nodes = new GameplayNodes(this);
            _input = Require<WorldInput>("WorldInput");
            _inventory = Require<Inventory>("InventoryLayer/Inventory");
            var resources = await GameResources.LoadAsync(GetTree());
            if (!IsInstanceValid(this) || !IsInsideTree())
                return;

            _loading.ShowWorldCreation();
            var world = await Task.Run(() => new World());
            if (!IsInstanceValid(this) || !IsInsideTree())
                return;

            InitializeGameplay(nodes, world, resources);
            // Initialize 只请求重绘，等首帧绘制完成再移除遮挡。
            if (DisplayServer.GetName() != "headless")
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            if (IsInstanceValid(this) && IsInsideTree())
                StartGameplay(nodes);
        }
        catch (Exception exception)
        {
            GD.PushError($"Failed to initialize the game. {exception}");
            if (IsInstanceValid(this) && IsInsideTree())
                ShowLoadFailure();
        }
    }

    public override void _ExitTree()
    {
        Pause?.Dispose();
    }

    private T Require<T>(string path) where T : Node =>
        GetNodeOrNull<T>(path) ?? throw new InvalidOperationException($"Missing {path}");

    private sealed class GameplayNodes(Game game)
    {
        public Player Player { get; } = game.GetNodeOrNull<Player>("Player")
            ?? throw new InvalidOperationException("Failed to load res://Scenes/Player.tscn");
        public WorldRenderer Renderer { get; } = game.Require<WorldRenderer>("WorldRenderer");
        public WorldLighting Lighting { get; } = game.Require<WorldLighting>("Background");
        public WorldMap Map { get; } = game.Require<WorldMap>("MapLayer/WorldMap");
        public ItemLight HandLight { get; } = game.Require<ItemLight>("Player/TorchLight");
        public PlacementLayer Placements { get; } = game.Require<PlacementLayer>("Placements");
        public TerrainCollision Terrain { get; } = game.Require<TerrainCollision>("TerrainCollision");
        public WorldCamera Camera { get; } = game.Require<WorldCamera>("Player/Camera2D");
    }

    private void InitializeGameplay(GameplayNodes nodes, World world, GameResources resources)
    {
        nodes.Player.Position = new Vector2(world.Width / 2f, world.HorizonY - 5 * world.CellSize);
        nodes.Camera.Initialize(world);
        nodes.Renderer.Initialize(world, resources.Atlases);
        var palette = new LightPalette(Array.ConvertAll(TorchDefinition.All, definition => definition.LightColor));
        nodes.Lighting.Initialize(world, nodes.Renderer, nodes.Player, nodes.HandLight, resources.Clouds, palette);

        nodes.Player.Initialize(world, nodes.Terrain, resources.Dust);
        nodes.Player.ApplyAppearance(resources.Appearance);
        nodes.Map.Initialize(world, nodes.Player, Pause);
        var factory = new ItemFactory(resources.Items);
        var placedObjects = new PlacedObjectFactory();
        PlacedTorch.Register(placedObjects, nodes.Placements, resources.Items, factory, nodes.Lighting.PlacedLights);
        nodes.Placements.Initialize(world, placedObjects);
        _inventory.Initialize(nodes.Player, DefaultInventory.Create(factory),
            resources.Slot, resources.InventoryIcon);
        _input.Initialize(world, nodes.Player, _inventory);
    }

    private void ShowLoadFailure()
    {
        if (!IsInstanceValid(_loading))
        {
            _loading = new LoadingScreen { Name = "Loading", Layer = 4 };
            AddChild(_loading);
        }
        _loading.ShowFailure();
    }

    private void StartGameplay(GameplayNodes nodes)
    {
        // 地图只有在初始化成功后才可独立于世界暂停状态接收输入。
        nodes.Map.ProcessMode = ProcessModeEnum.Always;
        nodes.Player.SetPhysicsProcess(true);
        ProcessMode = ProcessModeEnum.Pausable;
        _inventory.Show();
        SetPhysicsProcess(true);
        _loading.Hide();
    }

    public override void _PhysicsProcess(double delta)
    {
        _inventory.ApplyPendingInput();
        _input.ApplyPendingInput();
    }
}
