using System;
using Godot;

namespace GameApplication;

// 一次请求的权限只在开始和提交时使用。完成回调仅保留原始目标。
public readonly struct ItemUseRequest(ItemUseContext context, Func<bool>? canStart = null,
    ItemUseRequest.PlaceItem? place = null)
{
    public delegate bool PlaceItem(IPlaceable item, Vector2I cell, Action onCommitted, Func<bool> canCommit);

    public ItemUseContext Context { get; } = context;
    public bool CanStart => canStart?.Invoke() != false;

    public bool TryPlace(IPlaceable item, Action onCommitted, Func<bool> canCommit) =>
        (place ?? Context.User.TryPlace)(item, Context.Cell, onCommitted, canCommit);
}
