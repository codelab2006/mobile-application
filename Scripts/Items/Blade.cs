using Godot;

namespace GameApplication;

public sealed class Blade(Texture2D atlas, Texture2D extendedHand, Texture2D flexedHand)
    : SwingTool(atlas, extendedHand, flexedHand, SwingToolDefinition.Blade);
