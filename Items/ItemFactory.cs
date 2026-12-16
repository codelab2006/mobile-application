namespace GameApplication;

public sealed class ItemFactory(ItemResources resources)
{
    public Blade CreateBlade() => new(resources[ItemAtlas.Blades], resources.Hands.Extended, resources.Hands.Flexed);
    public Pickaxe CreatePickaxe() => new(resources[ItemAtlas.Pickaxes], resources.Hands.Extended, resources.Hands.Flexed);
    public Axe CreateAxe() => new(resources[ItemAtlas.Axes], resources.Hands.Extended, resources.Hands.Flexed);
    public Hammer CreateHammer() => new(resources[ItemAtlas.Hammers], resources.Hands.Extended, resources.Hands.Flexed);
    public Torch CreateYellowTorch() => Torch.CreateYellow(resources[ItemAtlas.Torches], resources.Hands.Raised);
    public Torch CreateBlueTorch() => Torch.CreateBlue(resources[ItemAtlas.Torches], resources.Hands.Raised);
    public HealthPotion CreatePotion(PotionSize size) =>
        new(resources[ItemAtlas.HealthPotions], resources.Hands.Extended, resources.Hands.Flexed, size);
}
