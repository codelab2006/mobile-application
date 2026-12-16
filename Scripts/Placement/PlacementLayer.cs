using System;
using System.Collections.Generic;
using Godot;

namespace GameApplication;

public partial class PlacementLayer : Node2D
{
    private readonly Dictionary<PlacedObject, Node2D> _nodes = [];
    private PlacedObjectFactory _factory = null!;
    private World? _world;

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
        ClearNodes();
        try
        {
            _world!.Placement.BindView(TryAddPlacement, RemovePlacement);
        }
        catch
        {
            ClearNodes();
            throw;
        }
    }

    private void ClearNodes()
    {
        foreach (var node in _nodes.Values)
            node.Free();
        _nodes.Clear();
    }

    public override void _ExitTree()
    {
        if (_world == null)
            return;
        _world.Placement.UnbindView(TryAddPlacement);
        RequestReady();
    }

    private bool TryAddPlacement(PlacedObject placed)
    {
        if (_world == null || !IsInsideTree() || IsQueuedForDeletion() ||
            _factory.Create(this, placed, _world.CellSize) is not { } node)
            return false;

        if (IsQueuedForDeletion())
        {
            node.Free();
            return false;
        }

        _nodes.Add(placed, node);
        return true;
    }

    private void RemovePlacement(PlacedObject placed)
    {
        if (_nodes.Remove(placed, out var node))
        {
            RemoveChild(node);
            node.QueueFree();
        }
    }

    public override void _Process(double delta)
    {
        if (_world == null || _nodes.Count == 0)
            return;

        var view = (GetGlobalTransformWithCanvas().AffineInverse() * GetViewportRect()).Grow(_world.CellSize);
        foreach (var (placed, node) in _nodes)
        {
            var bounds = new Rect2(placed.Bounds.Position * _world.CellSize, placed.Bounds.Size * _world.CellSize);
            bool visible = view.Intersects(bounds);
            if (visible != node.Visible)
            {
                node.Visible = visible;
                node.ProcessMode = visible ? ProcessModeEnum.Inherit : ProcessModeEnum.Disabled;
            }
        }
    }
}
