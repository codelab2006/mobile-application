using System;
using System.Threading.Tasks;
using Godot;

namespace GameApplication;

public sealed class ItemResources
{
    private readonly Texture2D _blades;
    private readonly Texture2D _axes;

    public Texture2D ExtendedHand { get; }
    public Texture2D FlexedHand { get; }

    private ItemResources(Texture2D blades, Texture2D axes, Texture2D extendedHand, Texture2D flexedHand)
    {
        _blades = blades;
        _axes = axes;
        ExtendedHand = extendedHand;
        FlexedHand = flexedHand;
    }

    public static async Task<ItemResources> LoadAsync(Func<string, Task<Texture2D>> loadTexture)
    {
        var blades = loadTexture("res://Assets/Items/blades.png");
        var axes = loadTexture("res://Assets/Items/axes.png");
        var extended = loadTexture("res://Assets/Player/player-hold-hand-extended-0.png");
        var flexed = loadTexture("res://Assets/Player/player-hold-hand-flexed.png");
        await Task.WhenAll(blades, axes, extended, flexed);
        return new ItemResources(await blades, await axes, await extended, await flexed);
    }

    public Item?[] CreateDefaultHotbar()
    {
        return [Item.CreateIronBlade(_blades), null, Item.CreateIronAxe(_axes)];
    }
}
