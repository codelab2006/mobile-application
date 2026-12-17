using System;
using System.Numerics;
using Godot;

namespace GameApplication;

public static class GameInput
{
    public static readonly StringName MoveLeft = "move_left";
    public static readonly StringName MoveRight = "move_right";
    public static readonly StringName Rise = "rise";
    public static readonly StringName Jump = "jump";
    public static readonly StringName UsePrimary = "use_primary";
    public static readonly StringName UseSecondary = "use_secondary";
    public static readonly StringName ToggleInventory = "toggle_inventory";
    public static readonly StringName PreviousSlot = "previous_slot";
    public static readonly StringName NextSlot = "next_slot";
    public static readonly StringName ZoomIn = "zoom_in";
    public static readonly StringName ZoomOut = "zoom_out";
    public static readonly StringName ToggleMap = "toggle_map";
    public static readonly StringName CloseMap = "close_map";
    public static readonly StringName MapZoomIn = "map_zoom_in";
    public static readonly StringName MapZoomOut = "map_zoom_out";

    private static readonly StringName[] Slots =
    [
        "select_slot_1", "select_slot_2", "select_slot_3", "select_slot_4", "select_slot_5",
        "select_slot_6", "select_slot_7", "select_slot_8", "select_slot_9", "select_slot_10"
    ];

    private static readonly StringName[] Gameplay =
    [
        ToggleMap, MoveLeft, MoveRight, Rise, Jump, UsePrimary, UseSecondary,
        ToggleInventory, PreviousSlot, NextSlot, ZoomIn, ZoomOut, .. Slots
    ];

    private static readonly StringName[] Map = [ToggleMap, CloseMap, MapZoomIn, MapZoomOut];

    public static bool IsActive(Node node) => GodotObject.IsInstanceValid(node) && node.IsInsideTree() &&
        !node.IsQueuedForDeletion() && node.CanProcess();

    public static bool CancelsInput(int notification) =>
        notification == Node.NotificationPaused || notification == Node.NotificationApplicationFocusOut ||
        notification == Node.NotificationExitTree;

    public static int SlotCount => Slots.Length;

    public static int SlotIndex(StringName action) => Array.IndexOf(Slots, action);

    public static bool IsSlotPressed(InputEvent input, int column, InputScope scope = default) =>
        IsPressed(input, Slots[column], scope: scope);

    public static bool IsPressed(InputEvent input, StringName action, bool mapOpen = false, InputScope scope = default)
    {
        // 合成事件可能只有逻辑键码。只补齐缺失的物理键码，保留真实键盘布局和原事件。
        if (input is InputEventKey { PhysicalKeycode: Key.None, Keycode: not Key.None } key)
        {
            using var mapped = (InputEventKey)key.Duplicate();
            mapped.PhysicalKeycode = key.Keycode;
            return Matches(mapped, action, mapOpen, scope);
        }
        return Matches(input, action, mapOpen, scope);
    }

    // 不同节点可能同时匹配同一键。仅比较当前界面中的动作，同级保持原处理顺序。
    private static bool Matches(InputEvent input, StringName action, bool mapOpen, InputScope scope)
    {
        if (input is not (InputEventKey or InputEventMouseButton) || !input.IsActionPressed(action) ||
            (!mapOpen && !scope.Allows(action, input is InputEventKey)))
            return false;
        if (input.IsAction(action, exactMatch: true))
            return true;

        int? priority = null;
        foreach (var candidate in mapOpen ? Map : Gameplay)
        {
            if (candidate == action || !input.IsActionPressed(candidate) ||
                (!mapOpen && !scope.Allows(candidate, input is InputEventKey)))
                continue;
            if (input.IsAction(candidate, exactMatch: true))
                return false;

            priority ??= ModifierCount(input, action);
            if (ModifierCount(input, candidate) > priority.Value)
                return false;
        }
        return true;
    }

    private static int ModifierCount(InputEvent input, StringName action)
    {
        int best = 0;
        var pressed = ((InputEventWithModifiers)input).GetModifiersMask();
        var bindings = InputMap.ActionGetEvents(action);
        foreach (var binding in bindings)
        {
            if (binding is not InputEventWithModifiers modifiers ||
                (binding.Device >= 0 && binding.Device != input.Device) || !binding.IsMatch(input, false))
                continue;
            var required = modifiers.GetModifiersMask();
            if ((required & pressed) == required)
                best = Math.Max(best, BitOperations.PopCount((ulong)required));
        }
        return best;
    }
}
