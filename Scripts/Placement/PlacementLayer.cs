using System;
using System.Collections.Generic;
using Godot;

namespace GameApplication;

public partial class PlacementLayer : Node2D
{
    // 按左上格归组，合并完整包围盒以覆盖跨区块物体。
    private sealed class Chunk
    {
        public Dictionary<PlacedObject, Node2D> Nodes { get; } = [];
        public Rect2 Bounds { get; set; }
        public bool Active { get; set; }
    }

    private readonly Dictionary<Vector2I, Chunk> _chunks = [];
    private Rect2? _lastView;
    private PlacedObjectFactory _factory = null!;
    private World? _world;

#if TOOLS
    public WorldPlacement Placement => _world!.Placement;
#endif

    public void Initialize(World world, PlacedObjectFactory factory)
    {
        if (_world != null)
            throw new InvalidOperationException("Placement layer already initialized");
        _factory = factory;
        _world = world;
        if (IsNodeReady())
            BindView();
    }

    public override void _Ready()
    {
        if (_world != null)
            BindView();
    }

    private void BindView()
    {
        // 离树时光源已注销，支撑也可能改变。以现有占用为准重建节点。
        foreach (var chunk in _chunks.Values)
            foreach (var node in chunk.Nodes.Values)
                node.Free();
        _chunks.Clear();
        _lastView = null;
        _world!.Placement.BindView(TryAddPlacement, RemovePlacement, CanAcceptPlacement);
    }

    public override void _ExitTree()
    {
        if (_world == null)
            return;
        _world.Placement.UnbindView(TryAddPlacement);
        RequestReady();
    }

    private bool CanAcceptPlacement() => IsInsideTree() && !IsQueuedForDeletion();

    private bool TryAddPlacement(PlacedObject placed)
    {
        if (_world == null || !CanAcceptPlacement() ||
            _factory.Create(this, placed, _world.CellSize) is not { } node)
            return false;

        if (IsQueuedForDeletion())
        {
            node.Free();
            return false;
        }

        var key = World.ChunkAt(placed.Bounds.Position);
        var bounds = _world.CellBounds(placed.Bounds);
        if (!_chunks.TryGetValue(key, out var chunk))
            _chunks.Add(key, chunk = new Chunk { Bounds = bounds });
        chunk.Bounds = chunk.Bounds.Merge(bounds);
        chunk.Nodes.Add(placed, node);
        chunk.Active = true;
        _lastView = null;
        return true;
    }

    private void RemovePlacement(PlacedObject placed)
    {
        var key = World.ChunkAt(placed.Bounds.Position);
        if (_chunks.TryGetValue(key, out var chunk) && chunk.Nodes.Remove(placed, out var node))
        {
            if (chunk.Nodes.Count == 0)
                _chunks.Remove(key);
            RemoveChild(node);
            node.QueueFree();
        }
    }

    public override void _Process(double delta)
    {
        if (_world == null || _chunks.Count == 0)
            return;

        var view = (GetGlobalTransformWithCanvas().AffineInverse() * GetViewportRect()).Grow(_world.CellSize);
        if (_lastView == view)
            return;
        _lastView = view;
        foreach (var chunk in _chunks.Values)
        {
            bool active = view.Intersects(chunk.Bounds);
            if (!active && !chunk.Active)
                continue;
            chunk.Active = active;
            foreach (var (placed, node) in chunk.Nodes)
            {
                bool visible = active && view.Intersects(_world.CellBounds(placed.Bounds));
                if (visible == node.Visible)
                    continue;
                node.Visible = visible;
                node.ProcessMode = visible ? ProcessModeEnum.Inherit : ProcessModeEnum.Disabled;
            }
        }
    }
}
