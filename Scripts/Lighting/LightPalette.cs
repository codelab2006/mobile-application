using System;
using System.Collections.Generic;
using Godot;

namespace GameApplication;

// 每三个独立光色共用一幅 RGB 光照图。不同道具可以复用同一种光色。
public sealed class LightPalette
{
    private readonly List<Color> _colors = [];
    public int Pages => (_colors.Count + 2) / 3;

    public LightPalette(params Color[] colors)
    {
        ArgumentOutOfRangeException.ThrowIfZero(colors.Length);
        foreach (var color in colors)
        {
            if (!(color.R >= 0 && color.R <= 1 && color.G >= 0 && color.G <= 1 &&
                color.B >= 0 && color.B <= 1 && color.A == 1) || color == Colors.Black)
                throw new ArgumentException($"Invalid light color {color}", nameof(colors));
            if (!_colors.Contains(color))
                _colors.Add(color);
        }
    }

    public int IndexOf(Color color)
    {
        int index = _colors.IndexOf(color);
        return index >= 0 ? index : throw new ArgumentException($"Unregistered light color {color}", nameof(color));
    }

    public void Bind(ShaderMaterial material)
    {
        using var image = Image.CreateEmpty(_colors.Count, 1, false, Image.Format.Rgbaf);
        for (int i = 0; i < _colors.Count; i++)
            image.SetPixel(i, 0, _colors[i]);
        material.SetShaderParameter("light_colors", ImageTexture.CreateFromImage(image));
    }
}
