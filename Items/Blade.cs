using Godot;

namespace GameApplication;

public sealed class Blade(Texture2D atlas, Texture2D extendedHand, Texture2D flexedHand)
    : Item(CreateFrames(atlas),
        HoldPose.Extended(extendedHand, new ItemPose(10, 4, 20)),
        HoldPose.Flexed(flexedHand, new ItemPose(6, -8, -10)), scale: 1.4f), ISwingable
{
    public override ItemUseAction UseAction { get; } = ItemUseAction.Swing(new ItemPose(12, 20, 100));
    public ItemPose Swing => UseAction.Pose;
}
