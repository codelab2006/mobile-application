using System;
using Godot;

namespace GameApplication;

public partial class ItemLight : PointLight2D
{
    private ImageTexture? _texture;
    private ShaderMaterial? _receiver;
    private LightPalette? _palette;
    private int _colorIndex = -1;

    public Vector3 Channel => _colorIndex < 0 ? Vector3.Zero : (_colorIndex % 3) switch
    {
        0 => Vector3.Right,
        1 => Vector3.Up,
        _ => Vector3.Back
    };
    public bool IsLit { get; private set; }
    public float Radius => Texture.GetWidth() * TextureScale / 2;

    private readonly TerrainLightMask _mask = new();
    private bool _composite;
    private int _width;
    private int _wallDepth;
    private Vector2I _center;
    private int _revision = -1;
#if DEBUG
    private bool _showCenter;
#endif

    public void SetReceiver(ShaderMaterial receiver, bool composite, LightPalette palette)
    {
        _colorIndex = IsLit ? palette.IndexOf(Color) : -1;
        _palette = palette;
        _receiver = receiver;
        _revision = -1;
        _texture = null;
        // 放置光照由独立视口合成，关闭原生点光以免重复叠加。
        _composite = composite;
        Enabled = IsLit && !composite;
        if (!composite)
            receiver.SetShaderParameter("hand_index", _colorIndex);
    }

    public void ValidateTexture()
    {
        if (!TextureValidation.IsValid(Texture))
            throw new InvalidOperationException("TorchLight requires a valid texture");
    }

    private int ColorIndex(Color color, LightPalette? palette) =>
        (palette ?? _palette ?? throw new InvalidOperationException("Missing light palette")).IndexOf(color);

    public void ValidateSource(ILightSource? source, int? cellSize = null)
    {
        if (source == null)
            return;
        ColorIndex(source.LightColor, null);
        TerrainLightMask.RadiusInCells(source.Settings.Radius, cellSize ?? WorldSettings.Default.CellSize);
    }

    public void SetLightSource(ILightSource? source, LightPalette? palette = null, int? cellSize = null)
    {
        var color = source?.LightColor;
        var settings = source?.Settings;
        int index = color.HasValue ? ColorIndex(color.Value, palette) : -1;
        if (settings != null)
        {
            TerrainLightMask.RadiusInCells(settings.Radius, cellSize ?? WorldSettings.Default.CellSize);
            ValidateTexture();
            TextureScale = settings.Radius / (Texture.GetWidth() / 2f);
            Energy = settings.Energy;
            if (_wallDepth != settings.WallDepth)
            {
                _wallDepth = settings.WallDepth;
                _revision = -1;
            }
        }
        _colorIndex = index;
        _palette = palette ?? _palette;
        IsLit = color.HasValue;
        Enabled = IsLit && !_composite;
        if (color.HasValue)
            Color = color.Value;
        if (!_composite)
            _receiver?.SetShaderParameter("hand_index", _colorIndex);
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

        var center = world.PositionToCell(GlobalPosition);
        int radius = TerrainLightMask.RadiusInCells(Radius, world.CellSize);
        int width = TerrainLightMask.WidthForRadius(radius);
        var first = center - Vector2I.One * (width / 2);
        if (_center == center && _width == width &&
            !world.HasChangesSince(new Rect2I(first, Vector2I.One * width), _revision))
        {
            _revision = world.Revision;
            return;
        }

        var pixels = _mask.Build(world, center, radius, _wallDepth);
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

        var origin = world.CellToPosition(first);
        float size = (float)width * world.CellSize;
        _receiver.SetShaderParameter("torch_rect", new Vector4(origin.X, origin.Y, size, size));
        _center = center;
        _width = width;
        _revision = world.Revision;
    }
}
