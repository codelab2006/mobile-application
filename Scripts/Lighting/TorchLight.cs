using System;
using Godot;

namespace GameApplication;

public partial class TorchLight : PointLight2D
{
    // 每个通道保存一种颜色的独立强度，手持光与放置光共用同一份映射。
    private static readonly Color[] Palette = [Torch.YellowLight, Torch.BlueLight, Torch.RedLight];

    private static Vector3 GetChannel(Color color)
    {
        int index = Array.IndexOf(Palette, color);
        if (index < 0)
            throw new ArgumentException($"Unregistered light color {color}", nameof(color));
        var channel = Vector3.Zero;
        channel[index] = 1;
        return channel;
    }

    public static void BindPalette(ShaderMaterial material) =>
        material.SetShaderParameter("light_colors", Palette);

    private ImageTexture? _texture;
    private ShaderMaterial? _receiver;
    public Vector3 Channel { get; private set; }
    public bool IsLit { get; private set; }
    public float Radius => Texture.GetWidth() * TextureScale / 2;

    private readonly TorchMask _mask = new();
    private bool _composite;
    private int _width;
    private Vector2I _center;
    private int _revision = -1;
#if DEBUG
    private bool _showCenter;
#endif

    public void SetReceiver(ShaderMaterial receiver, bool composite)
    {
        _receiver = receiver;
        _revision = -1;
        _texture = null;
        // 放置光照由独立视口合成，关闭原生点光以免重复叠加。
        _composite = composite;
        Enabled = IsLit && !composite;
        if (!composite)
            receiver.SetShaderParameter("hand_channel", Channel);
    }

    public void ValidateTexture()
    {
        if (Texture == null || Texture.GetWidth() <= 0 || Texture.GetHeight() <= 0)
            throw new InvalidOperationException("TorchLight requires a valid texture");
    }

    public void SetLightSource(ILightSource? source)
    {
        IsLit = source != null;
        Enabled = IsLit && !_composite;
        if (source != null)
        {
            Color = source.LightColor;
            Channel = GetChannel(source.LightColor);
            if (!_composite)
                _receiver?.SetShaderParameter("hand_channel", Channel);
        }
#if DEBUG
        if (_showCenter)
            QueueRedraw();
#endif
    }

#if DEBUG
    public void ShowCenter(bool visible)
    {
        _showCenter = visible;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (!_showCenter || !IsLit)
            return;

        // 直接标记点光源的局部原点，随光源一起移动和翻转。
        DrawRect(new Rect2(-2.5f, -2.5f, 5, 5), Colors.Black);
        DrawRect(new Rect2(-1.5f, -1.5f, 3, 3), Colors.Red);
    }
#endif

    public void UpdateLight(World world)
    {
        if (!IsLit || _receiver == null)
            return;

        var center = (Vector2I)(GlobalPosition / world.CellSize).Floor();
        int radius = Mathf.CeilToInt(Radius / world.CellSize);
        int width = TorchMask.WidthForRadius(radius);
        if (_revision == world.Revision && _center == center && _width == width)
            return;

        _center = center;
        _revision = world.Revision;
        _width = width;
        var first = center - Vector2I.One * (width / 2);
        var pixels = _mask.Build(world, center, radius);
        using var image = Image.CreateFromData(width, width, false, Image.Format.R8, pixels);
        if (_texture == null)
        {
            _texture = ImageTexture.CreateFromImage(image);
            _receiver.SetShaderParameter("torch_mask", _texture);
        }
        else if (_texture.GetSize() != image.GetSize())
            _texture.SetImage(image);
        else
            _texture.Update(image);

        var origin = first * world.CellSize;
        int size = width * world.CellSize;
        _receiver.SetShaderParameter("torch_rect", new Vector4(origin.X, origin.Y, size, size));
    }
}
