using System;
using Godot;

namespace GameApplication;

public sealed class PlayerAppearance(Texture2D head, Texture2D body, Texture2D hand, Texture2D runHand, Texture2D leg)
{
    public Texture2D Head { get; } = head;
    public Texture2D Body { get; } = body;
    public Texture2D Hand { get; } = hand;
    public Texture2D RunHand { get; } = runHand;
    public Texture2D Leg { get; } = leg;

    public void Validate()
    {
        if (!TextureValidation.IsValid(Head) || !TextureValidation.IsValid(Body) ||
            !TextureValidation.IsValid(Hand) || !TextureValidation.IsValid(RunHand) ||
            !TextureValidation.IsValid(Leg))
            throw new ArgumentException("Missing or invalid player appearance texture");
    }
}
