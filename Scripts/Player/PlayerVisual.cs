using System;
using Godot;

namespace GameApplication;

public partial class PlayerVisual : Sprite2D
{
    // 手和腿共用步态相位，前后腿相差半个周期。
    private readonly int[] _handOffsets = [7, 9, 10, 10, 7, 5, 4, 4];
    private readonly Vector2[] _legOffsets =
    [
        new(1, 16), new(0, 16), new(-3, 16), new(-4, 16),
        new(-1, 16), new(0, 14), new(3, 13), new(4, 16)
    ];

    private SubViewport _composite = null!;
    private PlayerEquipment _equipment = null!;
    private Sprite2D _head = null!;
    private Sprite2D _body = null!;
    private Sprite2D _backHand = null!;
    private Sprite2D _frontHand = null!;
    private Sprite2D _backRunHand = null!;
    private Sprite2D _frontRunHand = null!;
    private Sprite2D _backLeg = null!;
    private Sprite2D _frontLeg = null!;
    private float _phase;
    private int _frame;
    private Pose _pose = Pose.Jump;

    private enum Pose { Idle, Run, Jump }

    public override void _Ready()
    {
        _composite = GetNodeOrNull<SubViewport>("Composite");
        var parts = _composite?.GetNodeOrNull<Node2D>("Parts");
        if (_composite == null || parts == null)
            return;

        _equipment = parts.GetNodeOrNull<PlayerEquipment>("Equipment");
        _head = parts.GetNodeOrNull<Sprite2D>("Head");
        _body = parts.GetNodeOrNull<Sprite2D>("Body");
        _backHand = parts.GetNodeOrNull<Sprite2D>("BackHand");
        _frontHand = parts.GetNodeOrNull<Sprite2D>("FrontHand");
        _backRunHand = parts.GetNodeOrNull<Sprite2D>("BackRunHand");
        _frontRunHand = parts.GetNodeOrNull<Sprite2D>("FrontRunHand");
        _backLeg = parts.GetNodeOrNull<Sprite2D>("BackLeg");
        _frontLeg = parts.GetNodeOrNull<Sprite2D>("FrontLeg");
        Texture = _composite.GetTexture();
    }

    public void ValidateParts()
    {
        if (_equipment == null || _head == null || _body == null || _backHand == null || _frontHand == null ||
            _backRunHand == null || _frontRunHand == null || _backLeg == null || _frontLeg == null)
            throw new InvalidOperationException("Incomplete Player/Visual/Composite/Parts");
        _equipment.ValidateParts();
    }

    public void ApplyAppearance(PlayerAppearance appearance)
    {
        ArgumentNullException.ThrowIfNull(appearance);
        // 贴图可能在外观创建后释放，写入第一个部件前先检查整套外观。
        appearance.Validate();
        SetTexture(_head, appearance.Head);
        SetTexture(_body, appearance.Body);
        SetTexture(_backHand, appearance.Hand);
        SetTexture(_frontHand, appearance.Hand);
        SetTexture(_backRunHand, appearance.RunHand);
        SetTexture(_frontRunHand, appearance.RunHand);
        SetTexture(_backLeg, appearance.Leg);
        SetTexture(_frontLeg, appearance.Leg);
        ApplyPose(_pose, _frame);
    }

    private static void SetTexture(Sprite2D part, Texture2D texture)
    {
        part.Texture = texture;
        part.Centered = false;
        part.Offset = -GetCenter(texture);
    }

    // 奇数尺寸向下取整，避免未旋转的部件落在半像素上。
    private static Vector2 GetCenter(Texture2D texture) => (texture.GetSize() / 2).Floor();

    public void Equip(Item? item, ItemUsePlayback playback)
    {
        _equipment.Equip(item, playback);
        ApplyPose(_pose, _frame);
    }

    public void RefreshPose() => ApplyPose(_pose, _frame);

    public void UpdatePose(bool grounded, float horizontalSpeed, float speedRatio, float delta, bool handChanged)
    {
        if (!grounded || horizontalSpeed == 0)
        {
            _phase = 0;
            SetPose(grounded ? Pose.Idle : Pose.Jump, 0, handChanged);
            return;
        }

        SetPose(Pose.Run, (int)_phase, handChanged);
        _phase = (_phase + Mathf.Lerp(16f, 24f, speedRatio) * delta) % _legOffsets.Length;
    }

    private void SetPose(Pose pose, int frame, bool handChanged)
    {
        if (!handChanged && _pose == pose && _frame == frame)
            return;

        _pose = pose;
        _frame = frame;
        ApplyPose(pose, frame);
    }

    private void ApplyPose(Pose pose, int frame)
    {
        if (_head.Texture == null)
            return;

        bool running = pose == Pose.Run;
        _backHand.Visible = _frontHand.Visible = !running;
        _backRunHand.Visible = _frontRunHand.Visible = running;
        Position = pose == Pose.Idle || (running && frame % 4 == 0) ? Vector2.Down : Vector2.Zero;

        switch (pose)
        {
            case Pose.Idle:
                Place(_backHand, new Vector2(7, 4));
                Place(_frontHand, new Vector2(-7, 4));
                Place(_backLeg, new Vector2(2, 16));
                Place(_frontLeg, new Vector2(-2, 16));
                break;
            case Pose.Run:
                _backRunHand.Position = new Vector2(_handOffsets[frame], 1);
                _frontRunHand.Position = new Vector2(-_handOffsets[frame], 1);
                Place(_backLeg, _legOffsets[frame]);
                Place(_frontLeg, _legOffsets[(frame + 4) % _legOffsets.Length]);
                break;
            case Pose.Jump:
                // 将手臂和腿的旋转中心分别移到肩部和髋部。
                Place(_backHand, new Vector2(7, -6), -163, new Vector2(-1, 7));
                Place(_frontHand, new Vector2(-7, -6), 163, new Vector2(-1, 7));
                Place(_backLeg, new Vector2(2, 8), -28, new Vector2(0, 8));
                Place(_frontLeg, new Vector2(-2, 8), 28, new Vector2(0, 8));
                break;
        }

        if (_equipment.ApplyPose(pose == Pose.Jump, running, _handOffsets[frame], _frontHand.Texture))
            _frontHand.Visible = _frontRunHand.Visible = false;

        _composite.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
    }

    private static void Place(Sprite2D part, Vector2 position, float angle = 0, Vector2 offset = default)
    {
        part.Position = position;
        part.RotationDegrees = angle;
        part.Offset = offset - GetCenter(part.Texture);
    }
}
