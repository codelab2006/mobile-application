using System;

namespace GameApplication;

// 开始条件在提交前执行，完成效果只在动画自然结束时执行。
public sealed class ItemUseEffect
{
    private readonly Func<ItemUseContext, Func<bool>, bool> _begin;
    private readonly Action<ItemUseContext>? _completed;

    public ItemUseEffect(Func<ItemUseContext, bool>? tryBegin = null, Action<ItemUseContext>? completed = null)
        : this((context, start) => (tryBegin == null || tryBegin(context)) && start(), completed)
    {
    }

    // 自行提交的效果在提交点同步调用一次 start，向调用方返回实际提交结果。
    public ItemUseEffect(Func<ItemUseContext, Func<bool>, bool> begin, Action<ItemUseContext>? completed = null)
    {
        ArgumentNullException.ThrowIfNull(begin);
        _begin = begin;
        _completed = completed;
    }

    public static ItemUseEffect Place(IPlaceable item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return new((context, start) => context.User.TryPlace(item, context.Cell, () => start()));
    }

    public bool TryBegin(ItemUseContext context, Func<bool> start) => _begin(context, start);

    public void Complete(ItemUseContext context) => _completed?.Invoke(context);
}
