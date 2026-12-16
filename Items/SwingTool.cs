using Godot;

namespace GameApplication;

public abstract class SwingTool : Item, ISwingable
{
    public override ItemUseAction UseAction { get; } = ItemUseAction.Swing(new ItemPose(8, 18, 100));
    public ItemPose Swing => UseAction.Pose;

    protected SwingTool(Texture2D atlas, Texture2D extendedHand, Texture2D flexedHand)
        : base(CreateFrames(atlas),
            HoldPose.Extended(extendedHand, new ItemPose(3, 6, 20)),
            HoldPose.Flexed(flexedHand, new ItemPose(3, -2, -10)))
    {
    }
}
