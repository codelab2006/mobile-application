#if TOOLS
using System;
using System.Threading.Tasks;
using Godot;

namespace GameApplication.Tests;

public partial class CoreRules
{
    private static void TestMapView()
    {
        var size = new Vector2(1600, 960);
        var mapSize = new Vector2(4200, 1200);
        var view = new MapView(mapSize, size);
        float initial = view.Zoom;
        view.Pan(new Vector2(100, -200));
        Check(view.CellAt(size / 2).IsEqualApprox(mapSize / 2), "Overview always centered");
        view.Resize(size / 2);
        Check(view.Zoom < initial && view.VisibleCells.Encloses(new Rect2(Vector2.Zero, mapSize)), "Fit on resize");
        view.Resize(size);
        view.ZoomAt(size / 2, 40);
        Check(view.Zoom == 12, "Maximum map zoom");
        view.Pan(Vector2.One * 100000);
        Check(view.CellAt(Vector2.Zero).IsZeroApprox(), "Top left map limit");
        view.Pan(-Vector2.One * 100000);
        Check(view.CellAt(size).IsEqualApprox(mapSize), "Bottom right map limit");
        view.ZoomAt(size / 2, -40);
        Check(view.Zoom == initial && view.CellAt(size / 2).IsEqualApprox(mapSize / 2), "Back to overview");
    }

    private async Task TestTerrainRendering()
    {
        var atlases = await GameResources.LoadAtlasesAsync(GetTree());
        var stone = TerrainMaterials.Get(UnitFG.Stone);
        Check(stone.Atlas == TerrainAtlas.Foreground && stone.Index == 2, "Stone occupies FG slot 2");
        using var image = atlases[stone.Atlas].GetImage();
        using var region = image.GetRegion(atlases.Region(stone));
        Check(region.GetUsedRect().HasArea() && stone.IsSolid, "Solid stone has visible pixels");

        // 仅清空测试副本的石块格，泥土格仍需通过校验。
        image.FillRect(atlases.Region(stone), Colors.Transparent);
        using var transparent = ImageTexture.CreateFromImage(image);
        try
        {
            _ = new TerrainAtlases(atlases[TerrainAtlas.Backdrop], atlases[TerrainAtlas.Background], transparent);
            Check(false, "Reject fully transparent stone");
        }
        catch (InvalidOperationException exception) when (exception.Message.Contains("Transparent tile"))
        {
            // 透明图块必须在进入游戏前被拒绝。
        }

        if (DisplayServer.GetName() == "headless")
            return;

        var world = new World(new WorldSettings(2, 2, 16));
        for (int click = 0; click < 4; click++)
            world.AdvanceEdit(0, 0, true);
        var viewport = new SubViewport { Size = new Vector2I(16, 16), RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        var renderer = new WorldRenderer { TextureFilter = CanvasItem.TextureFilterEnum.Nearest };
        AddChild(viewport);
        viewport.AddChild(renderer);
        renderer.Initialize(world, atlases);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var frame = viewport.GetTexture().GetImage();
        var pixel = frame.GetPixel(8, 8);
        Check(pixel.B > pixel.R && pixel.A > 0.9f, "Stone renders over brown dirt");
        viewport.QueueFree();
    }

    private static void TestTerrain(World world)
    {
        var stoneWall = TerrainLayer.Background(UnitBG.Stone);
        var stone = TerrainLayer.Foreground(UnitFG.Stone);
        Check(!world.TryAddLayer(2, 2, default) &&
            !world.TryAddLayer(2, 2, TerrainLayer.Backdrop((UnitSBG)255)), "Reject invalid layer");
        Check(!world.TryAddLayer(2, 2, stone), "No floating foreground");
        world.AddLayer(2, 2);
        Check(world.TryAddLayer(2, 2, stoneWall) && !world.IsSolid(2, 2), "Stone background");
        uint wallColor = TerrainMaterials.MapColor(world[2, 2]);
        Check(!world.TryAddLayer(2, 2, stone, false) && world.TryAddLayer(2, 2, stone), "Place stone");
        Check(world.IsSolid(2, 2) && TerrainMaterials.MapColor(world[2, 2]) != wallColor, "Stone foreground");
        Check(world.TryRemoveLayer(2, 2, out var removed) && removed.FG == UnitFG.Stone &&
            removed.BG == UnitBG.None && TerrainMaterials.MapColor(world[2, 2]) == wallColor, "Recover stone");
        Check(world.TryRemoveLayer(2, 2, out removed) && removed.BG == UnitBG.Stone, "Recover wall");
        Check(!world.TryRemoveLayer(-1, 2, out _), "Invalid removal");

        var map = new MapTerrain(world);
        world.CellChanged += map.RefreshCell;
        map.RevealAround(Vector2I.Zero);
        Check(map.UploadChanges() && !map.UploadChanges(), "Reveal top left");
        world.AddLayer(7, 7);
        Check(map.UploadChanges(), "Refresh explored corner");
        world.AddLayer(7, 8);
        Check(!map.UploadChanges(), "Do not reveal hidden neighbor");
        map.RevealAround(new Vector2I(120, 120));
        Check(map.UploadChanges() && !map.UploadChanges(), "Four chunk crossing");
        map.RevealAround(new Vector2I(world.Columns - 1, world.Rows - 1));
        Check(map.UploadChanges(), "Reveal bottom right");
        world.RemoveLayer(world.Rows - 1, world.Columns - 1);
        Check(map.UploadChanges(), "Last cell edit");
        world.CellChanged -= map.RefreshCell;
    }

    private static void TestTorchMask(World world)
    {
        var mask = new TerrainLightMask();
        var center = new Vector2I(50, world.HorizonRow - 1);
        byte[] pixels = mask.Build(world, center, 10, LightSettings.Default.WallDepth);
        int source = pixels.Length / 2;
        int width = TerrainLightMask.WidthForRadius(10);
        for (int depth = 1; depth <= 6; depth++)
            Check(pixels[source + depth * width] == Mathf.Max(0, 255 - 43 * depth), $"Wall depth {depth}");

        pixels = mask.Build(world, center, 10, 0);
        Check(pixels[source + width] == 0, "Opaque wall profile");
        pixels = mask.Build(world, center, 10, 2);
        Check(pixels[source + 2 * width] > 0 && pixels[source + 3 * width] == 0, "Custom wall depth");

        // 光心所在实体格不消耗穿墙次数，从进入下一格开始计数。
        pixels = mask.Build(world, center + Vector2I.Down, 10, LightSettings.Default.WallDepth);
        Check(pixels[source] == 255 && pixels[source + width * 5] == 40 &&
            pixels[source + width * 6] == 0, "Solid source cell is exempt");

        // 五层封闭实体后掏空一格，亮度保持在第五层的数值。
        world.RemoveLayer(center.Y + 6, center.X);
        pixels = mask.Build(world, center, 10, LightSettings.Default.WallDepth);
        Check(pixels[source + 6 * width] == 40, "Light exits five layers");
        center = new Vector2I(50, 50);
        Fill(world, 50, 51);
        pixels = mask.Build(world, center, 10, LightSettings.Default.WallDepth);
        Check(pixels[source + 2] == 255, "Light can go around an isolated wall");
        Fill(world, 50, 49);
        Fill(world, 49, 50);
        Fill(world, 51, 50);
        pixels = mask.Build(world, center, 10, LightSettings.Default.WallDepth);
        Check(pixels[source + width + 1] == 212, "Closed diagonal corner costs one wall");
    }
}
#endif
