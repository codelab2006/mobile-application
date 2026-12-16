using Godot;

namespace GameApplication;

public partial class PlayerEquipment : Node2D
{
    private readonly ItemUsePlayback _playback = new();
    private AnimatedSprite2D _itemSprite = null!;
    private Sprite2D _hand = null!;
    private Item? _item;

    public override void _Ready()
    {
        _itemSprite = GetNode<AnimatedSprite2D>("Item");
        _hand = GetNode<Sprite2D>("Hand");
        // 静止时角色合成视口只在画面变化时刷新。
        var composite = (SubViewport)GetViewport();
        _itemSprite.FrameChanged += () => composite.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
    }

    public void Equip(Item? item)
    {
        _playback.Cancel();
        _item = item;
        _itemSprite.Stop();
        _itemSprite.SpriteFrames = item?.Frames;
        if (item == null)
            return;

        _itemSprite.Scale = Vector2.One * item.Scale;
        if (item.Frames.GetFrameCount("default") > 1)
            _itemSprite.Play();
    }

    public bool CanUseItem => _item?.UseAction != null;

    public bool StartItemUse() => _playback.TryStart(_item?.UseAction);

    public bool Advance(float delta) => _playback.Advance(delta);

    // 以角色合成纹理中心为原点，手和道具共享同一旋转中心。
    public bool ApplyPose(bool jumping, bool running, int handOffset, Texture2D hand)
    {
        Visible = _item != null && (!jumping || _playback.Current != null || _item.VisibleInAir);
        if (!Visible || _item == null)
            return false;

        if (_playback.Current is { } action)
        {
            Position = new Vector2(-5, -3);
            var offset = new Vector2(0, 7);
            PlaceHand(hand, offset);
            RotationDegrees = _playback.RotationDegrees;
            PlaceItem(action.Pose, offset);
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
