using System;

namespace GameApplication;

// 普通动作以启动动画为提交点。自行修改世界的效果在数据提交后同步通知播放层。
public sealed class ItemUseEffect
{
    private readonly Func<ItemUseContext, bool>? _tryBegin;
    private readonly Action<ItemUseRequest, Action, Func<bool>>? _apply;
    private readonly Func<ItemUseContext, Func<bool>, bool>? _legacyBegin;
    private readonly Action<ItemUseContext>? _completed;

    public ItemUseEffect(Func<ItemUseContext, bool>? tryBegin = null, Action<ItemUseContext>? completed = null)
    {
        _tryBegin = tryBegin;
        _completed = completed;
    }

    private ItemUseEffect(Action<ItemUseRequest, Action, Func<bool>> apply, Action<ItemUseContext>? completed)
    {
        ArgumentNullException.ThrowIfNull(apply);
        _apply = apply;
        _completed = completed;
    }

    public static ItemUseEffect OnCommit(Action<ItemUseContext, Action> apply,
        Action<ItemUseContext>? completed = null)
    {
        ArgumentNullException.ThrowIfNull(apply);
        return new((request, commit, _) => apply(request.Context, commit), completed);
    }

    public static ItemUseEffect Place(IPlaceable item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return new((request, commit, canCommit) => request.TryPlace(item, commit, canCommit), null);
    }

    public ItemUseEffect(Func<ItemUseContext, Func<bool>, bool> begin, Action<ItemUseContext>? completed = null)
    {
        ArgumentNullException.ThrowIfNull(begin);
        _legacyBegin = begin;
        _completed = completed;
    }

    public bool TryBegin(ItemUseContext context, Func<bool> start) =>
        TryBegin(new ItemUseRequest(context), start, static () => true);

    public bool TryBegin(ItemUseRequest request, Func<bool> start, Func<bool> canCommit)
    {
        ArgumentNullException.ThrowIfNull(start);
        ArgumentNullException.ThrowIfNull(canCommit);
        var context = request.Context;
        if (_apply == null && _legacyBegin == null)
            return (_tryBegin == null || _tryBegin(context)) && start();

        bool active = true;
        bool invoked = false;
        bool started = false;
        bool Commit()
        {
            if (!active || invoked)
                throw new InvalidOperationException("Item effect must commit once during the current call.");
            invoked = true;
            started = start();
            return started;
        }

        try
        {
            if (_apply != null)
            {
                _apply(request, () => Commit(), canCommit);
                // 数据已提交，即使换装阻止旧动画，世界变更仍然有效。
                return invoked;
            }

            // 兼容旧委托。成功必须经过提交点，已启动的动作不能再报告失败。
            bool reported = _legacyBegin!(context, Commit);
            if (reported != started)
                throw new InvalidOperationException("Item effect result disagrees with its commit callback.");
            return reported;
        }
        finally
        {
            active = false;
        }
    }

    public void Complete(ItemUseContext context) => _completed?.Invoke(context);
}
