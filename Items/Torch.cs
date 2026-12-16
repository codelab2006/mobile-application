using Godot;

namespace GameApplication;

public sealed class Torch : Item, ILightSource, ISwingable
{
    public Color LightColor { get; }
    public override ItemUseAction UseAction { get; } = ItemUseAction.Swing(new ItemPose(8, 18, 100));
    public ItemPose Swing => UseAction.Pose;

    private Torch(Texture2D atlas, Texture2D raisedHand, int row, Color lightColor)
        : base(CreateFrames(atlas, row, 4),
            new HoldPose(raisedHand, new Vector2(-2, -2), new ItemPose(16, -8, -18), -80, new Vector2(0, 7)),
            visibleInAir: true)
    {
        Frames.SetAnimationSpeed("default", 1.0 / 0.18);
        LightColor = lightColor;
    }

    public static Torch CreateYellow(Texture2D atlas, Texture2D raisedHand) =>
        new(atlas, raisedHand, 0, Color.Color8(255, 215, 140));

    public static Torch CreateBlue(Texture2D atlas, Texture2D raisedHand) =>
        new(atlas, raisedHand, 1, Color.Color8(100, 170, 255));
}
