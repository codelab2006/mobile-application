using System;
using System.Threading.Tasks;
using Godot;

namespace GameApplication;

public partial class Game : Node2D
{
    private World? _world;
    private Player _player = null!;
    private Camera2D _camera = null!;
    private readonly float _zoomStep = 0.25f;
    private readonly float _maxZoom = 4f;

    public override async void _Ready()
    {
        var loading = GetNode<CanvasLayer>("Loading");
        var status = loading.GetNode<Label>("Status");
        var renderer = GetNode<WorldRenderer>("WorldRenderer");
        var lighting = GetNode<WorldLighting>("Background/Sky");
        var inventory = GetNode<Inventory>("InventoryLayer/Inventory");
        var map = GetNode<WorldMap>("MapLayer/WorldMap");
        _player = GetNode<Player>("Player");
        var playerVisual = _player.GetNode<PlayerVisual>("Visual");
        var terrain = GetNode<TerrainCollision>("TerrainCollision");
        _camera = _player.GetNode<Camera2D>("Camera2D");
        try
        {
            var tree = GetTree();
            var atlases = LoadAtlasesAsync(tree);
            var appearance = LoadDefaultAppearanceAsync(tree);
            var clouds = LoadCloudsAsync(tree);
            await Task.WhenAll(atlases, appearance, clouds);
            if (!IsInstanceValid(this) || !IsInsideTree())
                return;

            var (sbg, bg, fg) = await atlases;
            _player.ApplyAppearance(await appearance);
            status.Text = "GAME_CREATING_WORLD";
            var world = await Task.Run(() => new World());
            if (!IsInstanceValid(this) || !IsInsideTree())
                return;

            _player.Position = new Vector2(world.Width / 2f, world.HorizonY - 5 * world.CellSize);
            _camera.LimitEnabled = true;
            _camera.LimitLeft = 0;
            _camera.LimitTop = 0;
            _camera.LimitRight = world.Width;
            _camera.LimitBottom = world.Height;
            _camera.ForceUpdateScroll();
            renderer.Initialize(world, sbg, bg, fg);
            lighting.Initialize(world, renderer, playerVisual, await clouds);

            // Initialize 只请求重绘，等首帧绘制完成再移除遮挡。
            if (DisplayServer.GetName() != "headless")
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            if (IsInstanceValid(loading) && loading.IsInsideTree())
            {
                _player.Initialize(world, terrain);
                map.Initialize(world, _player);
                _world = world;
                inventory.Show();
                loading.Hide();
            }
        }
        catch (Exception exception)
        {
            GD.PushError($"Failed to initialize the game. {exception}");
            if (IsInstanceValid(status))
                status.Text = "GAME_LOAD_FAILED";
        }
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (_world == null || @event is not InputEventKey { Keycode: Key.F10, Pressed: true, Echo: false })
            return;

        // 固定时脱离玩家的变换，恢复跟随时回到玩家的局部原点。
        _camera.TopLevel = !_camera.TopLevel;
        _camera.Position = _camera.TopLevel
            ? new Vector2(_world.Width / 2f, _world.Height / 2f)
            : Vector2.Zero;
        _camera.ForceUpdateScroll();
        GetViewport().SetInputAsHandled();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_world == null || @event is not InputEventMouseButton { Pressed: true } click)
            return;

        if (click.CtrlPressed && click.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
        {
            float direction = click.ButtonIndex == MouseButton.WheelUp ? 1f : -1f;
            float steps = click.Factor > 0 ? click.Factor : 1f;
            float zoom = Mathf.Clamp(_camera.Zoom.X + direction * steps * _zoomStep, 1f, _maxZoom);
            _camera.Zoom = Vector2.One * zoom;
            _camera.ForceUpdateScroll();
            GetViewport().SetInputAsHandled();
            return;
        }

        if (click.ButtonIndex is not (MouseButton.Left or MouseButton.Right))
            return;

        var cell = (Vector2I)(MakeCanvasPositionLocal(click.Position) / _world.CellSize).Floor();
        if (click.ButtonIndex == MouseButton.Left)
            _world.AddLayer(cell.Y, cell.X, allowForeground: !_player.OverlapsCell(cell));
        else
            _world.RemoveLayer(cell.Y, cell.X);

        GetViewport().SetInputAsHandled();
    }

    private static async Task<(Texture2D Sbg, Texture2D Bg, Texture2D Fg)> LoadAtlasesAsync(SceneTree tree)
    {
        var sbg = LoadTextureAsync(tree, "res://Assets/Terrain/world-sbg-units.png");
        var bg = LoadTextureAsync(tree, "res://Assets/Terrain/world-bg-units.png");
        var fg = LoadTextureAsync(tree, "res://Assets/Terrain/world-fg-units.png");
        await Task.WhenAll(sbg, bg, fg);
        return (await sbg, await bg, await fg);
    }

    private static Task<CloudLayer[]> LoadCloudsAsync(SceneTree tree)
    {
        async Task<CloudLayer> LoadLayerAsync(string name, float scale, float minSpeed, float maxSpeed)
        {
            var atlas = await LoadTextureAsync(tree, $"res://Assets/Background/Clouds/clouds-{name}.png");
            return new CloudLayer(name, atlas, scale, minSpeed, maxSpeed);
        }

        // WhenAll 的结果保持传入顺序，按从远到近的顺序绘制。
        return Task.WhenAll(
            LoadLayerAsync("farthest", 1.5f, 3, 9),
            LoadLayerAsync("far", 2f, 3, 9),
            LoadLayerAsync("middle", 2.5f, 3, 9),
            LoadLayerAsync("near", 3f, 4, 10),
            LoadLayerAsync("nearest", 3.5f, 5, 12));
    }

    private static async Task<PlayerAppearance> LoadDefaultAppearanceAsync(SceneTree tree)
    {
        var head = LoadTextureAsync(tree, "res://Assets/Player/player-head.png");
        var body = LoadTextureAsync(tree, "res://Assets/Player/player-body.png");
        var hand = LoadTextureAsync(tree, "res://Assets/Player/player-hand.png");
        var runHand = LoadTextureAsync(tree, "res://Assets/Player/player-walk-hand.png");
        var leg = LoadTextureAsync(tree, "res://Assets/Player/player-leg.png");
        await Task.WhenAll(head, body, hand, runHand, leg);
        return new PlayerAppearance(await head, await body, await hand, await runHand, await leg);
    }

    private static async Task<Texture2D> LoadTextureAsync(SceneTree tree, string path)
    {
        var error = ResourceLoader.LoadThreadedRequest(path, nameof(Texture2D));
        if (error != Error.Ok)
            throw new InvalidOperationException($"Failed to request {path} ({error})");

        while (ResourceLoader.LoadThreadedGetStatus(path) == ResourceLoader.ThreadLoadStatus.InProgress)
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);

        // 请求结束后取回结果，失败时也释放引擎持有的加载任务。
        return ResourceLoader.LoadThreadedGet(path) as Texture2D
            ?? throw new InvalidOperationException($"Failed to load {path}");
    }
}
