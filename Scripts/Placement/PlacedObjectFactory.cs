using System;
using System.Collections.Generic;
using Godot;

namespace GameApplication;

public sealed class PlacedObjectFactory
{
    private readonly Dictionary<Type, Func<Node, PlacedObject, int, Node2D?>> _creators = [];

    public void Register<TItem, TNode>(PackedScene scene, Action<TNode, TItem, PlacedObject, int> initialize,
        Func<TItem, bool>? canCreate = null)
        where TItem : IPlaceable where TNode : Node2D
    {
        _creators.Add(typeof(TItem), (parent, placed, cellSize) =>
        {
            var item = (TItem)placed.Item;
            if (canCreate != null && !canCreate(item))
                return null;
            var node = scene.Instantiate();
            try
            {
                if (node is not TNode root)
                    throw new InvalidOperationException($"Expected {typeof(TNode).Name} in {scene.ResourcePath}");
                parent.AddChild(root);
                initialize(root, item, placed, cellSize);
                if (!GodotObject.IsInstanceValid(root) || root.IsQueuedForDeletion() || root.GetParent() != parent)
                    throw new InvalidOperationException("Placement initialization removed the prepared node");
                return root;
            }
            catch
            {
                // 触发 _ExitTree，释放初始化过程中已注册的光源等资源。
                if (GodotObject.IsInstanceValid(node))
                    node.Free();
                throw;
            }
        });
    }

    public Node2D? Create(Node parent, PlacedObject placed, int cellSize) =>
        _creators.TryGetValue(placed.Item.GetType(), out var create)
            ? create(parent, placed, cellSize)
            : null;
}
