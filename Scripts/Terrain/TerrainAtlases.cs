using System;
using System.Collections.Generic;
using Godot;

namespace GameApplication;

public sealed class TerrainAtlases
{
    private readonly int _tileSize = 48;
    private readonly Texture2D[] _textures;

    public TerrainAtlases(Texture2D sbg, Texture2D bg, Texture2D fg)
    {
        _textures = [sbg, bg, fg];
        Validate();
    }

    public Texture2D this[TerrainAtlas atlas] => _textures[(int)atlas];

    public Rect2I Region(TerrainMaterial material) =>
        new(material.Index * _tileSize, 0, _tileSize, _tileSize);

    private void Validate()
    {
        ValidateLayer<UnitSBG>(TerrainMaterials.Get);
        ValidateLayer<UnitBG>(TerrainMaterials.Get);
        ValidateLayer<UnitFG>(TerrainMaterials.Get);
    }

    private void ValidateLayer<T>(Func<T, TerrainMaterial> get) where T : struct, Enum
    {
        foreach (var value in Enum.GetValues<T>())
        {
            if (EqualityComparer<T>.Default.Equals(value, default))
                continue;

            var material = get(value);
            if (!material.IsDefined)
                throw new InvalidOperationException($"Undefined material {typeof(T).Name}.{value}");

            var texture = this[material.Atlas];
            if (!TextureValidation.IsValid(texture))
                throw new InvalidOperationException($"Missing or invalid terrain atlas {material.Atlas} for {value}");
            var region = Region(material);
            using var image = texture.GetImage();
            if (image == null || !new Rect2I(Vector2I.Zero, image.GetSize()).Encloses(region))
                throw new InvalidOperationException($"Missing tile {value} in {texture.ResourcePath}");

            using var tile = image.GetRegion(region);
            if (!tile.GetUsedRect().HasArea())
                throw new InvalidOperationException($"Transparent tile {value} in {texture.ResourcePath}");
        }
    }
}
