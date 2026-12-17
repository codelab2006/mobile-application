#if TOOLS
using System;
using System.Threading.Tasks;
using Godot;

namespace GameApplication.Tests;

public partial class CoreRules
{
    private void MoveMouse(Vector2 position)
    {
        using var motion = new InputEventMouseMotion { Position = position };
        _viewport.PushInput(motion, true);
    }

    private void Mouse(MouseButton button, Vector2 position, float factor = 1, bool ctrl = false, bool shift = false)
    {
        using var input = new InputEventMouseButton
        {
            ButtonIndex = button, Position = position, Factor = factor, CtrlPressed = ctrl, ShiftPressed = shift, Pressed = true
        };
        _viewport.PushInput(input, true);
        input.Pressed = false;
        _viewport.PushInput(input, true);
    }

    private sealed class TargetProbe(Item source, ItemUseAction action)
        : Item(source.Frames, source.Idle, source.Run)
    {
        public override ItemUseAction UseAction { get; } = action;
    }

    private sealed partial class PauseReaction : Node
    {
        public Action? OnPause { get; set; }
        public Action? OnResume { get; set; }

        public override void _Notification(int what)
        {
            if (what == NotificationPaused)
                OnPause?.Invoke();
            if (what == NotificationUnpaused)
                OnResume?.Invoke();
        }
    }

    private static void TestPauseReentry(Game game, WorldMap map)
    {
        var reaction = new PauseReaction();
        game.AddChild(reaction);
        try
        {
            reaction.OnPause = map.Hide;
            map.Show();
            Check(!map.Visible && !game.Pause.IsPaused, "Hide during pause releases the new request");
            reaction.OnPause = null;
            map.Show();
            reaction.OnResume = map.Show;
            map.Hide();
            Check(map.Visible && game.Pause.IsPaused, "Reopen during resume obtains a new request");
            reaction.OnResume = null;
            map.Hide();
            Check(!game.Pause.IsPaused, "Reopened map releases its only request");
        }
        finally
        {
            reaction.Free();
        }
    }

    private async Task TestPause(Game game)
    {
        var map = game.GetNode<WorldMap>("MapLayer/WorldMap");
        TestPauseReentry(game, map);
        map.Show();
        Check(GetTree().Paused, "External show pauses gameplay");
        var layer = game.GetNode<CanvasLayer>("MapLayer");
        layer.Hide();
        Check(!GetTree().Paused, "Hidden map layer releases pause");
        layer.Show();
        Check(GetTree().Paused, "Restored map layer requests pause");
        map.Hide();
        Check(!GetTree().Paused, "External hide releases map pause");
        layer.Hide();
        Press(Key.M);
        layer.Show();
        Check(!map.Visible && !GetTree().Paused, "Hidden layer ignores map shortcut");
        Press(Key.M);
        Press(Key.Escape);
        layer.Hide();
        await Tick(2);
        layer.Show();
        Check(!map.Visible && !GetTree().Paused, "Layer restoration preserves requested close");
        using (game.Pause.Request())
        {
            map.Show();
            map.Hide();
            Check(GetTree().Paused, "External hide preserves other pause owners");
        }
        Press(Key.M);
        Press(Key.Escape);
        map.Hide();
        map.Show();
        await Tick(2);
        Check(map.Visible && GetTree().Paused, "External reopen cancels pending close");
        map.Hide();
        Press(Key.M);
        Check(map.Visible && GetTree().Paused, "Map requests pause");
        using (game.Pause.Request())
        {
            Press(Key.Escape);
            await Tick(2);
            Check(!map.Visible && GetTree().Paused, "Closing map preserves another pause");
            Press(Key.M);
            Check(!map.Visible, "Paused gameplay cannot open the map");
        }
        Check(!GetTree().Paused, "Final request resumes gameplay");

        Press(Key.M);
        var other = game.Pause.Request();
        other.Dispose();
        other.Dispose();
        Check(GetTree().Paused, "Repeated release preserves map pause");
        var parent = map.GetParent();
        parent.RemoveChild(map);
        Check(!GetTree().Paused, "Detached map releases pause");
        parent.AddChild(map);
        Check(map.Visible && GetTree().Paused, "Reattached open map reacquires pause");
        Press(Key.Escape);
        await Tick(2);
        Check(!map.Visible && !GetTree().Paused, "Reattached map closes normally");
        parent.RemoveChild(map);
        parent.AddChild(map);
        Check(!GetTree().Paused, "Reattached closed map stays closed");
        Press(Key.M);
        using var previous = game.Pause.Request();
        _viewport.RemoveChild(game);
        Check(!GetTree().Paused, "Game exit releases map and external pauses");
        _viewport.AddChild(game);
        previous.Dispose();
        Check(map.Visible && GetTree().Paused, "Old request cannot release reattached map pause");
        Press(Key.Escape);
        await Tick(2);
        Check(!map.Visible && !GetTree().Paused, "Reattached game resumes after closing map");
        _viewport.RemoveChild(game);
        _viewport.AddChild(game);
        Check(!map.Visible && !GetTree().Paused, "Closed map stays closed after game reattachment");
        SendKey(_viewport, Key.Space, true);
        SendKey(_viewport, Key.Space, false);
        await Tick(1);
        Check(game.GetNode<Player>("Player").Velocity.Y == -350, "Jump immediately after game reattachment");
        GetTree().Paused = true;
        game.Pause.Request().Dispose();
        Check(GetTree().Paused, "Preserve pre-existing pause");
        GetTree().Paused = false;
    }

    private async Task TestGameplayDeletion(Game game)
    {
        var player = game.GetNode<Player>("Player");
        var inventory = game.GetNode<Inventory>("InventoryLayer/Inventory");
        var layer = game.GetNode<PlacementLayer>("Placements");
        var placement = layer.Placement;
        var lights = game.GetNode<WorldLighting>("Background").PlacedLights;
        Press(Key.Key5);
        await Tick(80);
        var settings = WorldSettings.Default;
        var cell = new Vector2I(settings.Columns / 2 - 3, settings.HorizonRow - 1);
        int count = layer.GetChildCount();
        int events = 0;
        placement.Placed += _ => events++;
        bool QueueDeletion()
        {
            layer.QueueFree();
            return true;
        }
        Check(!player.TryPlace((Torch)inventory.Equipped!, cell, canCommit: QueueDeletion) &&
            layer.IsQueuedForDeletion() && layer.GetChildCount() == count && events == 0 &&
            placement.GetAt(cell) == null && placement.GetAt(cell + Vector2I.Up) == null,
            "Queued deletion during final placement check rolls back the prepared view");
        await Tick(2);
        Check(lights.GetChildCount() == 1, "Deleted layer leaves no placed lights");

        player.QueueFree();
        await Tick(2);
        Press(Key.Key1);
        Press(Key.P);
        await Tick(2);
        Check(!IsInstanceValid(player) && inventory.Equipped is Blade, "Inventory survives player deletion");
        var map = game.GetNode<WorldMap>("MapLayer/WorldMap");
        Press(Key.M);
        Check(map.Visible && GetTree().Paused, "Map opens without a player");
        await Tick(2);
        map.QueueFree();
        await Tick(2);
        Check(!GetTree().Paused, "Removing an open map releases pause");
    }

    private async Task TestFacing(Game game, Inventory inventory)
    {
        var player = game.GetNode<Player>("Player");
        var visual = player.GetNode<PlayerVisual>("Visual");
        var layer = game.GetNode<PlacementLayer>("Placements");
        var left = new Vector2(744, 515);
        var right = new Vector2(1100, 450);
        await Tick(12);
        Mouse(MouseButton.Right, left);
        Mouse(MouseButton.Right, right);
        await Tick(1);
        Check(!player.FacingLeft && !visual.FlipH && layer.GetChildCount() == 2, "Last click faces right without a second placement");
        Mouse(MouseButton.Left, left);
        await Tick(1);
        Check(player.FacingLeft && visual.FlipH, "Blocked swing can turn during placement");
        await Tick(12);
        Mouse(MouseButton.Right, right);
        await Tick(1);
        Check(!visual.FlipH && layer.GetChildCount() == 2, "Out-of-range placement still turns");
        Press(Key.Key0);
        Mouse(MouseButton.Left, left);
        await Tick(1);
        Check(inventory.Equipped == null && visual.FlipH, "Empty hand can turn");
        using var hold = new InputEventMouseButton { ButtonIndex = MouseButton.Right, Position = left, Pressed = true };
        _viewport.PushInput(hold, true);
        await Tick(1);
        MoveMouse(right);
        await Tick(1);
        Check(!visual.FlipH, "Empty hand follows held right button");
        MoveMouse(new Vector2(40, 40));
        await Tick(1);
        Check(!visual.FlipH, "Held pointer over inventory does not turn");
        MoveMouse(left);
        await Tick(1);
        Check(visual.FlipH, "Held pointer turns again after leaving inventory");
        hold.Pressed = false;
        _viewport.PushInput(hold, true);
        MoveMouse(right);
        await Tick(1);
        Check(visual.FlipH, "Pointer movement after release does not turn");
        Press(Key.F7);
        Mouse(MouseButton.Right, right);
        await Tick(1);
        Check(!visual.FlipH, "Edit click turns");
        Press(Key.F7);
        SendKey(_viewport, Key.D, true);
        Mouse(MouseButton.Right, left);
        await Tick(3);
        SendKey(_viewport, Key.D, false);
        Check(!visual.FlipH && player.Velocity.X > 0, "Movement overrides opposite click on start");
        Mouse(MouseButton.Left, left);
        await Tick(1);
        Check(!visual.FlipH && player.Velocity.X > 0, "Coasting blocks click turn");
        await Tick(20);
        Mouse(MouseButton.Left, left);
        Press(Key.F7);
        await Tick(1);
        Check(visual.FlipH, "Stationary click before F7 is preserved");
        Press(Key.F7);
        SendKey(_viewport, Key.Space, true);
        Mouse(MouseButton.Right, right);
        await Tick(1);
        SendKey(_viewport, Key.Space, false);
        Check(!visual.FlipH && player.Velocity.Y < 0, "Vertical jump allows click turn");
        SendKey(_viewport, Key.W, true);
        Click(true);
        await Tick(1);
        MoveMouse(left);
        await Tick(1);
        Click(false);
        SendKey(_viewport, Key.W, false);
        Check(visual.FlipH && player.Velocity.X == 0 && player.Velocity.Y < 0, "Vertical flight allows click turn");
        await Tick(42);
        Mouse(MouseButton.Right, right);
        await Tick(1);
        Check(!visual.FlipH && player.Velocity.X == 0 && player.Velocity.Y > 0, "Vertical fall allows click turn");
        await Tick(40);
        Mouse(MouseButton.Left, left);
        await Tick(1);
        Mouse(MouseButton.Left, new Vector2(320, 40));
        await Tick(1);
        Check(visual.FlipH, "Inventory click does not turn");

        // 在玩家右侧搭一堵两格高的墙，顶部无法站立放置，两侧均可挂。
        Press(Key.Key5);
        SendKey(_viewport, Key.D, true);
        await Tick(2);
        SendKey(_viewport, Key.D, false);
        Check(!player.FacingLeft && player.Velocity.X > 0, "Facing right before reversal");
        var wall = (player.Position / 16).Floor() + new Vector2(3, -1);
        var pointer = player.GetCanvasTransform() * (wall * 16 + Vector2.One * 8);
        Press(Key.F7);
        for (int i = 0; i < 3; i++)
        {
            Mouse(MouseButton.Left, pointer);
            Mouse(MouseButton.Left, pointer + Vector2.Up * 16);
        }
        Press(Key.F7);
        SendKey(_viewport, Key.A, true);
        int count = layer.GetChildCount();
        Mouse(MouseButton.Right, pointer);
        await Tick(1);
        SendKey(_viewport, Key.A, false);
        Check(player.FacingLeft && visual.FlipH && layer.GetChildCount() == count + 1 &&
            layer.GetChild<PlacedTorch>(count).Position.X == (wall.X - 1) * 16,
            "Placement uses right-facing click before movement reverses facing");
    }

    private static void SendKey(Viewport viewport, Key key, bool pressed)
    {
        using var input = new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = pressed };
        viewport.PushInput(input, true);
    }

    private async Task TestViewportMovement(Game game)
    {
        var player = game.GetNode<Player>("Player");
        await Tick(60);
        Check(player.IsOnFloor(), "Land before viewport movement");
        using var logical = new InputEventKey { Keycode = Key.Space, Pressed = true };
        _viewport.PushInput(logical, true);
        logical.Pressed = false;
        _viewport.PushInput(logical, true);
        await Tick(1);
        Check(player.Velocity.Y == -350 && logical.PhysicalKeycode == Key.None,
            "Logical-only key taps jump without modifying the original event");
        await Tick(80);
        Check(player.IsOnFloor(), "Logical-only release stops jumping");
        using var layout = new InputEventKey { Keycode = Key.D, PhysicalKeycode = Key.A, Pressed = true };
        Check(GameInput.IsPressed(layout, GameInput.MoveLeft) && !GameInput.IsPressed(layout, GameInput.MoveRight),
            "Physical movement binding respects keyboard layout");
        SendKey(_viewport, Key.D, true);
        await Tick(1);
        Check(player.Velocity.X == 50, "Viewport moves right");
        SendKey(_viewport, Key.D, false);
        await Tick(20);
        Check(player.Velocity.X == 0, "Key release stops movement");
        SendKey(_viewport, Key.A, true);
        await Tick(1);
        Check(player.Velocity.X < 0, "Viewport moves left");
        player.Notification((int)NotificationApplicationFocusOut);
        await Tick(20);
        Check(player.Velocity.X == 0, "Focus loss clears local movement");
        foreach (var key in new[] { Key.Space, Key.W })
        {
            SendKey(_viewport, key, true);
            SendKey(_viewport, key, false);
            await Tick(1);
            Check(player.Velocity.Y == -350, $"Quick {key} tap jumps without held acceleration");
            SendKey(_viewport, key, true);
            SendKey(_viewport, key, false);
            await Tick(80);
            Check(player.IsOnFloor() && player.Velocity.Y == 0, $"Airborne {key} tap expires before landing");
        }
        SendKey(_viewport, Key.Space, true);
        SendKey(_viewport, Key.Space, false);
        player.Notification((int)NotificationApplicationFocusOut);
        await Tick(1);
        Check(player.Velocity.Y == 0, "Focus loss discards pending jump");
        SendKey(_viewport, Key.Space, true);
        await Tick(80);
        SendKey(_viewport, Key.Space, false);
        Check(player.Velocity.Y < 0, "Holding jump launches again after landing");
        await Tick(80);
        SendKey(_viewport, Key.Space, true);
        await Tick(1);
        SendKey(_viewport, Key.Space, false);
        Check(player.Velocity.Y == -350, "Viewport jump");
        SendKey(_viewport, Key.W, true);
        await Tick(1);
        Check(player.Velocity.Y == -355, "Viewport rise");
        SendKey(_viewport, Key.W, false);
        await Tick(1);
        Check(player.Velocity.Y == -345, "Release rise restores gravity");
        await Tick(80);
        SendKey(_viewport, Key.D, true);
        SendKey(_viewport, Key.W, true);
        SendKey(_viewport, Key.W, false);
        Press(Key.M);
        Press(Key.Escape);
        await Tick(4);
        Check(!GetTree().Paused && player.Velocity == Vector2.Zero, "Map clears local movement");
    }

    private sealed class DualActionItem(Item source) : Item(source.Frames, source.Idle)
    {
        public override ItemUseAction UseAction { get; } = new(default, true, 60, [-25, -25]);
        public override ItemUseAction SecondaryAction { get; } = new(default, true, 60, [-70, -70]);
    }

    private async Task TestInventoryReattach(Inventory inventory)
    {
        var parent = inventory.GetParent();
        var original = inventory.Equipped;
        var slot = new Vector2(40, 40);
        var target = new Vector2(900, 450);
        Press(Key.Key2);
        Mouse(MouseButton.WheelDown, target, 0.75f);
        Mouse(MouseButton.Left, slot);
        parent.RemoveChild(inventory);
        await Tick(1);
        Check(inventory.Equipped == original && !inventory.IsDragging, "Detach discards pending inventory input");
        parent.AddChild(inventory);
        Mouse(MouseButton.WheelDown, target, 0.25f);
        await Tick(1);
        Check(inventory.Equipped == original, "Detach clears fractional scroll");
        Mouse(MouseButton.Left, slot);
        await Tick(1);
        Check(inventory.IsDragging, "Pick up item before reattachment");
        parent.RemoveChild(inventory);
        MoveMouse(target);
        parent.AddChild(inventory);
        var icon = inventory.GetNode<Sprite2D>("DraggedItem");
        Check(inventory.IsDragging && icon.Position == inventory.GetLocalMousePosition(),
            "Reattach preserves dragged item and refreshes its position");
        icon.Position = Vector2.Zero;
        _viewport.EmitSignal(Viewport.SignalName.SizeChanged);
        Check(icon.Position == inventory.GetLocalMousePosition(), "Reattach restores viewport listener");
        Mouse(MouseButton.Left, slot);
        await Tick(1);
        Check(inventory.Equipped == original && !inventory.IsDragging, "Restore original item");
        inventory.Notification((int)NotificationApplicationFocusOut);
    }

    private async Task TestHeldSources(Game game)
    {
        var equipment = game.GetNode<PlayerEquipment>("Player/Visual/Composite/Parts/Equipment");
        using var binding = new InputEventKey { Keycode = Key.Q };
        InputMap.ActionAddEvent("use_primary", binding);
        try
        {
            Press(Key.Key1);
            MoveMouse(new Vector2(900, 450));
            Click(true);
            await Tick(4);
            Press(Key.Q);
            await Tick(20);
            Check(equipment.RotationDegrees < -100, "Key release preserves mouse hold");
            var target = new Vector2(900, 450);
            Mouse(MouseButton.WheelDown, target);
            Press(Key.Q);
            Mouse(MouseButton.WheelUp, target);
            await Tick(20);
            Check(equipment.RotationDegrees < -100, "Transient equipment preview preserves existing mouse hold");
            SendKey(_viewport, Key.Q, true);
            Click(false);
            await Tick(20);
            Check(equipment.RotationDegrees < -100, "Mouse release preserves keyboard hold");
            SendKey(_viewport, Key.Q, false);
            await Tick(20);
            Check(equipment.RotationDegrees == 0, "Last release stops repeat");
        }
        finally
        {
            InputMap.ActionEraseEvent("use_primary", binding);
        }
    }

    private async Task TestEquipmentRevision(Game game, Inventory inventory)
    {
        var player = game.GetNode<Player>("Player");
        var original = inventory.Equipped!;
        MoveMouse(new Vector2(900, 450));
        Click(true);
        await Tick(2);
        Check(player.IsUsingItem, "Start hold before actual swap");
        long before = inventory.EquipmentRevision;
        player.Equip(null);
        player.Equip(original);
        await Tick(2);
        Check(!player.IsUsingItem && inventory.EquipmentRevision == before + 2,
            "Restoring the same instance does not restore its old hold");
        Click(false);

        int starts = 0;
        var action = new ItemUseAction(default, true, 60, [-10], tryBegin: context =>
        {
            starts++;
            var item = inventory.Equipped;
            context.User.Equip(null);
            context.User.Equip(item);
            return true;
        });
        player.Equip(new TargetProbe(original, action));
        Mouse(MouseButton.Left, new Vector2(900, 450));
        Click(true);
        await Tick(4);
        Check(starts == 1 && !player.IsUsingItem, "Callback swap invalidates queued clicks and repeats");
        Click(false);
        player.Equip(original);
    }

    private async Task TestDiscardedPreview(Game game, Inventory inventory)
    {
        var player = game.GetNode<Player>("Player");
        var original = inventory.Equipped!;
        var target = new Vector2(900, 450);
        Mouse(MouseButton.WheelDown, target);
        var other = inventory.PreviewInput().Equipped!;
        Mouse(MouseButton.WheelUp, target);
        Check(other != null && other != original, "Preview a different tool");

        var swap = new ItemUseAction(default, false, 60, [-10], tryBegin: context =>
        {
            context.User.Equip(other);
            return false;
        });
        player.Equip(new TargetProbe(original, swap));
        try
        {
            Mouse(MouseButton.Left, target);
            Mouse(MouseButton.WheelDown, target);
            Click(true);
            Mouse(MouseButton.WheelUp, target);
            Check(inventory.PreviewInput().Equipped == inventory.Equipped, "Discard temporary tool preview");
            await Tick(1);
            Check(inventory.Equipped == other && !player.IsUsingItem, "Callback cannot revive a discarded click");
            await Tick(2);
            Check(!player.IsUsingItem, "Callback cannot revive a discarded hold");
        }
        finally
        {
            Click(false);
            player.Equip(original);
        }
    }

    private async Task TestActionLimits(Game game, Inventory inventory)
    {
        var player = game.GetNode<Player>("Player");
        var map = game.GetNode<WorldMap>("MapLayer/WorldMap");
        var layer = game.GetNode<PlacementLayer>("Placements");
        var cell = new Vector2I(2103, 599);
        var target = (Vector2)cell * WorldSettings.Default.CellSize;
        Press(Key.Key5);
        await Tick(1);
        var torch = (Torch)inventory.Equipped!;
        void Blocked(string reason)
        {
            player.HoldItem(target, ItemActionSlot.Primary, false);
            Check(!player.IsUsingItem && !player.TryUseItem(target, ItemActionSlot.Secondary) &&
                !player.TryPlace(torch, cell) && layer.Placement.GetAt(cell) == null, reason);
        }

        map.Show();
        Blocked("Map blocks public action APIs");
        map.Hide();
        using (game.Pause.Request())
            Blocked("External pause blocks public action APIs");
        Press(Key.Quoteleft);
        var slot = new Vector2(40, 40);
        Mouse(MouseButton.Left, slot);
        await Tick(1);
        Check(inventory.IsDragging && inventory.Equipped == torch, "Dragging a different item");
        Blocked("Dragging blocks public action APIs");
        Mouse(MouseButton.Left, slot);
        await Tick(1);
        Press(Key.Quoteleft);

        using var atlas = new GradientTexture2D { Width = 128, Height = 128 };
        var unknown = new Torch(atlas, torch.Idle.Hand, new TorchDefinition(3, Torch.YellowLight));
        player.Equip(unknown);
        Check(!player.TryUseItem(target, ItemActionSlot.Secondary) && layer.GetChildCount() == 0 &&
            layer.Placement.GetAt(cell) == null && !player.IsUsingItem, "Unregistered row has no side effects");
        player.Equip(torch);
        await TestPlacementCommitGuards(game, torch, cell);
        var input = game.GetNode<WorldInput>("WorldInput");
        bool nestedBlocked = false;
        void FollowUp(PlacedObject placed)
        {
            layer.Placement.Placed -= FollowUp;
            bool extra = player.TryPlace(torch, cell + Vector2I.Right);
            nestedBlocked = input.IsEditing && !player.CanUseItem && !extra;
        }
        layer.Placement.Placed += FollowUp;
        Mouse(MouseButton.Right, new Vector2(856, 515));
        Press(Key.F7);
        Blocked("Edit mode blocks direct use before queued input");
        await Tick(1);
        Check(nestedBlocked && layer.GetChildCount() == 1, "Queued click cannot lend its mode to another use");
        Check(layer.Placement.GetAt(cell)?.Item == torch, "Pre-F7 click retains its original mode");
        await Tick(11);
        map.Show();
        player.Terrain.Remove(cell);
        Check(layer.Placement.GetAt(cell) != null, "Paused terrain editor cannot remove placements");
        map.Hide();
        player.Terrain.Remove(cell);
        Blocked("Edit mode blocks direct use after queued input");
        Press(Key.F7);
        Press(Key.Key1);
        await Tick(1);
    }

    private async Task TestPauseDuringCompletion(Game game, Inventory inventory)
    {
        var player = game.GetNode<Player>("Player");
        var original = inventory.Equipped!;
        var map = game.GetNode<WorldMap>("MapLayer/WorldMap");
        int starts = 0;
        Vector2 pausedAt = default;
        Vector2 velocity = default;
        var effect = new ItemUseEffect(_ => { starts++; return true; }, _ =>
        {
            map.Show();
            pausedAt = player.Position;
            velocity = player.Velocity;
        });
        player.Equip(new TargetProbe(original, new ItemUseAction(effect, default, true, 60, [-30, -30])));
        MoveMouse(new Vector2(900, 450));
        Click(true);
        await Tick(1);
        SendKey(_viewport, Key.D, true);
        await Tick(2);
        SendKey(_viewport, Key.D, false);
        Check(player.Position == pausedAt && player.Velocity == velocity, "No movement after completion pauses game");
        Check(map.Visible && GetTree().Paused && starts == 1 && !player.IsUsingItem,
            "Opening map on completion invalidates repeat before next start");
        Click(false);
        map.Hide();
        await Tick(3);
        Check(starts == 1 && !player.IsUsingItem, "Resume requires a fresh press");

        var equipment = player.GetNode<PlayerEquipment>("Visual/Composite/Parts/Equipment");
        int index = player.GetIndex();
        var position = player.Position;
        velocity = player.Velocity;
        int uses = 0;
        player.Equip(new TargetProbe(original, new ItemUseAction(default, true, 60, [-45, -45],
            _ => { if (uses == 1) game.RemoveChild(player); },
            tryBegin: _ => { uses++; return true; })));
        Click(true);
        await Tick(1);
        Check(player.IsUsingItem, "Start held action before detachment");
        SendKey(_viewport, Key.D, true);
        await Tick(1);
        SendKey(_viewport, Key.D, false);
        Check(!player.IsInsideTree() && player.Position == position && player.Velocity == velocity,
            "No movement after completion detaches player");
        Click(true);
        game.AddChild(player);
        game.MoveChild(player, index);
        await Tick(4);
        Check(uses == 1 && !player.IsUsingItem, "Detachment clears old holds and rejects detached clicks");
        Click(false);
        Check(Mathf.IsZeroApprox(equipment.RotationDegrees) && player.Position == position,
            "Reattached player has idle pose and no stale motion");
        Mouse(MouseButton.Left, new Vector2(900, 450));
        await Tick(3);
        Check(uses == 2 && !player.IsUsingItem, "Fresh click works after reattachment");
        player.Equip(original);
    }

    private async Task TestDualActions(Game game, Inventory inventory)
    {
        var player = game.GetNode<Player>("Player");
        var equipment = player.GetNode<PlayerEquipment>("Visual/Composite/Parts/Equipment");
        var original = inventory.Equipped!;
        player.Equip(new DualActionItem(original));
        var target = new Vector2(900, 450);
        using var secondary = new InputEventMouseButton { ButtonIndex = MouseButton.Right, Position = target, Pressed = true };
        Click(true);
        await Tick(1);
        Mouse(MouseButton.Right, target);
        await Tick(5);
        Check(Mathf.IsEqualApprox(equipment.RotationDegrees, -25), "Secondary tap preserves primary");
        _viewport.PushInput(secondary, true);
        await Tick(4);
        Check(Mathf.IsEqualApprox(equipment.RotationDegrees, -25), "Active repeat wins while both held");
        Click(false);
        await Tick(5);
        Check(Mathf.IsEqualApprox(equipment.RotationDegrees, -70), "Remaining secondary resumes");
        Mouse(MouseButton.Left, target);
        await Tick(4);
        Check(Mathf.IsEqualApprox(equipment.RotationDegrees, -70), "Primary tap preserves secondary");
        secondary.Pressed = false;
        _viewport.PushInput(secondary, true);
        await Tick(3);
        Check(equipment.RotationDegrees == 0, "Both released");

        var failure = new InvalidOperationException("Completion failure");
        player.Equip(new TargetProbe(original, new ItemUseAction(default, false, 60, [-45], _ => throw failure)));
        Check(player.TryUseItem(player.Position, ItemActionSlot.Primary), "Start failing action");
        try
        {
            player._PhysicsProcess(1.0 / 60);
            Check(false, "Completion exception must propagate");
        }
        catch (InvalidOperationException error) when (error == failure)
        {
            Check(equipment.RotationDegrees == 0, "Completion exception restores idle pose");
        }
        player.Equip(original);
    }

    private async Task TestUnavailableBindings(Game game, Inventory inventory)
    {
        var player = game.GetNode<Player>("Player");
        var layer = game.GetNode<CanvasLayer>("MapLayer");
        var position = player.Position;
        using var binding = new InputEventKey { PhysicalKeycode = Key.D, CtrlPressed = true };
        using var down = new InputEventKey
        {
            Keycode = Key.D, PhysicalKeycode = Key.D, CtrlPressed = true, Pressed = true
        };
        foreach (var action in new[] { GameInput.ToggleMap, GameInput.ToggleInventory, GameInput.UsePrimary, GameInput.UseSecondary })
        {
            InputMap.ActionAddEvent(action, binding);
            try
            {
                if (action == GameInput.ToggleMap)
                    layer.Hide();
                else if (action == GameInput.ToggleInventory)
                    inventory.Hide();
                else
                {
                    MoveMouse(new Vector2(40, 40));
                    Check(_viewport.GuiGetHoveredControl() == inventory, "Pointer over inventory");
                }
                _viewport.PushInput(down, true);
                await Tick(1);
                Check(player.Velocity.X > 0 && !GetTree().Paused, "Unavailable shortcut falls back to movement");
            }
            finally
            {
                SendKey(_viewport, Key.D, false);
                InputMap.ActionEraseEvent(action, binding);
                layer.Show();
                inventory.Show();
                MoveMouse(new Vector2(900, 450));
                player.Position = position;
                player.Velocity = Vector2.Zero;
            }
        }
        await Tick(2);
    }

    private async Task TestModifiers(Game game, Inventory inventory)
    {
        await TestUnavailableBindings(game, inventory);
        var player = game.GetNode<Player>("Player");
        var equipment = player.GetNode<PlayerEquipment>("Visual/Composite/Parts/Equipment");
        var original = inventory.Equipped!;
        player.Equip(new DualActionItem(original));
        var target = new Vector2(900, 450);
        MoveMouse(target);
        using var plain = new InputEventKey { Keycode = Key.Q };
        using var chord = new InputEventKey { Keycode = Key.Q, CtrlPressed = true };
        using var alternate = new InputEventKey { Keycode = Key.Q, AltPressed = true, CtrlPressed = true };
        using var mouse = new InputEventMouseButton { ButtonIndex = MouseButton.Left, CtrlPressed = true };
        using var slot = new InputEventKey { PhysicalKeycode = Key.Key1, CtrlPressed = true };
        using var move = new InputEventKey { PhysicalKeycode = Key.D, CtrlPressed = true };
        InputMap.ActionAddEvent("use_primary", plain);
        InputMap.ActionAddEvent("use_primary", alternate);
        InputMap.ActionAddEvent("use_secondary", chord);
        InputMap.ActionAddEvent("use_secondary", mouse);
        InputMap.ActionAddEvent("select_slot_2", slot);
        InputMap.ActionAddEvent("use_secondary", move);
        try
        {
            void Tap(Key key, bool ctrl = false, bool shift = false, bool alt = false)
            {
                using var down = new InputEventKey
                {
                    PhysicalKeycode = key, Keycode = key, CtrlPressed = ctrl, ShiftPressed = shift, AltPressed = alt, Pressed = true
                };
                _viewport.PushInput(down, true);
                SendKey(_viewport, key, false);
            }

            using var logicalChord = new InputEventKey { Keycode = Key.D, CtrlPressed = true, Pressed = true };
            Check(GameInput.IsPressed(logicalChord, GameInput.UseSecondary) &&
                !GameInput.IsPressed(logicalChord, GameInput.MoveRight), "Logical-only chord keeps modifier priority");
            Tap(Key.Q, ctrl: true);
            await Tick(1);
            Check(Mathf.IsEqualApprox(equipment.RotationDegrees, -70), "Ctrl+Q wins over Q");
            await Tick(3);
            Check(equipment.RotationDegrees == 0, "Modifier released before key");
            Tap(Key.Q, ctrl: true, shift: true);
            await Tick(1);
            Check(Mathf.IsEqualApprox(equipment.RotationDegrees, -70), "Ctrl+Shift+Q prefers Ctrl+Q over Q");
            await Tick(3);
            Tap(Key.Q, ctrl: true, shift: true, alt: true);
            await Tick(1);
            Check(Mathf.IsEqualApprox(equipment.RotationDegrees, -25), "Ctrl+Alt+Q wins over Ctrl+Q with extra Shift");
            await Tick(3);
            Mouse(MouseButton.Left, target, ctrl: true, shift: true);
            await Tick(1);
            Check(Mathf.IsEqualApprox(equipment.RotationDegrees, -70), "Extra modifier preserves Ctrl+click");
            await Tick(3);
            Tap(Key.Q, shift: true);
            await Tick(1);
            Check(Mathf.IsEqualApprox(equipment.RotationDegrees, -25), "Unbound modifier falls back to Q");
            await Tick(3);
            Mouse(MouseButton.Left, target, ctrl: true);
            await Tick(1);
            Check(Mathf.IsEqualApprox(equipment.RotationDegrees, -70), "Ctrl+click wins over click");
            await Tick(3);
            using var held = new InputEventKey
            {
                PhysicalKeycode = Key.D, Keycode = Key.D, CtrlPressed = true, Pressed = true
            };
            _viewport.PushInput(held, true);
            await Tick(1);
            SendKey(_viewport, Key.D, false);
            Check(player.Velocity.X == 0 && Mathf.IsEqualApprox(equipment.RotationDegrees, -70),
                "Exact action suppresses plain movement");
            await Tick(3);
            held.ShiftPressed = true;
            _viewport.PushInput(held, true);
            await Tick(1);
            SendKey(_viewport, Key.D, false);
            Check(player.Velocity.X == 0 && Mathf.IsEqualApprox(equipment.RotationDegrees, -70),
                "Ctrl+Shift+D selects Ctrl+D without also moving");
            player.Equip(original);
            Tap(Key.Key1, ctrl: true);
            await Tick(1);
            Check(inventory.Equipped is Pickaxe, "Exact shortcut wins over earlier slot");
            Press(Key.Key1);
            await Tick(1);
        }
        finally
        {
            InputMap.ActionEraseEvent("use_primary", plain);
            InputMap.ActionEraseEvent("use_primary", alternate);
            InputMap.ActionEraseEvent("use_secondary", chord);
            InputMap.ActionEraseEvent("use_secondary", mouse);
            InputMap.ActionEraseEvent("select_slot_2", slot);
            InputMap.ActionEraseEvent("use_secondary", move);
        }
    }

    private async Task TestInput(Game game, Inventory inventory)
    {
        var player = game.GetNode<Player>("Player");
        var visual = player.GetNode<PlayerVisual>("Visual");
        var equipment = visual.GetNode<PlayerEquipment>("Composite/Parts/Equipment");
        var camera = player.GetNode<WorldCamera>("Camera2D");
        var center = _viewport.GetVisibleRect().Size / 2;
        var right = center + Vector2.Right * 100;

        MoveMouse(right);
        using var axis = new InputEventJoypadMotion { Axis = JoyAxis.RightX, AxisValue = 1 };
        InputMap.ActionAddEvent("use_primary", axis);
        try
        {
            _viewport.PushInput(axis, true);
            await Tick(1);
            Check(equipment.RotationDegrees == 0, "Ignore non-keyboard and non-mouse bindings");
        }
        finally
        {
            InputMap.ActionEraseEvent("use_primary", axis);
        }
        Press(Key.Key8);
        Mouse(MouseButton.Left, right);
        await Tick(1);
        Check(inventory.Equipped is HealthPotion && equipment.RotationDegrees < -70, "Mapped item use");
        Mouse(MouseButton.WheelUp, right);
        await Tick(1);
        Check(inventory.Equipped is Torch && equipment.RotationDegrees == 0, "Mapped slot cycling");
        Press(Key.Quoteleft);
        Check(inventory.Size.Y > 40, "Mapped inventory");
        Press(Key.Quoteleft);
        Mouse(MouseButton.WheelUp, right, 1, true);
        Check(camera.Zoom.X == 1.25f, "Mapped camera zoom");
        Mouse(MouseButton.WheelDown, right, 1, true);
        Press(Key.M);
        Press(Key.Key1);
        Check(GetTree().Paused, "Mapped map open");
        Press(Key.Escape);
        await Tick(2);
        Check(!GetTree().Paused && inventory.Equipped is Torch, "Map blocks mapped selection");
        var target = new Vector2(856, 515);
        MoveMouse(target);
        Press(Key.Key5);
        Mouse(MouseButton.Right, target);
        await Tick(1);
        var layer = game.GetNode<PlacementLayer>("Placements");
        Check(inventory.Equipped is Torch && layer.GetChildCount() == 1, "Mapped secondary targets pointer");
        Press(Key.F7);
        Mouse(MouseButton.Right, target + Vector2.Up * 16);
        Press(Key.F7);
        await Tick(1);
        Check(layer.GetChildCount() == 0, "Remove mapped placement");

        Press(Key.Key1);
        Mouse(MouseButton.WheelUp, right);
        await Tick(1);
        Check(inventory.Equipped == null, "Wrap to empty tenth slot");
        Mouse(MouseButton.WheelDown, right);
        await Tick(1);
        Check(inventory.Equipped is Blade, "Wrap back to first slot");
        Mouse(MouseButton.WheelUp, right, 0.75f);
        await Tick(1);
        Mouse(MouseButton.WheelDown, right, 0.75f);
        await Tick(1);
        Check(inventory.Equipped is Blade, "Opposite fractional scroll cancels");

        Press(Key.Key6);
        Mouse(MouseButton.WheelUp, right, 3);
        await Tick(1);
        Check(inventory.Equipped is Axe, "Three wheel steps");
        Mouse(MouseButton.WheelDown, right, 0.25f);
        await Tick(1);
        Check(inventory.Equipped is Axe, "No premature fractional step");
        Mouse(MouseButton.WheelDown, right, 0.75f);
        await Tick(1);
        Check(inventory.Equipped is Hammer, "Fraction across ticks");
        Mouse(MouseButton.WheelUp, right, 0.9f);
        await Tick(1);
        Mouse(MouseButton.WheelUp, right, 0.1f);
        await Tick(1);
        Check(inventory.Equipped is Axe, "Decimal steps reach one slot");
        Mouse(MouseButton.WheelDown, right, 0);
        await Tick(1);
        Check(inventory.Equipped is Hammer, "Direction-only wheel");
        Mouse(MouseButton.WheelUp, right, 2, true);
        await Tick(1);
        Check(camera.Zoom.X == 1.5f && inventory.Equipped is Hammer, "Ctrl zoom bypasses slots");
        Press(Key.F10);
        Check(camera.TopLevel && camera.Zoom.X == 1.5f, "Fixed camera keeps zoom");
        Press(Key.F10);
        Mouse(MouseButton.WheelDown, right, 2, true);

        // 先点击第三格，随后数字键选中第四格，滚轮回退一格，槽位点击应拿起铁斧。
        Mouse(MouseButton.Left, new Vector2(120, 40));
        Press(Key.Key4);
        Press(Key.Key1);
        Mouse(MouseButton.WheelUp, right);
        Mouse(MouseButton.Left, right);
        await Tick(1);
        Check(inventory.IsDragging && inventory.Equipped == null, "Resolve key, wheel, then slot");
        Mouse(MouseButton.Left, new Vector2(120, 40));
        await Tick(1);
        Mouse(MouseButton.Left, right);
        Press(Key.Key8);
        await Tick(1);
        Check(inventory.Equipped is HealthPotion && !inventory.IsDragging && equipment.RotationDegrees == 0,
            "Changed equipment rejects earlier click");

        Press(Key.Key1);
        Mouse(MouseButton.WheelDown, right, 4);
        Mouse(MouseButton.Left, new Vector2(320, 40));
        Mouse(MouseButton.Left, right);
        await Tick(4);
        Check(inventory.Equipped is HealthPotion && !visual.FlipH && Mathf.IsEqualApprox(equipment.RotationDegrees, -85),
            "World click uses final slot");
        Mouse(MouseButton.Left, center - Vector2.Right * 100);
        await Tick(1);
        Check(visual.FlipH && Mathf.IsEqualApprox(equipment.RotationDegrees, -85), "Turn without restarting");
        await Tick(5);
        Check(equipment.RotationDegrees == 0, "Original drink duration");

        // 用可观察的完成回调检查送达玩家的目标，保留背包中的原始道具。
        ItemUseContext? completed = null;
        var potion = inventory.Equipped!;
        player.Equip(new TargetProbe(potion, ItemUseAction.Drink(default, used => completed = used)));
        var left = center - Vector2.Right * 100;
        var first = game.GetNode<WorldInput>("WorldInput").MakeCanvasPositionLocal(left);
        Mouse(MouseButton.Left, left);
        Mouse(MouseButton.Left, right);
        await Tick(11);
        Check(completed?.Target == first && !visual.FlipH, "First target and last facing in one tick");
        player.Equip(potion);

        Mouse(MouseButton.WheelUp, right, 0.75f);
        await Tick(1);
        Press(Key.M);
        await Tick(2);
        var map = game.GetNode<WorldMap>("MapLayer/WorldMap");
        Mouse(MouseButton.WheelUp, center, 9);
        var pointer = center + new Vector2(70, 80);
        var beforeZoom = map.CellAt(pointer);
        Mouse(MouseButton.WheelUp, center, ctrl: true);
        Check(map.CellAt(pointer).DistanceTo(beforeZoom) > 1 && camera.Zoom == Vector2.One,
            "Gameplay zoom binding does not suppress map wheel fallback");
        var anchor = map.CellAt(pointer);
        Mouse(MouseButton.WheelUp, pointer, 1.5f);
        Check(map.CellAt(pointer).DistanceTo(anchor) < 0.001f &&
            map.CellAt(center).DistanceTo(anchor) > 1, "Map zoom preserves pointer anchor");
        Press(Key.F10);
        Press(Key.Key2);
        Press(Key.Escape);
        await Tick(3);
        Check(!camera.TopLevel && inventory.Equipped is HealthPotion, "Map consumes gameplay input");
        Mouse(MouseButton.WheelUp, right, 0.25f);
        await Tick(1);
        Check(inventory.Equipped is HealthPotion, "Map clears pending fractional scroll");
    }
}
#endif
