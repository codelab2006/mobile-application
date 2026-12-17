using Godot;

namespace GameApplication;

public sealed class PlayerItemUse(Player player, PlayerVisual visual, ItemLight light, int cellSize)
{
    private readonly ItemUsePlayback _playback = new(() => player.CanUseItem);
    private Item? _equipped;

    public bool IsPlaying => _playback.Current != null;

    public void StopRepeating() => _playback.StopRepeating();

    public void Equip(Item? item)
    {
        // 显示和光源校验都通过后才能取消旧动作。
        item?.ValidateDisplay();
        light.SetLightSource(item as ILightSource, cellSize: cellSize);
        _playback.Cancel();
        _equipped = item;
        visual.Equip(item, _playback);
    }

    public bool TryUse(Vector2 target, ItemActionSlot slot, PlayerActionRules? clickRules = null)
    {
        var action = _equipped?.GetAction(slot);
        return action != null && Request(action, target, held: false, clickRules);
    }

    public void Hold(Vector2 target, ItemActionSlot slot, bool clicked)
    {
        if (_equipped?.GetAction(slot) is not { RepeatWhileHeld: true } action)
            return;

        // 点击已经尝试过启动动作，失败时不以当前鼠标位置再试一次。
        if (clicked && _playback.Current != action)
            return;
        Request(action, target, held: true);
    }

    private bool Request(ItemUseAction action, Vector2 target, bool held, PlayerActionRules? clickRules = null)
    {
        bool committed = true;
        try
        {
            var context = Context(target);
            committed = clickRules == null
                ? _playback.RequestUse(action, context, held)
                : _playback.RequestClick(action, new ItemUseRequest(context, () => clickRules.CanUseItem, clickRules.TryPlace));
            return committed;
        }
        finally
        {
            // 放置通知可能在提交动作后抛出异常。
            if (committed)
                visual.RefreshPose();
        }
    }

    public bool Advance(float delta) => _playback.Advance(delta);

    private ItemUseContext Context(Vector2 target) =>
        new(player, target, World.PositionToCell(target, cellSize));
}
