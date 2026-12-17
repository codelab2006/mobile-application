#if TOOLS
using System;
using System.Diagnostics;
using Godot;

namespace GameApplication.Tests;

public partial class CoreRules
{
    // 单独测量 CPU 更新成本，不包含节点创建、GPU 渲染和帧等待。
    private void RunBenchmark()
    {
        var world = new World(new WorldSettings(80, 20000, 16, 40));
        var layer = new PlacementLayer();
        AddChild(layer);
        using var scene = new PackedScene();
        var template = new Node2D();
        Check(scene.Pack(template) == Error.Ok, "Benchmark scene");
        template.Free();
        var factory = new PlacedObjectFactory();
        factory.Register<Furniture, Node2D>(scene, (node, _, placed, size) =>
            node.Position = placed.Bounds.Position * size);
        layer.Initialize(world, factory);
        var furniture = new Furniture();
        int count = 0;
        foreach (int total in new[] { 100, 1000, 10000 })
        {
            for (; count < total; count++)
            {
                var cell = new Vector2I(count * 2, 39);
                Check(world.Placement.TryPlace(furniture, cell, cell, false), "Benchmark placement");
            }
            Measure($"placements={total} stationary", _ => layer._Process(0));
            Measure($"placements={total} moving", i =>
            {
                layer.Position = Vector2.Left * (i * 8);
                layer._Process(0);
            });
        }
        layer.Free();

        var map = new PlacedLightMap();
        AddChild(map);
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/Ambient.gdshader") };
        map.Initialize(world, material, new LightPalette(Colors.Green));
        var lightScene = GD.Load<PackedScene>("res://Scenes/TorchLight.tscn");
        var view = new Rect2(0, 0, 1600, 960);
        var ambient = new AmbientLightMap();
        var source = new GreenLight();
        count = 0;
        foreach (int total in new[] { 1, 40, 100, 1000, 10000 })
        {
            for (; count < total; count++)
            {
                var light = lightScene.Instantiate<ItemLight>();
                AddChild(light);
                light.Position = new Vector2(count < 100 ? 8 + count * 16 : 5000 + count * 16, 600);
                light.SetLightSource(source, map.Palette);
                map.Register(light);
            }
            Measure($"lights={total} moving", i =>
                map.UpdateView(new Rect2(i * 2, 0, 1600, 960)));
            Measure($"lights={total} distant edit", _ =>
            {
                if (world.HasTerrain(0, 15000))
                    world.RemoveLayer(0, 15000);
                else
                    world.AddLayer(0, 15000);
                ambient.Update(world, view, material);
                map.UpdateView(view);
            });
        }
    }

    private static void Measure(string label, Action<int> update)
    {
        for (int i = 0; i < 10; i++)
            update(i);
        var timer = Stopwatch.StartNew();
        for (int i = 0; i < 100; i++)
            update(i);
        GD.Print($"{label}: {timer.Elapsed.TotalMilliseconds / 100:F4} ms/update");
    }
}
#endif
