using System;

namespace GameApplication;

// 每个装备栏独立记录进度，换装时取消，只有自然结束才触发完成回调。
public sealed class ItemUsePlayback(Func<bool>? canStart = null)
{
    private int _version;
    private int _repeatVersion;
    private double _phase;
    private int _frame;
    private ItemUseContext _context;
    private ItemUseContext? _repeat;

    public ItemUseAction? Current { get; private set; }
    public float RotationDegrees => Current?.GetRotation(_frame) ?? 0;

    public bool TryStart(ItemUseAction? action, ItemUseContext context)
    {
        return action != null && Current == null && Begin(action, new ItemUseRequest(context, canStart));
    }

    private bool Begin(ItemUseAction action, ItemUseRequest request)
    {
        // 世界写入和动画启动共用同一版本。准备期间新启动的动作优先。
        int version = _version;
        bool CanCommit() => request.CanStart && version == _version;
        if (!CanCommit())
            return false;

        return action.Effect.TryBegin(request, () =>
        {
            if (!CanCommit())
                return false;

            _repeat = null;
            _version++;
            Current = action;
            _context = request.Context;
            _phase = 0;
            _frame = 0;
            return true;
        }, CanCommit);
    }

    public bool RequestClick(ItemUseAction action, ItemUseRequest request)
    {
        if (Current != null && (Current != action || !action.RestartOnClick))
            return false;
        return Begin(action, request);
    }

    // 连用意图只在本次物理更新有效，移入界面或松键后不排队补播。
    public bool RequestUse(ItemUseAction action, ItemUseContext context, bool held)
    {
        if (!held)
            return RequestClick(action, new ItemUseRequest(context, canStart));

        // 另一操作仍在按住时，不覆盖当前动作已经记录的连用请求。
        if (Current != null && Current != action)
            return false;
        int repeatVersion = _repeatVersion;
        bool committed = TryStart(action, context);
        if (repeatVersion == _repeatVersion && Current == action && action.RepeatWhileHeld)
            _repeat = context;
        return committed;
    }

    // 完成回调中可能同步暂停。已取出的本帧连用请求也必须失效。
    public void StopRepeating()
    {
        _repeatVersion++;
        _repeat = null;
    }

    public void Cancel()
    {
        _version++;
        StopRepeating();
        Current = null;
        _context = default;
    }

    public bool Advance(float delta)
    {
        if (Current is not { } action)
            return false;

        _phase += delta * action.FrameRate;
        if (_phase >= action.FrameCount)
        {
            var context = _context;
            Current = null;
            _context = default;
            var repeat = _repeat;
            _repeat = null;
            int version = _version;
            int repeatVersion = _repeatVersion;
            action.Complete(context);
            // 回调换装、取消或启动其他动作后，旧的连用请求失效。
            if (_version == version && _repeatVersion == repeatVersion && repeat is ItemUseContext nextContext)
                TryStart(action, nextContext);
            return true;
        }

        _repeat = null;
        int next = (int)_phase;
        if (next == _frame)
            return false;

        _frame = next;
        return true;
    }
}
