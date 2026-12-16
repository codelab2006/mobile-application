namespace GameApplication;

public static class DefaultInventory
{
    public static Item?[][] Create(ItemFactory factory) =>
    [
        [factory.CreateBlade(), factory.CreatePickaxe(), factory.CreateAxe(), factory.CreateHammer(),
            factory.CreateYellowTorch(), factory.CreateBlueTorch(), factory.CreateRedTorch(),
            factory.CreatePotion(PotionSize.Large)]
    ];
}
