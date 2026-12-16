using Godot;

namespace GameApplication;

public sealed class Torch : Item, ILightSource, IPlaceable
{
    public static readonly Color YellowLight = Color.Color8(255, 215, 140);
    public static readonly Color BlueLight = Color.Color8(100, 170, 255);
    public static readonly Color RedLight = Color.Color8(255, 66, 76);
    private static readonly PlacementDefinition Definition = new(new Vector2I(1, 2),
        AttachmentSide.Floor | AttachmentSide.LeftWall | AttachmentSide.RightWall | AttachmentSide.BackWall);

    public PlacementDefinition Placement => Definition;
    public override ItemUseAction SecondaryAction { get; }
    public int AtlasRow { get; }
    public Color LightColor { get; }
    public override ItemUseAction UseAction { get; } = ItemUseAction.Swing(new ItemPose(8, 18, 100));

    private Torch(Texture2D atlas, Texture2D raisedHand, int row, Color lightColor)
        : base(CreateFrames(atlas, row, 4),
            new HoldPose(raisedHand, new Vector2(-2, -2), new ItemPose(16, -8, -18), -80, new Vector2(0, 7)),
            visibleInAir: true)
    {
        Frames.SetAnimationSpeed("default", 1.0 / 0.18);
        AtlasRow = row;
        LightColor = lightColor;
        SecondaryAction = ItemUseAction.Place(this, new ItemPose(10, 8, 60));
    }

    public SpriteFrames CreatePlacedFrames(Texture2D atlas)
    {
        var frames = CreateFrames(atlas, AtlasRow, 4, new Vector2I(16, 32));
        frames.SetAnimationSpeed("default", Frames.GetAnimationSpeed("default"));
        return frames;
    }

    public static Torch CreateYellow(Texture2D atlas, Texture2D raisedHand) =>
        new(atlas, raisedHand, 0, YellowLight);

    public static Torch CreateBlue(Texture2D atlas, Texture2D raisedHand) =>
        new(atlas, raisedHand, 1, BlueLight);

    public static Torch CreateRed(Texture2D atlas, Texture2D raisedHand) =>
        new(atlas, raisedHand, 2, RedLight);
}
