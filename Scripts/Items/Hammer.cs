using Godot;

namespace GameApplication;

public sealed class Hammer(Texture2D atlas, Texture2D extendedHand, Texture2D flexedHand)
    : SwingTool(atlas, extendedHand, flexedHand, SwingToolDefinition.Hammer);
