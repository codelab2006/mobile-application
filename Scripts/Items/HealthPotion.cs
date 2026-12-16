using Godot;

namespace GameApplication;

public enum PotionSize
{
    Small,
    Medium,
    Large
}

public sealed class HealthPotion : Item
{
    public override ItemUseAction UseAction { get; }
    public PotionSize Size { get; }
    public ItemPose ConsumePose { get; } = new(0, 6, 90);

    // 背包图标区分容量，角色手中统一使用小瓶以匹配握姿。
    public HealthPotion(Texture2D atlas, Texture2D extendedHand, Texture2D flexedHand, PotionSize size)
        : base(CreateFrames(atlas, (int)PotionSize.Small),
            HoldPose.Extended(extendedHand, new ItemPose(-6, 12, 45)),
            HoldPose.Flexed(flexedHand, new ItemPose(-3, 6, 0)),
            icon: CreateFrame(atlas, (int)size))
    {
        Size = size;
        UseAction = ItemUseAction.Drink(ConsumePose, Consume);
    }

    private void Consume(ItemUseContext context)
    {
        GD.Print("HealthPotionConsumeAction Finished");
    }
}
