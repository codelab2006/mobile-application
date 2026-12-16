using System;
using Godot;

namespace GameApplication;

public partial class TorchLight : PointLight2D
{
    public event Action<Image, Vector2I, int>? MaskChanged;

    private readonly TorchMask _mask = new();
    private int _width;
    private Vector2 _offset;
    private Vector2I _center;
    private int _revision = -1;
#if DEBUG
    private bool _showCenter;
#endif

    public override void _Ready()
    {
        _offset = Position;
    }

    public void ValidateTexture()
    {
        if (Texture == null || Texture.GetWidth() <= 0 || Texture.GetHeight() <= 0)
            throw new InvalidOperationException("Player/TorchLight requires a valid texture");
    }

    public void SetLightSource(ILightSource? source)
    {
        Enabled = source != null;
        if (source != null)
            Color = source.LightColor;
#if DEBUG
        if (_showCenter)
            QueueRedraw();
#endif
    }

#if DEBUG
    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Keycode: Key.P, Pressed: true, Echo: false })
            return;

        _showCenter = !_showCenter;
        QueueRedraw();
        GetViewport().SetInputAsHandled();
    }

    public override void _Draw()
    {
        if (!_showCenter || !Enabled)
            return;

        // 直接标记点光源的局部原点，随光源一起移动和翻转。
        DrawRect(new Rect2(-2.5f, -2.5f, 5, 5), Colors.Black);
        DrawRect(new Rect2(-1.5f, -1.5f, 3, 3), Colors.Red);
    }
#endif

    public void UpdateLight(World world, bool facingLeft)
    {
        if (!Enabled)
            return;

        Position = new Vector2(facingLeft ? -_offset.X : _offset.X, _offset.Y);

        var center = (Vector2I)(GlobalPosition / world.CellSize).Floor();
        int radius = Mathf.CeilToInt(Texture.GetWidth() * TextureScale / (2 * world.CellSize));
        int width = TorchMask.WidthForRadius(radius);
        if (_revision == world.Revision && _center == center && _width == width)
            return;

        _center = center;
        _revision = world.Revision;
        _width = width;
        var first = center - Vector2I.One * (width / 2);
        var pixels = _mask.Build(world, center, radius);
        using var image = Image.CreateFromData(width, width, false, Image.Format.R8, pixels);
        MaskChanged?.Invoke(image, first * world.CellSize, world.CellSize);
    }
}
