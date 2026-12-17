using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;

namespace GameApplication;

// 只用于已提交的变更。按原顺序通知所有订阅者，批次结束后保留首个异常的堆栈。
public struct CommitNotifications
{
    private Exception? _failure;

    public void Send(Action? handlers)
    {
        foreach (var handler in Delegate.EnumerateInvocationList(handlers))
        {
            try { handler(); }
            catch (Exception error) { _failure ??= error; }
        }
    }

    public void Send<T>(Action<T>? handlers, T value)
    {
        foreach (var handler in Delegate.EnumerateInvocationList(handlers))
        {
            try { handler(value); }
            catch (Exception error) { _failure ??= error; }
        }
    }

    public void Send<T1, T2>(Action<T1, T2>? handlers, T1 first, T2 second)
    {
        foreach (var handler in Delegate.EnumerateInvocationList(handlers))
        {
            try { handler(first, second); }
            catch (Exception error) { _failure ??= error; }
        }
    }

    public void ThrowIfFailed()
    {
        if (_failure != null)
            ExceptionDispatchInfo.Throw(_failure);
    }
}

// 同一提交源独立排队。同步操作可嵌套提交，观察者始终按提交时的订阅列表和顺序接收事件。
public sealed class CommitQueue<T>
{
    private readonly Queue<(Action<T> Handlers, T Value)> _pending = new();
    private bool _dispatching;

    public void Publish(Action<T>? handlers, T value, Action? onCommitted = null)
    {
        if (handlers != null)
            _pending.Enqueue((handlers, value));
        Dispatch(onCommitted, null, null);
    }

    public void PublishBatch(Action<T>? handlers, List<T> values, Action<T>? onCommitted)
    {
        if (handlers != null)
            foreach (var value in values)
                _pending.Enqueue((handlers, value));
        Dispatch(null, values, onCommitted);
    }

    private void Dispatch(Action? onCommitted, List<T>? values, Action<T>? onEach)
    {
        bool nested = _dispatching;
        _dispatching = true;
        var notifications = new CommitNotifications();
        try
        {
            notifications.Send(onCommitted);
            if (values != null && onEach != null)
                foreach (var value in values)
                    notifications.Send(onEach, value);

            if (!nested)
                while (_pending.TryDequeue(out var next))
                    notifications.Send(next.Handlers, next.Value);
        }
        finally
        {
            _dispatching = nested;
        }
        notifications.ThrowIfFailed();
    }
}
