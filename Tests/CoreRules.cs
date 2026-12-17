#if TOOLS
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace GameApplication.Tests;

public partial class CoreRules : Node
{
    private SubViewport _viewport = null!;

    public override async void _Ready()
    {
        try
        {
            if (Array.Exists(OS.GetCmdlineUserArgs(), arg => arg == "--benchmark"))
            {
                RunBenchmark();
                GetTree().Quit();
                return;
            }
            bool expectFailure = Array.Exists(OS.GetCmdlineUserArgs(), arg => arg == "--expect-load-failure");
            GetWindow().Size = new Vector2I(1600, 960);
            // 桌面失焦会向整棵场景树广播通知。输入和物理回归固定在无头环境运行。
            if (DisplayServer.GetName() != "headless")
            {
                await TestSkyRendering();
                await TestTerrainRendering();
                await TestLights();
                GD.Print("Terrain rendering passed");
            }
            if (Array.Exists(OS.GetCmdlineUserArgs(), arg => arg == "--expect-scene-failure"))
            {
                var menu = GD.Load<PackedScene>("res://Scenes/Menu.tscn").Instantiate<Menu>();
                AddChild(menu);
                var failure = menu.GetNode<Label>("Actions/Failure");
                Check(!failure.Visible, "Menu initially ready");
                await Tick(1);
                menu.GetNode<Button>("Actions/Start").EmitSignal(BaseButton.SignalName.Pressed);
                Check(failure.IsVisibleInTree() && failure.Text == "GAME_LOAD_FAILED", "Scene load error in menu");
                GD.Print("Core rules passed");
                GetTree().Quit();
                return;
            }
            var game = GD.Load<PackedScene>("res://Scenes/Game.tscn").Instantiate<Game>();
            // 独立视口只接收测试投递的事件，桌面鼠标不能改变悬停控件。
            _viewport = new SubViewport
            {
                Size = new Vector2I(1600, 960),
                RenderTargetUpdateMode = SubViewport.UpdateMode.Always
            };
            AddChild(_viewport);
            _viewport.AddChild(game);
            var loading = game.GetNode<CanvasLayer>("Loading");
            var status = loading.GetNode<Label>("Status");
            var inventory = game.GetNode<Inventory>("InventoryLayer/Inventory");
            ulong deadline = Time.GetTicksMsec() + 10000;
            while (loading.Visible && status.Text != "GAME_LOAD_FAILED" && Time.GetTicksMsec() < deadline)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            if (DisplayServer.GetName() != "headless")
            {
                Check(!loading.Visible, "Game ready to render");
                await Tick(60);
                Press(Key.Key5);
                Mouse(MouseButton.Right, new Vector2(856, 515));
                await Tick(2);
                Press(Key.Key1);
                await Tick(2);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                var map = game.GetNode<WorldLighting>("Background").PlacedLights;
                using var lights = map.GetTexture().GetImage();
                var glow = lights.GetPixel(856, 487);
                Check(glow.R < 0.2f && glow.B > 0.99f, "Placed light aligned with camera");
                using var screen = _viewport.GetTexture().GetImage();
                var flame = screen.GetPixel(856, 487);
                Check(flame.R > 0.8f && flame.B < 0.7f, "Vertical flame drawn over terrain");
                game.GetNode<WorldLighting>("Background").SetProcess(false);
                var material = (ShaderMaterial)game.GetNode<WorldRenderer>("WorldRenderer").Material;
                material.SetShaderParameter("daylight", 0f);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using var night = _viewport.GetTexture().GetImage();
                Check(night.GetPixel(860, 515).R > 0.08f && night.GetPixel(1100, 515).R < 0.01f,
                    "Placed torch illuminates nearby terrain after switching equipment");
                GD.Print("Placed lighting passed");
                await TestLoadingReattach();
                GetTree().Quit();
                return;
            }
            if (expectFailure)
            {
                Check(loading.Visible && status.IsVisibleInTree() && status.Text == "GAME_LOAD_FAILED" &&
                    loading.GetNode<ColorRect>("Background").IsVisibleInTree(), "Missing resource must keep failure overlay");
                Press(Key.F10);
                Press(Key.M);
                Mouse(MouseButton.WheelUp, new Vector2(800, 450), 2, true);
                await Tick(2);
                var camera = game.GetNodeOrNull<WorldCamera>("Player/Camera2D");
                Check(!GetTree().Paused && !game.CanProcess() && !game.GetNode<WorldMap>("MapLayer/WorldMap").CanProcess()
                    && (camera == null || (!camera.TopLevel && camera.Zoom == Vector2.One)), "Failed game ignores input");
                Check(!inventory.Visible && !game.IsPhysicsProcessing() &&
                    game.GetNodeOrNull<Player>("Player")?.IsPhysicsProcessing() != true,
                    "Failed initialization must not start gameplay");
            }
            else
            {
                Check(!loading.Visible && inventory.Visible && inventory.GetNode<TextureButton>("Toggle").TextureNormal != null,
                    "Inventory must be ready on startup");
                await TestTools();
                TestWorld();
                TestMapView();
                await TestTerrainRendering();
                TestDayNight();
                TestActionNumbers();
                TestPlayback(game.GetNode<Player>("Player"));
                await TestGame(game, inventory);
                await TestHeldSources(game);
                await TestEquipmentRevision(game, inventory);
                await TestDiscardedPreview(game, inventory);
                await TestActionLimits(game, inventory);
                await TestInventoryReattach(inventory);
                await TestDualActions(game, inventory);
                await TestPauseDuringCompletion(game, inventory);
                await TestPlacementNotification(game);
                await TestModifiers(game, inventory);
                await TestInput(game, inventory);
                TestUnbindDuringCommitCheck();
                TestRestoreFailure(false);
                TestRestoreFailure(true);
                TestPlacementViews();
                TestPlacementReentry();
                TestLightChunks();
                await TestPlacementInput(game, inventory);
                await TestFacing(game, inventory);
                await TestViewportMovement(game);
                await TestPause(game);
                await TestGameplayDeletion(game);
                using (game.Pause.Request())
                {
                    _viewport.QueueFree();
                    await Tick(2);
                    Check(!GetTree().Paused, "Game exit releases outstanding pauses");
                }
                await TestLoadingReattach();
                await TestPhysics();
            }
            GD.Print("Core rules passed");
            GetTree().Quit();
        }
        catch (Exception exception)
        {
            GD.PushError(exception.ToString());
            GetTree().Quit(1);
        }
    }

    private async Task TestLoadingReattach()
    {
        var game = GD.Load<PackedScene>("res://Scenes/Game.tscn").Instantiate<Game>();
        AddChild(game);
        var loading = game.GetNode<CanvasLayer>("Loading");
        Check(loading.Visible && !game.CanProcess(), "Loading blocks gameplay");
        RemoveChild(game);
        // 让异步加载在离树期间完成，等待启动流程请求下次 Ready。
        ulong deadline = Time.GetTicksMsec() + 5000;
        while (game.IsNodeReady() && Time.GetTicksMsec() < deadline)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Check(!game.IsNodeReady(), "Detached startup requests a fresh Ready");
        AddChild(game);
        deadline = Time.GetTicksMsec() + 5000;
        while (loading.Visible && Time.GetTicksMsec() < deadline)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Check(!loading.Visible && game.CanProcess() && game.GetNode<Inventory>("InventoryLayer/Inventory").Equipped is Blade
            && game.GetNode<TerrainCollision>("TerrainCollision").GetShapeOwners().Length == 35,
            "Loading resumes and initializes gameplay once after reattachment");
        game.Free();
        GD.Print("Loading reattachment passed");
    }

    private static async Task TestTools()
    {
        var resources = await ItemResources.LoadAsync(path => Task.FromResult(GD.Load<Texture2D>(path)));
        var factory = new ItemFactory(resources);
        try
        {
            factory.CreateTorch(new TorchDefinition(3, Torch.YellowLight));
            Check(false, "Unregistered row rejected before creating a torch");
        }
        catch (InvalidOperationException error) when (error.Message.Contains("Unregistered torch atlas row 3"))
        {
            Check(!resources.Torches.HasRow(3), "Missing row does not alter registration");
        }
        var variantTorch = factory.CreateTorch(new TorchDefinition(0, Torch.BlueLight, new LightSettings(64, 0.5f, 1)));
        Check(variantTorch.Settings.Radius == 64 && variantTorch.Frames != factory.CreateYellowTorch().Frames &&
            resources.Torches.GetPlacedFrames(0, false) != resources.Torches.GetPlacedFrames(0, true),
            "Registered row supports independent held variants and separate placement animations");
        static void ExpectMissingFrame(Func<Item> create)
        {
            try
            {
                create();
                Check(false, "Reject out-of-bounds item frame");
            }
            catch (InvalidOperationException exception) when (exception.Message.Contains("Missing item frame"))
            {
                // 资源可加载，但缺少道具所需的行或列。
            }
        }

        var hands = resources.Hands;
        using var narrow = new GradientTexture2D { Width = 96, Height = 64 };
        ExpectMissingFrame(() => Torch.CreateYellow(narrow, hands.Raised));
        ExpectMissingFrame(() => factory.CreateSwingTool(new SwingToolDefinition(ItemAtlas.Axes, row: int.MaxValue)));
        using var shortAtlas = new GradientTexture2D { Width = 128, Height = 32 };
        ExpectMissingFrame(() => Torch.CreateBlue(shortAtlas, hands.Raised));
        var releasedAtlas = new GradientTexture2D();
        releasedAtlas.Dispose();
        ExpectMissingFrame(() => Torch.CreateYellow(releasedAtlas, hands.Raised));
        using var twoRows = new GradientTexture2D { Width = 128, Height = 64 };
        ExpectMissingFrame(() => Torch.CreateRed(twoRows, hands.Raised));
        ExpectMissingFrame(() => new HealthPotion(shortAtlas, hands.Extended, hands.Flexed, PotionSize.Large));
        foreach (var size in Enum.GetValues<PotionSize>())
            Check(factory.CreatePotion(size).Size == size, $"Valid potion {size}");

        var blade = factory.CreateBlade();
        Check(blade.Scale == 1.4f && blade.Idle.Item.Position == new Vector2(10, 4) &&
            blade.UseAction.Pose.Position == new Vector2(12, 20), "Blade keeps its own poses");
        var axe = factory.CreateAxe();
        Check(axe.Scale == 1 && axe.Run?.Item.Position == new Vector2(3, -2) &&
            axe.UseAction.FrameCount == 6, "Default tool poses");

        var definition = new SwingToolDefinition(ItemAtlas.Axes, row: 1, scale: 1.2f,
            idle: new ItemPose(1, 2, 3), swing: new ItemPose(4, 5, 6));
        var variant = factory.CreateSwingTool(definition);
        Check(variant.Icon is AtlasTexture icon && icon.Atlas == resources[ItemAtlas.Axes] &&
            icon.Region == new Rect2(0, 32, 32, 32) && variant.Scale == 1.2f &&
            variant.Idle.Item.Position == new Vector2(1, 2) && variant.UseAction.Pose.RotationDegrees == 6 &&
            axe.Idle.Item.Position == new Vector2(3, 6), "Tool variants have independent settings");
    }

    private static void TestWorld()
    {
        var world = new World();
        Check(world.Rows == 1200 && world.Columns == 4200 && world.CellSize == 16 &&
            world.HorizonRow == 600 && world.Revision == 0, "Default world settings");
        var small = new World(new WorldSettings(7, 9, 8, horizonRow: 2));
        Check(small.Width == 72 && small.Height == 56 && small.HorizonY == 16 && small.Revision == 0 &&
            !small.HasTerrain(1, 8) && small[2, 0].SBG == UnitSBG.Black && small[2, 0].BG == UnitBG.Dirt &&
            small[6, 8].FG == UnitFG.Dirt, "Custom world dimensions and ground");
        TestTerrain(world);
        TestTorchMask(world);
        int revision = world.Revision;
        int changes = 0;
        world.CellChanged += (row, column) =>
        {
            Check(row == 0 && column == 1, "Cell event coordinates");
            changes++;
        };
        Check(world.IsSolid(-1, 1) && world.IsSolid(world.HorizonRow, 1), "Boundary and ground collision");
        world.AddLayer(-1, 1);
        world.AddLayer(0, 1);
        Check(world.HasTerrain(0, 1) && world[0, 1].BG == UnitBG.None, "SBG first");
        world.AddLayer(0, 1);
        world.AddLayer(0, 1, allowForeground: false);
        Check(world[0, 1].BG == UnitBG.Dirt && !world.IsSolid(0, 1), "Blocked foreground");
        world.AdvanceEdit(0, 1, true);
        world.AdvanceEdit(0, 1, false);
        Check(world[0, 1].FG == UnitFG.Dirt && changes == 3, "First foreground is dirt, blocked edit keeps it");
        world.AdvanceEdit(0, 1, true);
        Check(world[0, 1].FG == UnitFG.Stone && world.IsSolid(0, 1) && changes == 4, "Next foreground is stone");
        world.AdvanceEdit(0, 1, true);
        Check(world[0, 1].FG == UnitFG.Stone && changes == 4 && world.Revision == revision + 4,
            "No edit beyond last foreground");
        world.RemoveLayer(0, 1);
        Check(!world.IsSolid(0, 1) && world[0, 1].BG == UnitBG.Dirt, "Foreground removed first");
        world.RemoveLayer(0, 1);
        Check(world.HasTerrain(0, 1) && world[0, 1].BG == UnitBG.None, "Background removed second");
        world.RemoveLayer(0, 1);
        world.RemoveLayer(0, 1);
        Check(!world.HasTerrain(0, 1) && changes == 7 && world.Revision == revision + 7, "Only actual edits notify");
    }

    private static void TestDayNight()
    {
        var cycle = new DayNightCycle();
        var start = cycle.Advance(0);
        Check(cycle.Advance(3).Ambient == 1, "Morning daylight");
        Check(cycle.Advance(12).Ambient == 0 && !cycle.GetOrbit().IsDay, "Night");
        cycle.Advance(3);
        Check(Mathf.IsEqualApprox(cycle.GetOrbit().Progress, 0.5f), "Midnight orbit");
        Check(cycle.Advance(6) == start, "Full cycle");
    }

    private static void TestEffectCommit(ItemUseContext context)
    {
        static void ExpectViolation(Action operation)
        {
            try { operation(); }
            catch (InvalidOperationException error) when (error.Message.StartsWith("Item effect")) { return; }
            Check(false, "Expected invalid effect commit");
        }

        int starts = 0;
        bool Start() { starts++; return true; }
        var missing = new ItemUseEffect((_, _) => true);
        var contradictory = new ItemUseEffect((_, start) => { start(); return false; });
        var rejected = new ItemUseEffect((_, start) => { start(); return true; });
        ExpectViolation(() => rejected.TryBegin(context, () => false));
        var consistent = new ItemUseEffect((_, start) => start());
        Check(!consistent.TryBegin(context, () => false), "Legacy effect propagates rejected start");
        ExpectViolation(() => missing.TryBegin(context, Start));
        ExpectViolation(() => contradictory.TryBegin(context, Start));
        var duplicate = ItemUseEffect.OnCommit((_, commit) => { commit(); commit(); });
        ExpectViolation(() => duplicate.TryBegin(context, Start));
        Action? delayed = null;
        var deferred = ItemUseEffect.OnCommit((_, commit) => delayed = commit);
        Check(!deferred.TryBegin(context, Start), "No synchronous commit rejects use");
        ExpectViolation(delayed!);
        Check(starts == 2, "Invalid callbacks cannot start duplicate or delayed animations");
        var applied = ItemUseEffect.OnCommit((_, commit) => commit());
        Check(applied.TryBegin(context, () => false), "Committed effect survives animation rejection");
        var ordinary = new ItemUseEffect();
        Check(!ordinary.TryBegin(context, () => false), "Ordinary use requires animation acceptance");
    }

    private static void TestPlayback(Player player)
    {
        var context = new ItemUseContext(player, new Vector2(45, 60), new Vector2I(2, 3));
        TestEffectCommit(context);
        int completed = 0;
        var drink = ItemUseAction.Drink(default, used =>
        {
            Check(used.User == player && used.Target == context.Target && used.Cell == context.Cell, "Original target");
            completed++;
        });
        var playback = new ItemUsePlayback();
        Check(!playback.TryStart(null, context) && playback.TryStart(drink, context), "Only usable equipment can start");
        Check(!playback.TryStart(drink, default) && playback.RotationDegrees == -75, "No overlapping actions");
        playback.Advance(1f / 18);
        Check(playback.RotationDegrees == -85, "Drink frame two");
        playback.Cancel();
        playback.Advance(1);
        Check(completed == 0 && playback.TryStart(drink, context), "Cancel without completion");
        playback.Advance(2f / 18);
        Check(playback.RotationDegrees == -95 && completed == 0, "Drink frame three");
        playback.Advance(1f / 18);
        playback.Advance(1);
        Check(completed == 1 && playback.Current == null, "Complete exactly once");
        var custom = new ItemUseAction(default, true, 2, [20, 40]);
        Check(playback.TryStart(custom, context) && playback.Advance(0.5f) && playback.RotationDegrees == 40,
            "Custom frame rate and rotation");
        Check(playback.Advance(2) && playback.Current == null, "Large time step");

        var next = new ItemUseContext(player, new Vector2(8, 24), new Vector2I(0, 1));
        ItemUseContext? finished = null;
        var restart = new ItemUseAction(default, true, 2, [20, 40], used => finished = used,
            tryBegin: used => used.Target != Vector2.Zero, restartOnClick: true);
        playback.TryStart(restart, context);
        playback.Advance(0.5f);
        Check(!playback.RequestUse(restart, default, false) && playback.RotationDegrees == 40,
            "Rejected restart keeps progress");
        Check(!playback.RequestUse(restart, next, true) && playback.RotationDegrees == 40,
            "Hold does not restart a click-only restart");
        Check(playback.RequestUse(restart, next, false) && playback.RotationDegrees == 20 && finished == null,
            "Explicit click restarts without completing the previous action");
        playback.Advance(1);
        Check(finished?.Target == next.Target && playback.Current == null, "Restart uses new target and clears hold");
        int swings = 0;
        var swing = new ItemUseAction(default, true, 2, [20, 40], used =>
        {
            Check(used.Target == (swings == 0 ? context.Target : next.Target), "Separate targets per swing");
            swings++;
        });
        playback.TryStart(swing, context);
        playback.RequestUse(swing, next, true);
        playback.Advance(1);
        Check(swings == 1 && playback.Current == swing && playback.RotationDegrees == 20, "Repeat without idle");
        playback.RequestUse(swing, context, true);
        playback.Advance(0.5f);
        playback.Advance(0.5f);
        Check(swings == 2 && playback.Current == null, "Released before completion");
        playback.RequestUse(swing, next, true);
        playback.StopRepeating();
        Check(playback.Current == swing && playback.Advance(1) && playback.Current == null,
            "Stop repeating preserves the active animation and clears its queued repeat");
        var cancel = new ItemUseAction(default, true, 1, [10], _ => playback.Cancel());
        playback.TryStart(cancel, context);
        playback.RequestUse(cancel, next, true);
        playback.Advance(1);
        Check(playback.Current == null, "Cancellation during completion stops repeat");
        var cancelled = new ItemUseAction(default, true, 1, [10], _ => completed++,
            tryBegin: _ => { playback.Cancel(); return true; });
        Check(!playback.RequestUse(cancelled, context, true) && playback.Current == null &&
            !playback.Advance(1) && completed == 1, "Cancellation during start wins");
    }

    private static void TestSlotBounds(Item item)
    {
        var slots = new InventorySlots(1, 2);
        slots.SetItem(0, 1, item);
        slots.QueueClick(1, 0, true);
        slots.QueueClick(-1, 0, true);
        slots.QueueClick(0, 2, false);
        Check(!slots.HasClicks, "Invalid clicks never enter the queue");
        slots.QueueClick(0, 1, false);
        try
        {
            slots.ApplyInput(2);
            Check(false, "Reject invalid selection");
        }
        catch (ArgumentOutOfRangeException)
        {
            Check(slots.Selected == 0 && slots.HasClicks, "Keep valid input on invalid selection");
        }
        slots.ApplyInput(0);
        slots.ApplyInput(0);
        Check(slots.Selected == 0 && !slots.HasClicks && slots.Dragged == null, "Clicks consumed once");

        var input = new InventoryInput();
        using var wheel = new InputEventMouseButton { ButtonIndex = MouseButton.WheelUp, Pressed = true };
        using var key = new InputEventKey { Keycode = Key.Key3, Pressed = true };
        Check(!input.QueueSelection(key, slots), "Ignore unaddressable shortcut");
        input.QueueWheel(wheel, slots);
        Check(input.Preview(slots).Equipped == item && input.Apply(slots) && slots.Selected == 1,
            "Wheel wraps at actual slot count");
        using var tenth = new InputEventKey { PhysicalKeycode = Key.Key1, CtrlPressed = true };
        using var chord = new InputEventKey { Keycode = Key.Key1, CtrlPressed = true, Pressed = true };
        InputMap.ActionAddEvent("select_slot_10", tenth);
        try
        {
            Check(input.QueueSelection(chord, slots) && input.Apply(slots) && slots.Selected == 0,
                "Unavailable tenth slot does not suppress first slot");
            var full = new InventorySlots(1, 10);
            Check(input.QueueSelection(chord, full) && input.Apply(full) && full.Selected == 9,
                "Available tenth slot still wins");
        }
        finally
        {
            InputMap.ActionEraseEvent("select_slot_10", tenth);
        }
        var wide = new InventorySlots(1, 12);
        input.QueueWheel(wheel, wide);
        Check(input.Apply(wide) && wide.Selected == 11, "Wheel reaches columns beyond numeric bindings");
    }

    private static void TestSlots(Item first, Item second)
    {
        TestSlotBounds(first);
        var slots = new InventorySlots(2, 2);
        slots.SetItem(0, 0, first);
        slots.SetItem(1, 1, second);
        int changes = 0;
        slots.EquipmentChanged += _ => changes++;
        slots.QueueClick(1, 1, true);
        slots.QueueClick(0, 0, true);
        var previous = slots.PreviewEquipment(first);
        var next = slots.PreviewEquipment(slots.Preview(0).Equipped);
        Check(slots.MatchesEquipment(previous) && !slots.MatchesEquipment(next), "Preview preserves revision");
        Check(slots.Preview(0) == (second, true) && slots.Equipped == first && slots.Dragged == null,
            "Preview must not commit swaps");
        slots.ApplyInput(0);
        Check(slots.Equipped == second && slots.Dragged == first && changes == 1, "Commit swap once");
        Check(slots.MatchesEquipment(next) && !slots.MatchesEquipment(previous), "Only committed snapshot matches");
        slots.QueueClick(0, 1, false);
        slots.QueueClick(0, 1, false);
        slots.ApplyInput(0);
        Check(slots.Selected == 1 && slots.Equipped == first && slots.Dragged == null, "Select then place");
        Check(!slots.MatchesEquipment(previous), "Old snapshot invalid after restoring the same instance");
    }

    private static void TestEquipmentCommit(Item first, Item second)
    {
        var slots = new InventorySlots(1, 2);
        slots.SetItem(0, 0, first);
        slots.SetItem(0, 1, second);
        bool nested = false;
        int calls = 0;
        slots.BindEquipment(item =>
        {
            calls++;
            if (nested)
                return;
            nested = true;
            slots.SetItem(0, 0, second);
            slots.QueueClick(0, 1, false);
            slots.ApplyInput(1);
            nested = false;
        });
        Check(calls == 1 && !slots.HasClicks && slots.Selected == 0 && slots.Equipped == first, "Binding rejects nested writes");
        slots.SetItem(0, 0, null);
        Check(calls == 2 && slots.Selected == 0 && slots.Equipped == null, "Direct commit rejects nested selection");
        slots.ApplyInput(1);
        Check(calls == 3 && slots.Selected == 1 && slots[0, 0] == null && slots.Equipped == second,
            "Selection rejects nested slot replacement");
    }

    private async Task TestEquipmentSignal(Player player, Inventory inventory, PlayerEquipment equipment)
    {
        var blade = inventory.Equipped;
        Press(Key.Key2);
        await Tick(1);
        var pick = inventory.Equipped;
        Press(Key.Key1);
        await Tick(1);
        var sprite = equipment.GetNode<AnimatedSprite2D>("Item");
        bool triggered = false;
        void OnFramesChanged()
        {
            if (triggered)
                return;
            triggered = true;
            player.Equip(pick);
            Press(Key.Key2);
            Mouse(MouseButton.WheelDown, new Vector2(900, 450), 1.5f);
        }

        var target = new Vector2(900, 450);
        Mouse(MouseButton.WheelDown, target, 0.25f);
        sprite.SpriteFramesChanged += OnFramesChanged;
        try
        {
            Press(Key.Key5);
            await Tick(1);
            Check(triggered && inventory.Equipped is Torch torch && sprite.SpriteFrames == torch.Frames
                && player.GetNode<ItemLight>("TorchLight").IsLit, "Frame signal cannot interrupt torch equip");
        }
        finally
        {
            sprite.SpriteFramesChanged -= OnFramesChanged;
        }
        var equipped = inventory.Equipped;
        Check(inventory.PreviewInput().Equipped == equipped, "Nested input cannot change preview");
        await Tick(2);
        Check(inventory.Equipped == equipped, "Nested key and wheel are not replayed next tick");
        Mouse(MouseButton.WheelDown, target, 0.5f);
        await Tick(1);
        Check(inventory.Equipped == equipped, "Nested wheel leaves no fractional steps");
        Mouse(MouseButton.WheelDown, target, 0.25f);
        await Tick(1);
        Check(inventory.Equipped is Torch blue && blue.LightColor == Torch.BlueLight,
            "Wheel fraction received before commit survives");

        Press(Key.Key1);
        await Tick(1);
        Check(inventory.Equipped == blade, "Frame signal preserves previous slot");
    }

    private static void TestEquipmentReentry(Item first, Item second)
    {
        var slots = new InventorySlots(1, 2);
        slots.SetItem(0, 0, first);
        slots.SetItem(0, 1, second);
        var observed = new List<Item?>();
        var failure = new InvalidOperationException("Nested observer failed");
        bool returned = false;
        slots.EquipmentChanged += item =>
        {
            if (item == second)
            {
                slots.ApplyInput(0);
                returned = true;
            }
            else if (item == first)
                throw failure;
        };
        slots.EquipmentChanged += observed.Add;
        try
        {
            slots.ApplyInput(1);
            Check(false, "Expected nested observer failure");
        }
        catch (InvalidOperationException error) when (error == failure)
        {
            Check(returned && slots.Equipped == first && observed is [var a, var b] && a == second && b == first,
                "Nested equipment notifications finish in commit order before failure propagates");
        }
        slots.SetItem(0, 0, null);
        Check(observed.Count == 3 && observed[2] == null, "Equipment notifications recover after failure");
    }

    private static void TestActionNumbers()
    {
        static void Reject(Func<ItemUseAction> create)
        {
            try
            {
                create();
                Check(false, "Invalid action accepted");
            }
            catch (ArgumentException) { }
        }

        var invalid = new Vector2(float.NegativeInfinity, 0);
        Reject(() => new ItemUseAction(new ItemPose(0, float.NaN, 0), false, 18, [0]));
        Reject(() => new ItemUseAction(default, false, 18, [0], pivot: invalid));
        Reject(() => new ItemUseAction(default, false, 18, [0], handPosition: invalid));
        Reject(() => new ItemUseAction(default, false, 18, [0, float.PositiveInfinity]));
        float[] angles = [10, 20];
        var action = new ItemUseAction(default, false, 18, angles);
        angles[1] = float.NaN;
        Check(action.GetRotation(1) == 20, "Caller cannot invalidate checked angles");
    }

    private sealed class DisplayProbe(SpriteFrames frames, Texture2D icon, HoldPose idle,
        HoldPose? run = null, float scale = 1) : Item(frames, idle, run, scale, icon: icon);

    private static void TestRejectedDisplay(Player player, Inventory inventory, PlayerEquipment equipment)
    {
        var torch = inventory.Equipped!;
        var light = player.GetNode<ItemLight>("TorchLight");
        var sprite = equipment.GetNode<AnimatedSprite2D>("Item");
        float angle = equipment.RotationDegrees;
        using var empty = new SpriteFrames();
        var hand = torch.Idle.Hand;
        using var missing = new AtlasTexture { Region = new Rect2(0, 0, 32, 32) };
        using var outside = new AtlasTexture { Atlas = hand, Region = new Rect2(hand.GetWidth(), 0, 1, 1) };
        using var nested = new AtlasTexture { Atlas = outside };
        using var full = new AtlasTexture { Atlas = hand };
        using var strip = new AtlasTexture { Atlas = full, Region = new Rect2(0, 0, 0, 1) };
        Check(TextureValidation.IsValid(full) && TextureValidation.IsValid(strip), "Default atlas dimensions");
        var invalidPosition = new Vector2(float.NaN, 0);
        foreach (var invalid in new DisplayProbe[]
        {
            new(torch.Frames, missing, torch.Idle),
            new(torch.Frames, outside, torch.Idle),
            new(torch.Frames, nested, torch.Idle),
            new(torch.Frames, torch.Icon, default),
            new(torch.Frames, torch.Icon, torch.Idle, default(HoldPose)),
            new(torch.Frames, torch.Icon, torch.Idle, scale: float.NaN),
            new(torch.Frames, torch.Icon, new HoldPose(hand, invalidPosition, default)),
            new(torch.Frames, torch.Icon, torch.Idle, new HoldPose(hand, default, default, float.NegativeInfinity)),
            new(torch.Frames, torch.Icon, new HoldPose(hand, default, default, handOffset: invalidPosition)),
            new(torch.Frames, torch.Icon, new HoldPose(hand, default, new ItemPose(0, 0, float.NaN))),
            new(empty, torch.Icon, torch.Idle)
        })
        {
            try
            {
                player.Equip(invalid);
                Check(false, "Invalid item display accepted");
            }
            catch (ArgumentException)
            {
                Check(inventory.Equipped == torch && light.Enabled && sprite.SpriteFrames == torch.Frames
                    && equipment.RotationDegrees == angle && !player.TryUseItem(player.Position, ItemActionSlot.Primary),
                    "Rejected display keeps the equipped torch, light and active swing");
            }
        }
    }

    private static void TestAppearance(Player player, Inventory inventory, PlayerEquipment equipment)
    {
        var visual = player.GetNode<PlayerVisual>("Visual");
        var parts = visual.GetNode<Node2D>("Composite/Parts");
        Texture2D Part(string name) => parts.GetNode<Sprite2D>(name).Texture;
        var original = new PlayerAppearance(Part("Head"), Part("Body"), Part("BackHand"),
            Part("BackRunHand"), Part("BackLeg"));
        var torch = inventory.Equipped!;
        float angle = equipment.RotationDegrees;
        bool left = player.FacingLeft;
        player.FaceTarget(player.Position + Vector2.Left);

        void CheckAppearance(PlayerAppearance expected)
        {
            Check(Part("Head") == expected.Head && Part("Body") == expected.Body &&
                Part("BackHand") == expected.Hand && Part("FrontHand") == expected.Hand &&
                Part("BackRunHand") == expected.RunHand && Part("FrontRunHand") == expected.RunHand &&
                Part("BackLeg") == expected.Leg && Part("FrontLeg") == expected.Leg &&
                equipment.GetNode<Sprite2D>("Hand").Texture == expected.Hand, "Complete player appearance");
            Check(player.FacingLeft && visual.FlipH && inventory.Equipped == torch &&
                player.GetNode<ItemLight>("TorchLight").Enabled && equipment.RotationDegrees == angle,
                "Appearance change preserves facing, torch, light and swing");
        }

        using var empty = new ImageTexture();
        var released = new GradientTexture2D();
        var invalidLeg = new PlayerAppearance(original.Body, original.Head, original.RunHand, original.Hand, released);
        released.Dispose();
        foreach (var invalid in new PlayerAppearance[]
        {
            new(original.Body, original.Head, null!, original.RunHand, original.Leg),
            new(original.Body, original.Head, original.Hand, empty, original.Leg),
            invalidLeg
        })
        {
            try
            {
                player.ApplyAppearance(invalid);
                Check(false, "Invalid appearance accepted");
            }
            catch (ArgumentException)
            {
                CheckAppearance(original);
            }
        }

        var replacement = new PlayerAppearance(original.Body, original.Head, original.RunHand, original.Hand, original.Head);
        player.ApplyAppearance(replacement);
        CheckAppearance(replacement);
        player.ApplyAppearance(original);
        CheckAppearance(original);
        if (!left)
            player.FaceTarget(player.Position + Vector2.Right);
    }

    private sealed class InvalidLamp(Item source) : Item(source.Frames, source.Idle), ILightSource
    {
        public Color LightColor => Colors.Green;
    }

    private static void TestRejectedEquipment(Player player, Item original)
    {
        var slots = new InventorySlots(1, 2);
        var invalid = new InvalidLamp(original);
        slots.SetItem(0, 0, original);
        slots.SetItem(0, 1, invalid);
        slots.BindEquipment(player.Equip);

        void Reject(Action equip)
        {
            try
            {
                equip();
                Check(false, "Expected unregistered light rejection");
            }
            catch (ArgumentException)
            {
                Check(slots.Selected == 0 && slots.Equipped == original && !slots.HasClicks &&
                    player.GetNode<ItemLight>("TorchLight").Color == Torch.YellowLight,
                    "Rejected equipment preserves inventory and player");
            }
        }

        Reject(() => slots.SetItem(0, 0, invalid));
        Reject(() => slots.ApplyInput(1));
        slots.QueueClick(0, 1, true);
        slots.ApplyInput(0);
        slots.QueueClick(0, 0, true);
        Reject(() => slots.ApplyInput(0));
        Check(slots.Dragged == invalid && slots[0, 1] == null, "Rejected swap restores dragged item");

        // 提交后的订阅方失败不能单独回滚槽位，导致手持装备与背包不一致。
        var replacement = new TargetProbe(original, ItemUseAction.Swing(default));
        slots.SetItem(0, 1, replacement);
        var failure = new InvalidOperationException("Observer failed");
        Item? observed = null;
        slots.EquipmentChanged += _ => throw failure;
        slots.EquipmentChanged += item => observed = item;
        slots.EquipmentChanged += _ => throw new InvalidOperationException("Later failure");
        void Notify(Action commit, Item expected, bool lit)
        {
            try
            {
                commit();
                Check(false, "Expected observer failure");
            }
            catch (InvalidOperationException error) when (error == failure)
            {
                Check(observed == expected && slots.Equipped == expected && player.GetNode<ItemLight>("TorchLight").IsLit == lit,
                    "Observer failure leaves player and slots committed");
            }
        }
        Notify(() => slots.ApplyInput(1), replacement, false);
        Notify(() => slots.SetItem(0, 1, original), original, true);
    }

    private async Task TestGame(Game game, Inventory inventory)
    {
        await Tick(60);
        var player = game.GetNode<Player>("Player");
        var equipment = player.GetNode<PlayerEquipment>("Visual/Composite/Parts/Equipment");
        var blade = inventory.Equipped!;
        Check(blade is Blade && blade.UseAction is { RepeatWhileHeld: true, FrameCount: 6 }, "Default blade");
        await TestEquipmentSignal(player, inventory, equipment);
        MoveMouse(new Vector2(900, 450));
        Click(true);
        await Tick(19);
        Check(Mathf.IsEqualApprox(equipment.RotationDegrees, -25), "Last swing frame");
        await Tick(1);
        Check(Mathf.IsEqualApprox(equipment.RotationDegrees, -175), "Held swing repeats without idle");
        await Tick(2);
        MoveMouse(new Vector2(40, 40));
        await Tick(22);
        Check(_viewport.GuiGetHoveredControl() == inventory && equipment.RotationDegrees == 0, "UI blocks held repeat");
        MoveMouse(new Vector2(900, 450));
        await Tick(2);
        Check(_viewport.GuiGetHoveredControl() == null && equipment.RotationDegrees < -170, "Leave UI to resume");
        Click(false);
        Press(Key.Key8);
        await Tick(1);
        Check(inventory.Equipped is HealthPotion { Size: PotionSize.Large, UseAction.RepeatWhileHeld: false }
            && equipment.RotationDegrees == 0, "Switch cancels swing");
        TestSlots(blade, inventory.Equipped!);
        TestEquipmentCommit(blade, inventory.Equipped!);
        TestEquipmentReentry(blade, inventory.Equipped!);
        Click(true);
        await Tick(4);
        float angle = equipment.RotationDegrees;
        Press(Key.M);
        await Tick(20);
        Check(GetTree().Paused && Mathf.IsEqualApprox(angle, -85) && equipment.RotationDegrees == angle,
            "Map pauses drink");
        Press(Key.M);
        await Tick(12);
        Check(!GetTree().Paused && equipment.RotationDegrees == 0, "Resume and finish");
        Click(false);
        Click(true);
        await Tick(14);
        Check(equipment.RotationDegrees == 0, "Held drink does not repeat");
        Click(false);
        Press(Key.Key5);
        await Tick(1);
        Click(true);
        await Tick(2);
        Check(player.GetNode<ItemLight>("TorchLight").Enabled && equipment.RotationDegrees < -170,
            "Torch stays lit during swing");
        TestRejectedDisplay(player, inventory, equipment);
        TestAppearance(player, inventory, equipment);
        await Tick(3);
        Check(Mathf.IsEqualApprox(equipment.RotationDegrees, -145), "Rejected display preserves swing progress");
        game.GetNode<WorldInput>("WorldInput").Notification((int)NotificationApplicationFocusOut);
        await Tick(20);
        Check(equipment.RotationDegrees == 0, "Focus loss clears held input");
        var torch = inventory.Equipped!;
        player.Equip(null);
        Check(inventory.Equipped == null && !player.GetNode<ItemLight>("TorchLight").Enabled,
            "Unequip after appearance changes");
        var switchOnUse = new ItemUseAction(default, false, 18, [-50],
            tryBegin: context => { context.User.Equip(torch); return true; });
        player.Equip(new TargetProbe(torch, switchOnUse));
        Check(!player.TryUseItem(player.Position, ItemActionSlot.Primary) && equipment.RotationDegrees == 0,
            "Switch during begin does not animate the new item");
        TestRejectedEquipment(player, torch);
        Click(false);

        int starts = 0;
        var next = new TargetProbe(torch, new ItemUseAction(default, true, 18, [-10],
            tryBegin: _ => { starts++; return true; }));
        var first = new TargetProbe(torch, new ItemUseAction(default, true, 18, [-20],
            tryBegin: context => { context.User.Equip(next); return true; }));
        player.Equip(first);
        Click(true);
        Click(false);
        Click(true);
        await Tick(3);
        Check(inventory.Equipped == next && starts == 0, "Queued clicks and hold cannot follow callback equipment change");
        Click(false);
        Click(true);
        Click(false);
        await Tick(1);
        Check(starts == 1, "Fresh press uses replacement");
        player.Equip(torch);
    }

    private async Task Tick(int count)
    {
        for (int i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    private void Press(Key key)
    {
        SendKey(_viewport, key, true);
        SendKey(_viewport, key, false);
    }

    private void Click(bool pressed)
    {
        _viewport.PushInput(new InputEventMouseButton
        {
            ButtonIndex = MouseButton.Left, Pressed = pressed, Position = new Vector2(900, 450)
        }, true);
    }

    private static void Check(bool passed, string message)
    {
        if (!passed)
            throw new InvalidOperationException(message);
    }
}
#endif
