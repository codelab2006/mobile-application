using Godot;

namespace GameApplication;

public sealed class Item(Texture2D icon, float scale, ItemPose idle, ItemPose run, ItemPose swing)
{
    public Texture2D Icon { get; } = icon;
    public float Scale { get; } = scale;
    public ItemPose Idle { get; } = idle;
    public ItemPose Run { get; } = run;
    public ItemPose Swing { get; } = swing;

    public static Item CreateIronBlade(Texture2D atlas)
    {
        return new Item(GetIronIcon(atlas), 1.4f, new ItemPose(10, 4, 20), new ItemPose(6, -8, -10),
            new ItemPose(12, 20, 100));
    }

    public static Item CreateIronAxe(Texture2D atlas)
    {
        return new Item(GetIronIcon(atlas), 1f, new ItemPose(3, 6, 20), new ItemPose(3, -2, -10),
            new ItemPose(8, 18, 100));
    }

    private static AtlasTexture GetIronIcon(Texture2D atlas)
    {
        return new AtlasTexture { Atlas = atlas, Region = new Rect2(0, 0, 32, 32) };
    }
}

public readonly struct ItemPose(float x, float y, float rotationDegrees)
{
    public Vector2 Position { get; } = new(x, y);
    public float RotationDegrees { get; } = rotationDegrees;
}
