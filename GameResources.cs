using System;
using System.Threading.Tasks;
using Godot;

namespace GameApplication;

public sealed class GameResources
{
    public (Texture2D Sbg, Texture2D Bg, Texture2D Fg) Atlases { get; }
    public PlayerAppearance Appearance { get; }
    public CloudLayer[] Clouds { get; }
    public ItemResources Items { get; }
    public Texture2D Dust { get; }
    public Texture2D Slot { get; }
    public Texture2D InventoryIcon { get; }

    private GameResources((Texture2D Sbg, Texture2D Bg, Texture2D Fg) atlases, PlayerAppearance appearance,
        CloudLayer[] clouds, ItemResources items, Texture2D dust, Texture2D slot, Texture2D inventoryIcon)
    {
        Atlases = atlases;
        Appearance = appearance;
        Clouds = clouds;
        Items = items;
        Dust = dust;
        Slot = slot;
        InventoryIcon = inventoryIcon;
    }

    public static async Task<GameResources> LoadAsync(SceneTree tree)
    {
        var atlases = LoadAtlasesAsync(tree);
        var appearance = LoadDefaultAppearanceAsync(tree);
        var clouds = LoadCloudsAsync(tree);
        var items = ItemResources.LoadAsync(path => LoadTextureAsync(tree, path));
        var dust = LoadTextureAsync(tree, "res://Assets/Effects/dust-puff.png");
        var slot = LoadTextureAsync(tree, "res://Assets/Inventory/slot.png");
        var icon = LoadTextureAsync(tree, "res://Assets/Inventory/inventory.png");
        await Task.WhenAll(atlases, appearance, clouds, items, dust, slot, icon);
        return new GameResources(await atlases, await appearance, await clouds, await items,
            await dust, await slot, await icon);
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
