using System;
using System.Threading.Tasks;
using Godot;

namespace GameApplication;

public sealed class ItemResources
{
    private readonly Texture2D _blades;
    private readonly Texture2D _pickaxes;
    private readonly Texture2D _axes;
    private readonly Texture2D _hammers;
    private readonly Texture2D _torches;
    private readonly Texture2D _healthPotions;
    private readonly HandTextures _hands;

    private sealed class HandTextures(Texture2D extended, Texture2D flexed, Texture2D raised)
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

    private ItemResources(Texture2D blades, Texture2D pickaxes, Texture2D axes, Texture2D hammers,
        Texture2D torches, Texture2D healthPotions, HandTextures hands)
    {
        _blades = blades;
        _pickaxes = pickaxes;
        _axes = axes;
        _hammers = hammers;
        _torches = torches;
        _healthPotions = healthPotions;
        _hands = hands;
    }

    public static async Task<ItemResources> LoadAsync(Func<string, Task<Texture2D>> loadTexture)
    {
        var blades = loadTexture("res://Assets/Items/blades.png");
        var pickaxes = loadTexture("res://Assets/Items/pickaxes.png");
        var axes = loadTexture("res://Assets/Items/axes.png");
        var hammers = loadTexture("res://Assets/Items/hammers.png");
        var torches = loadTexture("res://Assets/Items/torches.png");
        var healthPotions = loadTexture("res://Assets/Items/health-potions.png");
        var hands = HandTextures.LoadAsync(loadTexture);
        await Task.WhenAll(blades, pickaxes, axes, hammers, torches, healthPotions, hands);
        return new ItemResources(await blades, await pickaxes, await axes, await hammers,
            await torches, await healthPotions, await hands);
    }

    public Item?[][] CreateDefaultInventory()
    {
        var blade = new Blade(_blades, _hands.Extended, _hands.Flexed);
        var pickaxe = new Pickaxe(_pickaxes, _hands.Extended, _hands.Flexed);
        var axe = new Axe(_axes, _hands.Extended, _hands.Flexed);
        var hammer = new Hammer(_hammers, _hands.Extended, _hands.Flexed);
        var potion = new HealthPotion(_healthPotions, _hands.Extended, _hands.Flexed, PotionSize.Large);
        return
        [
            [blade, pickaxe, axe, hammer, Torch.CreateYellow(_torches, _hands.Raised), potion],
            [Torch.CreateBlue(_torches, _hands.Raised)]
        ];
    }
}
