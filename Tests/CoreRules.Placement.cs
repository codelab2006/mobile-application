#if TOOLS
using System.Threading.Tasks;
using Godot;

namespace GameApplication.Tests;

public partial class CoreRules
{
    private sealed class Furniture : IPlaceable
    {
        public PlacementDefinition Placement { get; } = new(new Vector2I(2, 2), AttachmentSide.Floor | AttachmentSide.BackWall);
    }

    private static void TestPlacement(Torch torch)
    {
        var world = new World(new WorldSettings(30, 30, 16, 20));
        var placement = world.Placement;
        var point = new Vector2I(10, 10);
        bool Place(Vector2I target, bool left = false) => placement.TryPlace(torch, target, point, left);
        Fill(world, 10, 9);
        Fill(world, 10, 11);
        foreach (bool left in new[] { false, true })
        {
            Check(Place(point, left) && placement.GetAt(point)?.Side ==
                (left ? AttachmentSide.LeftWall : AttachmentSide.RightWall), "Face the selected wall");
            Check(placement.GetAt(point) == placement.GetAt(point + Vector2I.Up) &&
                placement.TryRemove(point + Vector2I.Up) && placement.GetAt(point) == null, "Remove either half");
        }
        Fill(world, 11, 10);
        Check(Place(point) && placement.GetAt(point)?.Side == AttachmentSide.Floor, "Prefer floor");
        world.AdvanceEdit(11, 10, true);
        Check(placement.GetAt(point) != null, "Solid replacement retains support");
        world.RemoveLayer(11, 10);
        Check(placement.GetAt(point) == null, "Remove floor support");
        world.RemoveLayer(10, 9);
        Check(Place(point, true) && placement.GetAt(point)?.Side == AttachmentSide.RightWall, "Only right support");
        world.RemoveLayer(10, 11);
        Check(placement.GetAt(point) == null, "Remove wall support");

        world.AddLayer(10, 10);
        Check(!Place(point), "SBG cannot support a torch");
        world.AddLayer(10, 10);
        Check(Place(point) && placement.GetAt(point)?.Side == AttachmentSide.BackWall, "Lower BG alone");
        world.AddLayer(10, 10);
        Check(!world.IsSolid(10, 10) && !Place(point), "Occupied bottom blocks FG and another torch");
        world.RemoveLayer(10, 10);
        Check(placement.GetAt(point) == null, "Remove backing");

        Fill(world, 10, 10);
        Check(Place(point) && placement.TryRemove(point + Vector2I.Up), "Click FG for floor placement");
        Fill(world, 8, 10);
        foreach (bool left in new[] { false, true })
        {
            var bottom = point + (left ? Vector2I.Right : Vector2I.Left);
            Check(Place(point, left) && placement.GetAt(bottom)?.Side ==
                (left ? AttachmentSide.LeftWall : AttachmentSide.RightWall), "Near side of clicked FG");
            Check(placement.TryRemove(bottom), "Free wall torch");
        }

        // 让另一件物品悬挂在背景墙上，只挡住火把的上格。
        foreach (int column in new[] { 8, 9 })
        {
            world.AddLayer(9, column);
            world.AddLayer(9, column);
        }
        var furniture = new Furniture();
        var desk = new Vector2I(8, 9);
        Check(placement.TryPlace(furniture, desk, point, false), "Place two-cell furniture");
        Check(!Place(new Vector2I(9, 10)), "Other object blocks upper cell");
        Check(Place(point) && placement.TryRemove(new Vector2I(11, 10)), "Blocked near side falls back to far side");
        Check(placement.TryRemove(desk) && placement.GetAt(new Vector2I(9, 8)) == null, "Release opposite corner");
        Check(Place(new Vector2I(9, 10)) && placement.TryRemove(new Vector2I(9, 9)), "Free previously blocked space");
        Fill(world, 11, 16);
        Check(!Place(new Vector2I(16, 10)), "Click outside reach");

        var floor = new Vector2I(10, 19);
        Check(placement.TryPlace(furniture, floor, floor, false), "Furniture on ground");
        Check(!placement.TryPlace(torch, floor, floor, false), "Other object blocks bottom");
        placement.TryRemove(floor);
        Check(placement.TryPlace(torch, floor, floor, false), "Re-use cleared space");
        Fill(world, 1, 0);
        Check(!placement.TryPlace(torch, Vector2I.Zero, Vector2I.Zero, false), "Upper cell outside world");
        Check(!placement.TryPlace(torch, new Vector2I(0, 5), new Vector2I(0, 5), true), "No boundary wall");
        Check(!placement.TryPlace(torch, new Vector2I(15, 19), new Vector2I(15, 24), false), "Upper cell beyond reach");
    }

    private async Task TestLights()
    {
        var world = new World(new WorldSettings(40, 180, 16, 30));
        var viewport = new SubViewport { Size = new Vector2I(2400, 320), RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        AddChild(viewport);
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/Ambient.gdshader") };
        material.SetShaderParameter("map_rect", new Vector4(0, 0, 2400, 320));
        viewport.AddChild(new ColorRect { Size = viewport.Size, LightMask = 2, Material = material });
        var scene = GD.Load<PackedScene>("res://Scenes/TorchLight.tscn");
        var factory = new ItemFactory(await ItemResources.LoadAsync(path => Task.FromResult(GD.Load<Texture2D>(path))));
        var yellow = factory.CreateYellowTorch();
        var blue = factory.CreateBlueTorch();
        var map = new PlacedLightMap();
        viewport.AddChild(map);
        map.Initialize(material);
        var lights = new TorchLight[40];
        for (int i = 0; i < lights.Length; i++)
        {
            var lamp = scene.Instantiate<TorchLight>();
            viewport.AddChild(lamp);
            lamp.Position = new Vector2(100 + i * 56, 160);
            lamp.SetLightSource(i % 2 == 0 ? yellow : blue);
            if (i == 0)
                lamp.SetReceiver(material, composite: false);
            else
                map.Register(lamp);
            lights[i] = lamp;
        }
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var view = new Rect2(Vector2.Zero, viewport.Size);
        map.UpdateView(world, view);
        lights[0].UpdateLight(world);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var frame = viewport.GetTexture().GetImage();
        for (int i = 0; i < lights.Length; i++)
            Check(frame.GetPixel(100 + i * 56, 160).R > 0.3f, $"Dense lighting {i}");
        for (int i = 2; i < lights.Length; i++)
            map.Unregister(lights[i]);
        map.UpdateView(world, view);
        lights[0].Position = new Vector2(500, 160);
        lights[0].UpdateLight(world);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var colors = viewport.GetTexture().GetImage();
        var cool = colors.GetPixel(156, 160);
        var warm = colors.GetPixel(500, 160);
        Check(cool.B > cool.R && warm.R > warm.B && colors.GetPixel(156, 263).B > 0.15f,
            "Independent blue placed and yellow handheld lights");
        // 原生手持光与放置光在白色表面上应具有相同的单灯曲线。
        lights[0].SetLightSource(blue);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var single = viewport.GetTexture().GetImage();
        for (int distance = 0; distance <= 164; distance++)
        {
            var placed = single.GetPixel(156 + distance, 160);
            var held = single.GetPixel(500 + distance, 160);
            Check(Mathf.Abs(placed.B - held.B) < 0.015f && Mathf.Abs(placed.R - held.R) < 0.015f,
                $"Single light falloff at {distance}: {placed} vs {held}");
        }
        Check(single.GetPixel(316, 160).B == 0 && single.GetPixel(300, 160).B > 0, "160 unit radius");

        lights[0].SetLightSource(yellow);
        await TestOverlap(viewport, world, map, view, lights, yellow, blue);
        for (int y = 11; y <= 16; y++)
            for (int x = 0; x <= 20; x++)
                Fill(world, y, x);
        map.UpdateView(world, view);
        lights[0].UpdateLight(world);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var blocked = viewport.GetTexture().GetImage();
        Check(blocked.GetPixel(156, 263).B < 0.01f && blocked.GetPixel(500, 263).R > 0.15f,
            "Six solid cells block only the placed light");
        map.Unregister(lights[1]);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var cleared = viewport.GetTexture().GetImage();
        Check(cleared.GetPixel(156, 160).B < 0.01f, "Last light removed");
        var red = factory.CreateRedTorch();
        lights[1].SetLightSource(red);
        map.Register(lights[1]);
        map.UpdateView(world, view);
        lights[0].SetLightSource(red);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var redFrame = viewport.GetTexture().GetImage();
        var placedRed = redFrame.GetPixel(156, 160);
        var handRed = redFrame.GetPixel(500, 160);
        Check(placedRed.R > 0.9f && placedRed.G < 0.35f && placedRed.B < 0.35f &&
            Mathf.Abs(handRed.G - placedRed.G) < 0.015f, "Red hand and placed light agree");
        lights[0].Position = lights[1].Position;
        lights[0].UpdateLight(world);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var overlapRed = viewport.GetTexture().GetImage();
        var twoRed = overlapRed.GetPixel(156, 160);
        Check(twoRed.R > placedRed.R && twoRed.G < 0.35f, "Red hand keeps red hue on overlap");
        lights[0].SetLightSource(blue);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var mixedRed = viewport.GetTexture().GetImage();
        var purple = mixedRed.GetPixel(156, 160);
        Check(purple.R > 0.9f && purple.B > 0.9f && purple.G < 0.8f, "Blue hand mixes with red");
        lights[2].Position = lights[1].Position;
        lights[2].SetLightSource(yellow);
        map.Register(lights[2]);
        map.UpdateView(world, view);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var allColors = viewport.GetTexture().GetImage();
        var mixed = allColors.GetPixel(156, 160);
        Check(mixed.R > 0.95f && mixed.G > 0.9f && mixed.B > 0.95f, "Three independent light channels");
        viewport.QueueFree();
    }

    private async Task TestOverlap(SubViewport viewport, World world, PlacedLightMap map, Rect2 view,
        TorchLight[] lights, Torch yellow, Torch blue)
    {
        // 两排各十根。先点亮距中心等远的四角，验证同样的光照贡献逐次递减。
        var samples = new Color[3];
        int count = 20;
        for (int i = 0; i < count; i++)
        {
            var lamp = lights[i + 2];
            int column = i % 4 < 2 ? i / 4 : 9 - i / 4;
            lamp.Position = new Vector2(936 + column * 16, 144 + i % 2 * 32);
            lamp.SetLightSource(yellow);
            map.Register(lamp);
            if (i >= samples.Length)
                continue;
            map.UpdateView(world, view);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var pixels = viewport.GetTexture().GetImage();
            samples[i] = pixels.GetPixel(1008, 160);
        }
        var second = samples[1].R - samples[0].R;
        var third = samples[2].R - samples[1].R;
        GD.Print("Overlap ", samples[0].R, " ", samples[1].R, " ", samples[2].R);
        Check(second < samples[0].R && third > 0 && third < second, "Diminishing equal-light contributions");
        map.UpdateView(world, view);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var dense = viewport.GetTexture().GetImage();
        var many = dense.GetPixel(1008, 160);
        Check(many.R > 0.95f && many.B < 0.6f && many.G < 0.9f, "Dense yellow torches keep their hue");
        lights[0].Position = new Vector2(1008, 160);
        lights[0].UpdateLight(world);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var same = viewport.GetTexture().GetImage();
        Check(same.GetPixel(1008, 160).B < 0.6f, "Yellow hand does not bleach yellow torches");
        lights[0].SetLightSource(blue);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var mixed = viewport.GetTexture().GetImage();
        Check(mixed.GetPixel(1008, 160).B > 0.9f, "Blue hand mixes with yellow torches");
        lights[0].Position = new Vector2(500, 160);
        lights[0].SetLightSource(yellow);
        for (int i = 0; i < count; i++)
            map.Unregister(lights[i + 2]);
    }

    private async Task TestPlacementInput(Game game, Inventory inventory)
    {
        var layer = game.GetNode<PlacementLayer>("Placements");
        var player = game.GetNode<Player>("Player");
        var equipment = player.GetNode<PlayerEquipment>("Visual/Composite/Parts/Equipment");
        var position = new Vector2(856, 515);
        Press(Key.Key5);
        await Tick(1);
        TestPlacement((Torch)inventory.Equipped!);
        Mouse(MouseButton.Right, position + Vector2.Up * 150);
        await Tick(1);
        Check(layer.GetChildCount() == 0 && equipment.RotationDegrees == 0, "Invalid placement has no animation");
        var invalid = position + Vector2.Up * 150;
        MoveMouse(position);
        Mouse(MouseButton.Right, invalid);
        Mouse(MouseButton.Left, position);
        await Tick(1);
        Check(equipment.RotationDegrees < -170, "Rejected placement allows same-tick swing");
        await Tick(19);
        using var held = new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = position };
        _viewport.PushInput(held, true);
        await Tick(19);
        Mouse(MouseButton.Right, position);
        await Tick(1);
        Check(equipment.RotationDegrees < -170 && layer.GetChildCount() == 0, "Right click cannot break continuous swing");
        held.Pressed = false;
        _viewport.PushInput(held, true);
        await Tick(20);

        Mouse(MouseButton.Right, invalid);
        using var click = new InputEventMouseButton { ButtonIndex = MouseButton.Right, Pressed = true, Position = position };
        _viewport.PushInput(click, true);
        await Tick(1);
        Check(layer.GetChildCount() == 1 && Mathf.IsEqualApprox(equipment.RotationDegrees, -135), "Place on press");
        var placed = layer.GetChild<PlacedTorch>(0);
        var flame = placed.GetNode<AnimatedSprite2D>("Flame");
        var light = placed.GetNode<TorchLight>("TorchLight");
        Check(flame.IsPlaying() && light.IsLit && light.Position == new Vector2(8, 12), "Vertical flame center");
        MoveMouse(position + Vector2.Right * 16);
        await Tick(22);
        Check(layer.GetChildCount() == 1 && equipment.RotationDegrees == 0, "Hold does not repeat");
        click.Pressed = false;
        _viewport.PushInput(click, true);
        Press(Key.Key1);
        await Tick(1);
        Check(light.IsLit && !player.GetNode<TorchLight>("TorchLight").Enabled, "Placed torch outlives equipment");
        Press(Key.M);
        int frame = flame.Frame;
        float progress = flame.FrameProgress;
        await Tick(15);
        Check(flame.Frame == frame && flame.FrameProgress == progress, "Placed flame pauses");
        Press(Key.M);
        await Tick(3);
        Press(Key.F7);
        Mouse(MouseButton.Right, position + Vector2.Up * 32);
        await Tick(3);
        Check(layer.GetChildCount() == 0, "F7 removes from top");
        // 在空中搭一格侧墙，再检查拖拽快捷栏里的蓝火把。
        var wall = position + Vector2.Up * 48;
        for (int i = 0; i < 3; i++)
            Mouse(MouseButton.Left, wall);
        await Tick(1);
        Press(Key.F7);
        Press(Key.Quoteleft);
        Mouse(MouseButton.Left, new Vector2(240, 40));
        Mouse(MouseButton.Right, position);
        await Tick(1);
        Check(inventory.IsDragging && layer.GetChildCount() == 0, "Dragging blocks placement");
        Mouse(MouseButton.Left, new Vector2(240, 40));
        Press(Key.Quoteleft);
        Press(Key.Key6);
        await Tick(1);
        Check(inventory.Equipped is Torch { AtlasRow: 1 }, "Equip blue torch");

        foreach (bool flip in new[] { true, false })
        {
            var target = wall + (flip ? Vector2.Left : Vector2.Right) * 16;
            Mouse(MouseButton.Right, target);
            await Tick(1);
            var node = layer.GetChild<PlacedTorch>(layer.GetChildCount() - 1);
            var sprite = node.GetNode<AnimatedSprite2D>("Flame");
            Check(sprite.FlipH == flip && node.Light.Position == new Vector2(flip ? 7 : 9, 15) &&
                node.Light.Color.B > node.Light.Color.R && sprite.SpriteFrames.GetFrameCount("default") == 4,
                "Blue side torch mirrors flame and light");
            Mouse(MouseButton.Left, target);
            await Tick(10);
            Check(equipment.RotationDegrees == 0, "Swing cannot interrupt placement");
        }
        Check(layer.GetChildCount() == 2, "Both sides supported");
        Press(Key.F7);
        Mouse(MouseButton.Right, wall);
        await Tick(3);
        Check(layer.GetChildCount() == 0, "Remove both torches when shared support disappears");
        Press(Key.F7);
        Press(Key.Key7);
        Mouse(MouseButton.Right, position);
        await Tick(1);
        Check(inventory.Equipped is Torch { AtlasRow: 2 } && player.GetNode<TorchLight>("TorchLight").Color == Torch.RedLight
            && layer.GetChildCount() == 1 && layer.GetChild<PlacedTorch>(0).Light.Color == Torch.RedLight,
            "Red torch in slot seven lights both hand and placement");
    }
}
#endif
