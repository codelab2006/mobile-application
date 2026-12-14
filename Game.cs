using System;
using System.Threading.Tasks;
using Godot;

namespace GameApplication;

public partial class Game : Node2D
{
    private World? _world;

    public override async void _Ready()
    {
        var loading = GetNode<CanvasLayer>("Loading");
        var status = loading.GetNode<Label>("Status");
        var renderer = GetNode<WorldRenderer>("WorldRenderer");
        var player = GetNode<Node2D>("Player");
        var camera = player.GetNode<Camera2D>("Camera2D");
        try
        {
            var (sbg, bg, fg) = await LoadAtlasesAsync(GetTree());
            if (!IsInstanceValid(this) || !IsInsideTree())
                return;

            status.Text = "GAME_CREATING_WORLD";
            var world = await Task.Run(() => new World());
            if (!IsInstanceValid(this) || !IsInsideTree())
                return;

            player.Position = new Vector2(world.Width / 2f, world.HorizonY - 5 * world.CellSize);
            camera.LimitEnabled = true;
            camera.LimitLeft = 0;
            camera.LimitTop = 0;
            camera.LimitRight = world.Width;
            camera.LimitBottom = world.Height;
            camera.ForceUpdateScroll();
            renderer.Initialize(world, sbg, bg, fg);

            // Initialize 只请求重绘，等首帧绘制完成再移除遮挡。
            if (DisplayServer.GetName() != "headless")
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            if (IsInstanceValid(loading) && loading.IsInsideTree())
            {
                _world = world;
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

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_world == null || @event is not InputEventMouseButton { Pressed: true } click)
            return;

        if (click.ButtonIndex is not (MouseButton.Left or MouseButton.Right))
            return;

        var cell = (Vector2I)(MakeCanvasPositionLocal(click.Position) / _world.CellSize).Floor();
        if (click.ButtonIndex == MouseButton.Left)
            _world.AddLayer(cell.Y, cell.X);
        else
            _world.RemoveLayer(cell.Y, cell.X);

        GetViewport().SetInputAsHandled();
    }

    private static async Task<(Texture2D Sbg, Texture2D Bg, Texture2D Fg)> LoadAtlasesAsync(SceneTree tree)
    {
        var sbg = LoadAtlasAsync(tree, "res://Assets/Terrain/world-sbg-units.png");
        var bg = LoadAtlasAsync(tree, "res://Assets/Terrain/world-bg-units.png");
        var fg = LoadAtlasAsync(tree, "res://Assets/Terrain/world-fg-units.png");
        await Task.WhenAll(sbg, bg, fg);
        return (await sbg, await bg, await fg);
    }

    private static async Task<Texture2D> LoadAtlasAsync(SceneTree tree, string path)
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
