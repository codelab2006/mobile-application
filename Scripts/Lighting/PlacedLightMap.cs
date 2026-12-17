using System;
using System.Collections.Generic;
using Godot;

namespace GameApplication;

// GL Compatibility 对同一个 CanvasItem 可接收的点光数量有限制，先在世界坐标下叠加放置光。
public partial class PlacedLightMap : SubViewport
{
    private sealed class Entry(ItemLight light, Sprite2D sprite, int page, Rect2 bounds, Rect2I chunks, Rect2I mask)
    {
        public ItemLight Light { get; } = light;
        public Sprite2D Sprite { get; } = sprite;
        public int Page { get; } = page;
        public Rect2 Bounds { get; } = bounds;
        public Rect2I Chunks { get; } = chunks;
        public Rect2I Mask { get; } = mask;
    }

    private readonly Dictionary<ItemLight, Entry> _lights = [];
    private readonly Dictionary<Vector2I, HashSet<Entry>> _chunks = [];
    private HashSet<Entry> _visible = [];
    private HashSet<Entry> _next = [];
    private Rect2I _maskArea;
    private World _world = null!;
    private ColorRect _clear = null!;
    private ShaderMaterial _ambient = null!;
    private Shader _shader = null!;
    private int _revision = -1;
    private Rect2 _view;
#if DEBUG
    private bool _showCenters;

    public void ShowCenters(bool visible)
    {
        _showCenters = visible;
        foreach (var light in _lights.Keys)
            light.ShowCenter(visible);
    }
#endif

    public LightPalette Palette { get; private set; } = null!;

    public void Initialize(World world, ShaderMaterial ambient, LightPalette palette)
    {
        if (_world != null)
            throw new InvalidOperationException("Placed light map already initialized");
        _world = world;
        _ambient = ambient;
        Palette = palette;
        Palette.Bind(_ambient);
        // 乘法混合从白色开始，RGB 通道各记录一种光色的剩余照明空间。
        _clear = new ColorRect { Color = Colors.White, MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(_clear);
        _shader = GD.Load<Shader>("res://Shaders/PlacedLight.gdshader")
            ?? throw new InvalidOperationException("Missing Shaders/PlacedLight.gdshader");
        Disable3D = true;
        GuiDisableInput = true;
        TransparentBg = true;
        RenderTargetUpdateMode = UpdateMode.Disabled;
    }

    // 按照明范围而非光心归组，视口外的灯也可能照入视口。
    private Rect2I ChunkBounds(Rect2 area)
    {
        var first = World.ChunkAt(_world.PositionToCell(area.Position));
        var last = World.ChunkAt(_world.PositionToCell(area.End));
        return new Rect2I(first, last - first + Vector2I.One);
    }

    private static IEnumerable<Vector2I> ChunkKeys(Rect2I chunks)
    {
        for (int y = chunks.Position.Y; y < chunks.End.Y; y++)
            for (int x = chunks.Position.X; x < chunks.End.X; x++)
                yield return new Vector2I(x, y);
    }

    public void Register(ItemLight light)
    {
        if (!light.IsLit || _lights.ContainsKey(light))
            throw new InvalidOperationException("Expected a lit, unregistered light");
        int page = Palette.IndexOf(light.Color) / 3;
        var position = light.GlobalPosition;
        float radius = light.Radius;
        var bounds = new Rect2(position, Vector2.Zero).Grow(radius);
        var center = _world.PositionToCell(position);
        int reach = TerrainLightMask.WidthForRadius(TerrainLightMask.RadiusInCells(radius, _world.CellSize)) / 2;
        var mask = new Rect2I(center, Vector2I.One).Grow(reach);
        var material = new ShaderMaterial { Shader = _shader };
        light.SetReceiver(material, composite: true, Palette);
        var energy = light.Channel * light.Energy;
        material.SetShaderParameter("page", page);
        material.SetShaderParameter("page_count", Palette.Pages);
        var sprite = new Sprite2D
        {
            Position = position,
            Visible = false,
            Texture = light.Texture,
            Scale = Vector2.One * light.TextureScale,
            Material = material,
            Modulate = new Color(energy.X, energy.Y, energy.Z)
        };
        // AddChild 会同步触发信号。先完成登记，离树回调才能注销同一条记录。
        var entry = new Entry(light, sprite, page, bounds, ChunkBounds(bounds), mask);
        _lights.Add(light, entry);
        foreach (var key in ChunkKeys(entry.Chunks))
        {
            if (!_chunks.TryGetValue(key, out var chunk))
                _chunks.Add(key, chunk = []);
            chunk.Add(entry);
        }
        if (_lights.Count == 1 || bounds.Intersects(_view))
            _revision = -1;
#if DEBUG
        light.ShowCenter(_showCenters);
#endif
        if (_lights.Count == 1)
            _ambient.SetShaderParameter("placed_lights", GetTexture());

        try
        {
            AddChild(sprite);
            if (_lights.GetValueOrDefault(light) != entry)
                return;
            if (!IsInstanceValid(light) || !light.IsInsideTree() || light.IsQueuedForDeletion() ||
                !IsInstanceValid(sprite) || sprite.GetParent() != this || sprite.IsQueuedForDeletion())
                throw new InvalidOperationException("Placed light removed during registration");
        }
        catch
        {
            if (_lights.GetValueOrDefault(light) == entry)
                Unregister(light);
            throw;
        }
    }

    public void Unregister(ItemLight light)
    {
        if (!_lights.Remove(light, out var entry))
            return;
        foreach (var key in ChunkKeys(entry.Chunks))
        {
            var chunk = _chunks[key];
            chunk.Remove(entry);
            if (chunk.Count == 0)
                _chunks.Remove(key);
        }
        if (_visible.Remove(entry))
            _revision = -1;
        if (IsInstanceValid(entry.Sprite))
        {
            entry.Sprite.Hide();
            entry.Sprite.QueueFree();
        }
        if (_lights.Count == 0)
        {
            RenderTargetUpdateMode = UpdateMode.Disabled;
            _ambient.SetShaderParameter("placed_lights", default);
        }
    }

    public void UpdateView(Rect2 view)
    {
        if (_lights.Count == 0)
            return;

        var origin = view.Position.Floor();
        var size = (Vector2I)view.Size.Ceil() + Vector2I.One;
        var area = new Rect2(origin, size);
        if (_view != area || _revision < 0)
            SelectVisible(area, size.Y);
        else if (!_world.HasChangesSince(_maskArea, _revision))
        {
            _revision = _world.Revision;
            return;
        }

        foreach (var entry in _visible)
            entry.Light.UpdateLight(_world);
        RenderTargetUpdateMode = UpdateMode.Once;
        var atlasSize = new Vector2I(size.X, size.Y * Palette.Pages);
        if (Size != atlasSize)
            Size = atlasSize;
        _clear.Position = origin;
        _clear.Size = atlasSize;
        CanvasTransform = new Transform2D(0, -origin);
        _ambient.SetShaderParameter("placed_rect", new Vector4(origin.X, origin.Y, size.X, size.Y));
        _revision = _world.Revision;
        _view = area;
    }

    private void SelectVisible(Rect2 area, int pageHeight)
    {
        // 从旧集合移除仍可见的光源，剩余项本帧离开视野。跨区块的光源只处理一次。
        var chunks = ChunkBounds(area);
        foreach (var key in ChunkKeys(chunks))
        {
            if (!_chunks.TryGetValue(key, out var chunk))
                continue;
            foreach (var entry in chunk)
            {
                if (!area.Intersects(entry.Bounds) || !_next.Add(entry))
                    continue;
                _maskArea = _next.Count == 1 ? entry.Mask : _maskArea.Merge(entry.Mask);
                if (!_visible.Remove(entry))
                    entry.Sprite.Show();
                if (entry.Page != 0)
                    entry.Sprite.Position = entry.Bounds.GetCenter() + Vector2.Down * (entry.Page * pageHeight);
            }
        }
        foreach (var entry in _visible)
            entry.Sprite.Hide();
        _visible.Clear();
        (_visible, _next) = (_next, _visible);
        if (_visible.Count == 0)
            _maskArea = default;
    }
}
