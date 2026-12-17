using System.Collections.Generic;
using Godot;

namespace GameApplication;

public static class TextureValidation
{
    public static bool IsValid(Texture2D? texture)
    {
        // 先检查底层资源，再读取依赖 Atlas 的宽高，避免缺失图集被 Region 掩盖。
        HashSet<AtlasTexture>? visited = null;
        while (texture is AtlasTexture frame)
        {
            visited ??= [];
            if (!GodotObject.IsInstanceValid(frame) || !visited.Add(frame))
                return false;
            texture = frame.Atlas;
        }
        if (texture == null || !GodotObject.IsInstanceValid(texture) ||
            texture.GetWidth() <= 0 || texture.GetHeight() <= 0)
            return false;

        if (visited == null)
            return true;
        foreach (var frame in visited)
        {
            var region = frame.Region;
            var size = frame.Atlas.GetSize();
            // Godot 允许每个轴独立使用 0 表示底图的完整尺寸。
            region.Size = new Vector2(region.Size.X == 0 ? size.X : region.Size.X,
                region.Size.Y == 0 ? size.Y : region.Size.Y);
            if (!region.IsFinite() || !region.HasArea() || !new Rect2(Vector2.Zero, size).Encloses(region) ||
                frame.GetWidth() <= 0 || frame.GetHeight() <= 0)
                return false;
        }
        return true;
    }
}
