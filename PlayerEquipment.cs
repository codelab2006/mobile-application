using Godot;

namespace GameApplication;

public partial class PlayerEquipment : Node2D
{
    private readonly int _frameCount = 6;
    private readonly float _frameRate = 18f;
    private Sprite2D _itemSprite = null!;
    private Sprite2D _hand = null!;
    private Texture2D _extended = null!;
    private Texture2D _flexed = null!;
    private Item? _item;
    private double _phase;
    private int _frame = -1;

    public override void _Ready()
    {
        _itemSprite = GetNode<Sprite2D>("Item");
        _hand = GetNode<Sprite2D>("Hand");
    }

    public void SetHoldTextures(Texture2D extended, Texture2D flexed)
    {
        _extended = extended;
        _flexed = flexed;
    }

    public void Equip(Item? item)
    {
        _frame = -1;
        _item = item;
        _itemSprite.Texture = item?.Icon;
        _itemSprite.Scale = Vector2.One * (item?.Scale ?? 1);
    }

    public bool StartSwing()
    {
        if (_item == null || _frame >= 0)
            return false;

        _phase = 0;
        _frame = 0;
        return true;
    }

    public bool Advance(float delta)
    {
        if (_frame < 0)
            return false;

        _phase += delta * _frameRate;
        int next = _phase >= _frameCount ? -1 : (int)_phase;
        if (next == _frame)
            return false;

        _frame = next;
        return true;
    }

    // 以角色合成纹理中心为原点，手和道具共享同一旋转中心。
    public bool ApplyPose(bool jumping, bool running, int handOffset, Texture2D hand)
    {
        Visible = _item != null && (!jumping || _frame >= 0);
        if (!Visible || _item == null)
            return false;

        if (_frame >= 0)
        {
            Position = new Vector2(-5, -3);
            RotationDegrees = -175 + _frame * 30;
            var offset = new Vector2(0, 7);
            PlaceHand(hand, offset);
            PlaceItem(_item.Swing, offset);
        }
        else if (running)
        {
            Position = new Vector2(7 - handOffset, 0);
            RotationDegrees = 0;
            PlaceHand(_flexed, new Vector2(-7, 1));
            PlaceItem(_item.Run, Vector2.Zero);
        }
        else
        {
            Position = Vector2.Zero;
            RotationDegrees = 0;
            PlaceHand(_extended, new Vector2(-7, 4));
            PlaceItem(_item.Idle, Vector2.Zero);
        }
        return true;
    }

    private void PlaceHand(Texture2D texture, Vector2 position)
    {
        _hand.Texture = texture;
        _hand.Position = position;
        _hand.Offset = -(texture.GetSize() / 2).Floor();
    }

    private void PlaceItem(ItemPose pose, Vector2 offset)
    {
        _itemSprite.Position = pose.Position + offset;
        _itemSprite.RotationDegrees = pose.RotationDegrees;
    }
}
