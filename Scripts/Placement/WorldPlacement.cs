using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace GameApplication;

public sealed class WorldPlacement
{
    private readonly PlacementRules _rules;
    private readonly Dictionary<Vector2I, PlacedObject> _occupied = [];
    private Func<PlacedObject, bool>? _prepare;
    private Func<bool>? _canCommitView;
    private Action<PlacedObject>? _removeView;
    private readonly CommitQueue<PlacedObject> _notifications = new();
    private bool _preparing;
    private bool _requiresView;

    public event Action<PlacedObject>? Placed;
    public event Action<PlacedObject>? Removed;

    public WorldPlacement(World world)
    {
        _rules = new PlacementRules(world, GetAt);
        world.CellChanged += CheckSupport;
    }

    // 纯规则世界允许直接提交。一旦接入显示层，脱离期间禁止新增占用。
    public void BindView(Func<PlacedObject, bool> prepare, Action<PlacedObject> rollback,
        Func<bool>? canCommitView = null)
    {
        if (_prepare != null || _preparing)
            throw new InvalidOperationException("Placement view already bound or preparing");
        _requiresView = true;
        _prepare = prepare;
        _canCommitView = canCommitView;
        // 恢复期间只清理已创建的显示，尚未恢复或正在初始化的对象由下面的复查处理。
        var restored = new HashSet<PlacedObject>();
        _removeView = placed =>
        {
            if (restored.Remove(placed))
                rollback(placed);
        };
        _preparing = true;
        try
        {
            // 恢复节点时同样禁止嵌套放置。初始化回调仍可编辑地形、移除支撑。
            foreach (var placed in _occupied.Values.Distinct().ToArray())
            {
                var cell = placed.Bounds.Position;
                if (GetAt(cell) != placed)
                    continue;
                if (!prepare(placed))
                    throw new InvalidOperationException("Cannot restore placement view");
                if (GetAt(cell) == placed && _prepare == prepare)
                    restored.Add(placed);
                else
                    rollback(placed);
                if (_prepare != prepare)
                    throw new InvalidOperationException("Placement view detached during restore");
            }
            _removeView = rollback;
        }
        catch (Exception failure)
        {
            UnbindView(prepare);
            // 先解绑，避免回滚中的地形编辑再次触发显示清理。始终传播最初的恢复异常。
            foreach (var placed in restored)
            {
                try { rollback(placed); }
                catch (Exception error) { failure.Data[placed] = error; }
            }
            throw;
        }
        finally
        {
            _preparing = false;
        }
    }

    public void UnbindView(Func<PlacedObject, bool> prepare)
    {
        if (_prepare != prepare)
            return;
        _prepare = null;
        _canCommitView = null;
        _removeView = null;
    }

    public PlacedObject? GetAt(Vector2I cell) => _occupied.GetValueOrDefault(cell);

    public bool TryPlace(IPlaceable item, Vector2I target, Vector2I player, bool facingLeft,
        Action? onCommitted = null, Func<Vector2I?>? currentPlayer = null)
    {
        if (_preparing)
            return false;

        var placed = _rules.Find(item, target, player, facingLeft);
        if (placed == null || !Prepare(placed, target, player, currentPlayer))
            return false;

        var area = placed.Bounds;
        for (int y = area.Position.Y; y < area.End.Y; y++)
            for (int x = area.Position.X; x < area.End.X; x++)
                _occupied.Add(new Vector2I(x, y), placed);
        _notifications.Publish(Placed, placed, onCommitted);
        return true;
    }

    private bool Prepare(PlacedObject placed, Vector2I target, Vector2I player, Func<Vector2I?>? currentPlayer)
    {
        var prepare = _prepare;
        if (prepare == null && _requiresView)
            return false;
        if (prepare == null && currentPlayer == null)
            return true;

        var rollback = _removeView;
        bool needsRollback = false;
        _preparing = true;
        try
        {
            if (prepare != null)
            {
                if (!prepare(placed))
                    return false;
                needsRollback = true;
            }

            // 初始化期间可能暂停、换装、移动或修改地形。只复查原候选，不重新选面。
            var position = currentPlayer == null ? player : currentPlayer();
            // 玩家复查可能请求释放显示层，显示层自身的检查也可能同步解绑。
            if (position is not { } cell || _canCommitView?.Invoke() == false || _prepare != prepare ||
                !_rules.CanReach(target, cell) ||
                !_rules.CanPlace(placed.Bounds, placed.Side, cell))
                return false;

            needsRollback = false;
            return true;
        }
        finally
        {
            try
            {
                if (needsRollback)
                    rollback?.Invoke(placed);
            }
            finally
            {
                _preparing = false;
            }
        }
    }

    public bool TryRemove(Vector2I cell)
    {
        if (GetAt(cell) is not { } placed)
            return false;

        RemoveAll([placed]);
        return true;
    }

    private void RemoveAll(List<PlacedObject> removed)
    {
        // 同一支撑上的物体一起提交。即使监听器失败，其他占用和显示也已清理。
        foreach (var placed in removed)
        {
            var bounds = placed.Bounds;
            for (int y = bounds.Position.Y; y < bounds.End.Y; y++)
                for (int x = bounds.Position.X; x < bounds.End.X; x++)
                    _occupied.Remove(new Vector2I(x, y));
        }

        _notifications.PublishBatch(Removed, removed, _removeView);
    }

    private void CheckSupport(int row, int column)
    {
        if (_occupied.Count == 0)
            return;

        List<PlacedObject>? removed = null;
        var cell = new Vector2I(column, row);
        Check(cell);
        Check(cell + Vector2I.Up);
        Check(cell + Vector2I.Left);
        Check(cell + Vector2I.Right);
        if (removed != null)
            RemoveAll(removed);

        void Check(Vector2I occupied)
        {
            if (GetAt(occupied) is { } placed && !_rules.Supported(placed.Bounds, placed.Side)
                && removed?.Contains(placed) != true)
                (removed ??= []).Add(placed);
        }
    }
}
