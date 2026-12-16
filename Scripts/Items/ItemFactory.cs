using Godot;

namespace GameApplication;

public sealed class ItemFactory(ItemResources resources)
{
    private readonly Texture2D _extendedHand = resources.Hands.Extended;
    private readonly Texture2D _flexedHand = resources.Hands.Flexed;

    public SwingTool CreateSwingTool(SwingToolDefinition definition) =>
        new(resources[definition.Atlas], _extendedHand, _flexedHand, definition);

    public Blade CreateBlade() =>
        new(resources[SwingToolDefinition.Blade.Atlas], _extendedHand, _flexedHand);
    public Pickaxe CreatePickaxe() =>
        new(resources[SwingToolDefinition.Pickaxe.Atlas], _extendedHand, _flexedHand);
    public Axe CreateAxe() =>
        new(resources[SwingToolDefinition.Axe.Atlas], _extendedHand, _flexedHand);
    public Hammer CreateHammer() =>
        new(resources[SwingToolDefinition.Hammer.Atlas], _extendedHand, _flexedHand);
    public Torch CreateTorch(TorchDefinition definition) =>
        new(resources[ItemAtlas.Torches], resources.Hands.Raised, definition);

    public Torch CreateYellowTorch() => CreateTorch(TorchDefinition.Yellow);
    public Torch CreateBlueTorch() => CreateTorch(TorchDefinition.Blue);
    public Torch CreateRedTorch() => CreateTorch(TorchDefinition.Red);
    public HealthPotion CreatePotion(PotionSize size) =>
        new(resources[ItemAtlas.HealthPotions], _extendedHand, _flexedHand, size);
}
