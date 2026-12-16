using Godot;

namespace GameApplication;

public class SwingTool : Item
{
    public override ItemUseAction UseAction { get; }

    public SwingTool(Texture2D atlas, Texture2D extendedHand, Texture2D flexedHand, SwingToolDefinition definition)
        : base(CreateFrames(atlas, definition.Row, frameSize: definition.FrameSize),
            HoldPose.Extended(extendedHand, definition.Idle),
            HoldPose.Flexed(flexedHand, definition.Run), definition.Scale)
    {
        UseAction = definition.Action;
    }
}
