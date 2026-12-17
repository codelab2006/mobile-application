using System;
using System.Threading.Tasks;
using Godot;

namespace GameApplication;

public partial class Game : Node2D
{
    private enum StartupStage { New, Loading, Initialized, Running, Failed }

    private StartupStage _stage;
    private LoadingScreen _loading = null!;
    private WorldInput _input = null!;
    private Inventory _inventory = null!;

    public GamePause Pause { get; private set; } = null!;

    // 父节点先入树，地图恢复时即可取得本次挂载的暂停管理器。
    public override void _EnterTree() => Pause = new GamePause(GetTree());

    public override async void _Ready()
    {
        // 重挂触发的 Ready 只唤醒原启动流程，不重新加载或绑定节点。
        if (_stage != StartupStage.New)
            return;

        _stage = StartupStage.Loading;
        ProcessMode = ProcessModeEnum.Disabled;
        SetPhysicsProcess(false);
        try
        {
            _loading = Require<LoadingScreen>("Loading");
            _loading.Validate();
            var nodes = new GameplayNodes(this);
            _input = Require<WorldInput>("WorldInput");
            _inventory = Require<Inventory>("InventoryLayer/Inventory");
            var resources = await GameResources.LoadAsync(GetTree());
            if (!await WaitForSceneAsync())
                return;

            _loading.ShowWorldCreation();
            var world = await Task.Run(() => new World());
            if (!await WaitForSceneAsync())
                return;

            InitializeGameplay(nodes, world, resources);
            _stage = StartupStage.Initialized;
            if (!await WaitForSceneAsync())
                return;

            StartGameplay(nodes);
            _stage = StartupStage.Running;
        }
        catch (Exception exception)
        {
            _stage = StartupStage.Failed;
            GD.PushError($"Failed to initialize the game. {exception}");
            if (await WaitForSceneAsync())
                ShowLoadFailure();
        }
    }

    private async Task<bool> WaitForSceneAsync()
    {
        while (IsInstanceValid(this))
        {
            if (!IsInsideTree())
            {
                // 父节点先入树，等 Ready 才能安全使用子节点及其视口。
                RequestReady();
                await ToSignal(this, SignalName.Ready);
                continue;
            }

            if (_stage != StartupStage.Initialized || DisplayServer.GetName() == "headless")
                return true;

            // Initialize 只请求重绘。离树期间的绘制不能作为世界首帧。
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            if (IsInstanceValid(this) && IsInsideTree())
                return true;
        }
        return false;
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
        var scope = new InputScope(_inventory.Columns,
            map: nodes.Map.CanReceiveInput,
            inventory: () => GameInput.IsActive(_inventory) && _inventory.IsVisibleInTree(),
            movement: () => GameInput.IsActive(nodes.Player),
            world: () => _input.CanReceiveInput && !_inventory.PreviewInput().IsDragging,
            camera: () => GameInput.IsActive(nodes.Camera),
            worldKeyboard: _input.CanTargetPointer);
        nodes.Camera.Initialize(world, scope);
        nodes.Renderer.Initialize(world, resources.Atlases);
        var palette = new LightPalette(Array.ConvertAll(TorchDefinition.All, definition => definition.LightColor));
        nodes.Lighting.Initialize(world, nodes.Renderer, nodes.Player, nodes.HandLight, resources.Clouds, palette);

        nodes.Player.Initialize(world, nodes.Terrain, resources.Dust, () => _input.IsEditing, scope);
        nodes.Player.ApplyAppearance(resources.Appearance);
        nodes.Map.Initialize(world, nodes.Player, () => Pause, scope);
        var factory = new ItemFactory(resources.Items);
        var placedObjects = new PlacedObjectFactory();
        PlacedTorch.Register(placedObjects, nodes.Placements, resources.Items.Torches, nodes.Lighting.PlacedLights);
        nodes.Placements.Initialize(world, placedObjects);
        _inventory.Initialize(nodes.Player, DefaultInventory.Create(factory),
            resources.Slot, resources.InventoryIcon, scope);
        nodes.Player.BindWorldInput(_input, _inventory);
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
        try
        {
            _inventory.ApplyPendingInput();
            _input.ApplyPendingInput();
        }
        catch
        {
            // 异常帧的剩余点击和长按不能在下一帧绕过动作互斥。
            _input.ResetWorldInput();
            throw;
        }
    }
}
