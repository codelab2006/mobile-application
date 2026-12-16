namespace GameApplication;

// 每个装备栏独立记录进度，换装时取消，只有自然结束才触发完成回调。
public sealed class ItemUsePlayback
{
    private double _phase;
    private int _frame;
    private ItemUseContext _context;

    public ItemUseAction? Current { get; private set; }
    public float RotationDegrees => Current?.GetRotation(_frame) ?? 0;

    public bool TryStart(ItemUseAction? action, ItemUseContext context)
    {
        if (action == null || Current != null)
            return false;

        Current = action;
        _context = context;
        _phase = 0;
        _frame = 0;
        return true;
    }

    public void Cancel()
    {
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
            Cancel();
            action.Complete(context);
            return true;
        }

        int next = (int)_phase;
        if (next == _frame)
            return false;

        _frame = next;
        return true;
    }
}
