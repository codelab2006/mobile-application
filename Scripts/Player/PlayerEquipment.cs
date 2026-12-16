using System;
using Godot;

namespace GameApplication;

public partial class PlayerEquipment : Node2D
{
    private ItemUsePlayback _playback = null!;
    private AnimatedSprite2D _itemSprite = null!;
    private Sprite2D _hand = null!;
    private Item? _item;

    public override void _Ready()
    {
        _itemSprite = GetNodeOrNull<AnimatedSprite2D>("Item");
        _hand = GetNodeOrNull<Sprite2D>("Hand");
        if (_itemSprite == null || GetViewport() is not SubViewport composite)
            return;

        // 静止时角色合成视口只在画面变化时刷新。
        _itemSprite.FrameChanged += () => composite.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
    }

    public void ValidateParts()
    {
        if (_itemSprite == null || _hand == null)
            throw new InvalidOperationException("Missing Equipment/Item or Equipment/Hand");
    }

    public void Equip(Item? item, ItemUsePlayback playback)
    {
        _playback = playback;
        _item = item;
        _itemSprite.Stop();
        _itemSprite.SpriteFrames = item?.Frames;
        if (item == null)
            return;

        _itemSprite.Scale = Vector2.One * item.Scale;
        if (item.Frames.GetFrameCount("default") > 1)
            _itemSprite.Play();
    }

    // 以角色合成纹理中心为原点，手和道具共享同一旋转中心。
    public bool ApplyPose(bool jumping, bool running, int handOffset, Texture2D hand)
    {
        Visible = _item != null && (!jumping || _playback.Current != null || _item.VisibleInAir);
        if (!Visible || _item == null)
            return false;

        if (_playback.Current is { } action)
        {
            Position = action.Pivot;
            PlaceHand(hand, action.HandPosition);
            RotationDegrees = _playback.RotationDegrees;
            PlaceItem(action.Pose, action.HandPosition);
        }
        else
        {
            // 没有独立跑姿的道具保持原握姿，不跟随步态摆动。
            var run = running ? _item.Run : null;
            var pose = run ?? _item.Idle;
            Position = run.HasValue ? new Vector2(7 - handOffset, 0) : Vector2.Zero;
            RotationDegrees = 0;
            PlaceHand(pose.Hand, pose.HandPosition, pose.HandRotationDegrees, pose.HandOffset);
            PlaceItem(pose.Item, Vector2.Zero);
        }
        return true;
    }

    private void PlaceHand(Texture2D texture, Vector2 position, float rotation = 0, Vector2 offset = default)
    {
        _hand.RotationDegrees = rotation;
        _hand.Texture = texture;
        _hand.Position = position;
        _hand.Offset = offset - (texture.GetSize() / 2).Floor();
    }

    private void PlaceItem(ItemPose pose, Vector2 offset)
    {
        _itemSprite.Position = pose.Position + offset;
        _itemSprite.RotationDegrees = pose.RotationDegrees;
    }
}
