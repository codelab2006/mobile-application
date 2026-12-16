using Godot;

namespace GameApplication;

public sealed class PlayerItemUse(Player player, PlayerVisual visual, ItemLight light, int cellSize)
{
    private readonly ItemUsePlayback _playback = new();
    private Item? _equipped;

    public void Equip(Item? item)
    {
        // 光色校验失败时保留原装备和正在播放的动作。
        light.SetLightSource(item as ILightSource);
        _playback.Cancel();
        _equipped = item;
        visual.Equip(item, _playback);
    }

    public bool TryUse(Vector2 target, ItemActionSlot slot)
    {
        var action = _equipped?.GetAction(slot);
        if (action == null || !_playback.RequestUse(action, Context(target), held: false))
            return false;

        visual.RefreshPose();
        return true;
    }

    public void Hold(Vector2 target, ItemActionSlot slot, bool clicked)
    {
        if (_equipped?.GetAction(slot) is not { RepeatWhileHeld: true } action)
            return;

        // 点击已经尝试过启动动作，失败时不以当前鼠标位置再试一次。
        if (clicked && _playback.Current != action)
            return;
        if (_playback.RequestUse(action, Context(target), held: true))
            visual.RefreshPose();
    }

    public bool Advance(float delta) => _playback.Advance(delta);

    private ItemUseContext Context(Vector2 target) =>
        new(player, target, (Vector2I)(target / cellSize).Floor());
}
