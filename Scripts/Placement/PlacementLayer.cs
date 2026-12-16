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
        _factory = factory;
        _world = world;
        world.Placement.Placed += AddPlacement;
        world.Placement.Removed += RemovePlacement;
    }

    public override void _ExitTree()
    {
        if (_world == null)
            return;
        _world.Placement.Placed -= AddPlacement;
        _world.Placement.Removed -= RemovePlacement;
    }

    private void AddPlacement(PlacedObject placed)
    {
        if (_world != null)
            _nodes.Add(placed, _factory.Create(this, placed, _world.CellSize));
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
