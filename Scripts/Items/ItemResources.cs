using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace GameApplication;

public enum ItemAtlas { Blades, Pickaxes, Axes, Hammers, Torches, HealthPotions, VerticalTorches, WallTorches }

public sealed class ItemResources
{
    private static readonly Dictionary<ItemAtlas, string> Paths = new()
    {
        [ItemAtlas.Blades] = "blades",
        [ItemAtlas.Pickaxes] = "pickaxes",
        [ItemAtlas.Axes] = "axes",
        [ItemAtlas.Hammers] = "hammers",
        [ItemAtlas.Torches] = "torches",
        [ItemAtlas.VerticalTorches] = "torches-placed-vertical",
        [ItemAtlas.WallTorches] = "torches-placed-horizontal",
        [ItemAtlas.HealthPotions] = "health-potions"
    };

    private readonly Dictionary<ItemAtlas, Texture2D> _atlases;
    public Texture2D this[ItemAtlas id] => _atlases[id];
    public TorchResources Torches { get; }
    public HandTextures Hands { get; }

    public sealed class HandTextures(Texture2D extended, Texture2D flexed, Texture2D raised)
    {
        public Texture2D Extended { get; } = extended;
        public Texture2D Flexed { get; } = flexed;
        public Texture2D Raised { get; } = raised;

        public static async Task<HandTextures> LoadAsync(Func<string, Task<Texture2D>> loadTexture)
        {
            var extended = loadTexture("res://Assets/Player/player-hold-hand-extended-0.png");
            var flexed = loadTexture("res://Assets/Player/player-hold-hand-flexed.png");
            var raised = loadTexture("res://Assets/Player/player-hold-hand-extended-2.png");
            await Task.WhenAll(extended, flexed, raised);
            return new HandTextures(await extended, await flexed, await raised);
        }
    }

    private ItemResources(Dictionary<ItemAtlas, Texture2D> atlases, HandTextures hands)
    {
        _atlases = atlases;
        Hands = hands;
        Torches = new TorchResources(this[ItemAtlas.Torches], hands.Raised,
            this[ItemAtlas.VerticalTorches], this[ItemAtlas.WallTorches]);
    }

    public static async Task<ItemResources> LoadAsync(Func<string, Task<Texture2D>> loadTexture)
    {
        var ids = Enum.GetValues<ItemAtlas>();
        var tasks = Array.ConvertAll(ids, id => loadTexture($"res://Assets/Items/{Paths[id]}.png"));
        var atlases = Task.WhenAll(tasks);
        var hands = HandTextures.LoadAsync(loadTexture);
        await Task.WhenAll(atlases, hands);

        var textures = await atlases;
        var loaded = new Dictionary<ItemAtlas, Texture2D>();
        for (int i = 0; i < ids.Length; i++)
            loaded.Add(ids[i], textures[i]);
        return new ItemResources(loaded, await hands);
    }
}
