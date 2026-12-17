using System;
using Godot;

namespace GameApplication;

// 已入队的普通点击只固定 F7 模式。暂停、拖拽、换装和玩家位置始终读取实时状态。
public sealed class PlayerActionRules(Player player, World world, Func<InventorySlots?> inventory,
    Func<bool>? isEditing = null)
{
    public bool CanContinuePhysics => GodotObject.IsInstanceValid(player) && player.IsInsideTree() &&
        !player.IsQueuedForDeletion() && player.CanProcess() && !player.GetTree().Paused;

    public bool CanAct => CanContinuePhysics && inventory() is null or { Dragged: null, IsCommitting: false };
    public bool CanUseItem => CanAct && isEditing?.Invoke() != true;

    public bool TryPlace(IPlaceable item, Vector2I cell, Action? onCommitted = null, Func<bool>? canCommit = null)
    {
        if (!CanUseItem)
            return false;

        var slots = inventory();
        var equipment = slots?.CurrentEquipment;
        Vector2I? CurrentCell()
        {
            if (canCommit?.Invoke() == false || !CanUseItem || slots != inventory())
                return null;
            if (equipment is { } snapshot && slots?.MatchesEquipment(snapshot) != true)
                return null;
            return world.PositionToCell(player.Position);
        }

        return world.Placement.TryPlace(item, cell, world.PositionToCell(player.Position),
            player.FacingLeft, onCommitted, CurrentCell);
    }
}
