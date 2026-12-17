using Godot;

namespace GameApplication;

public sealed class Torch : Item, ILightSource, IPlaceable
{
    public static readonly Color YellowLight = TorchDefinition.Yellow.LightColor;
    public static readonly Color BlueLight = TorchDefinition.Blue.LightColor;
    public static readonly Color RedLight = TorchDefinition.Red.LightColor;
    private static readonly PlacementDefinition Definition = new(new Vector2I(1, 2),
        AttachmentSide.Floor | AttachmentSide.LeftWall | AttachmentSide.RightWall | AttachmentSide.BackWall);

    public PlacementDefinition Placement => Definition;
    public override ItemUseAction SecondaryAction { get; }
    public int AtlasRow { get; }
    public LightSettings Settings { get; }
    public Color LightColor { get; }
    public override ItemUseAction UseAction { get; } = ItemUseAction.Swing(new ItemPose(8, 18, 100));

    public Torch(Texture2D atlas, Texture2D raisedHand, TorchDefinition definition)
        : base(CreateFrames(atlas, definition.AtlasRow, 4),
            new HoldPose(raisedHand, new Vector2(-2, -2), new ItemPose(16, -8, -18), -80, new Vector2(0, 7)),
            visibleInAir: true)
    {
        Frames.SetAnimationSpeed("default", 1.0 / 0.18);
        Settings = definition.Settings;
        AtlasRow = definition.AtlasRow;
        LightColor = definition.LightColor;
        SecondaryAction = ItemUseAction.Place(this, new ItemPose(10, 8, 60));
    }

    public SpriteFrames CreatePlacedFrames(Texture2D atlas)
    {
        var frames = CreateFrames(atlas, AtlasRow, 4, new Vector2I(16, 32));
        frames.SetAnimationSpeed("default", Frames.GetAnimationSpeed("default"));
        return frames;
    }

    public static Torch CreateYellow(Texture2D atlas, Texture2D raisedHand) =>
        new(atlas, raisedHand, TorchDefinition.Yellow);

    public static Torch CreateBlue(Texture2D atlas, Texture2D raisedHand) =>
        new(atlas, raisedHand, TorchDefinition.Blue);

    public static Torch CreateRed(Texture2D atlas, Texture2D raisedHand) =>
        new(atlas, raisedHand, TorchDefinition.Red);
}
