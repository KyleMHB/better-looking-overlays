using UnityEngine;
using Verse;

namespace BetterLookingOverlays;

public enum FillPattern
{
    None,
    Diagonal,
    Crosshatch,
    Dots,
    Horizontal,
    Waves,
}

// One generated tile per pattern, so the mod ships no art. A tile covers exactly one map cell and every
// pattern repeats within it, so cells drawn with 0..1 UVs line up across neighbouring cells and zones.
[StaticConstructorOnStartup]
public static class PatternTextures
{
    private const int Size = 64;
    private const int Samples = 3;

    private static readonly Texture2D[] tiles = new Texture2D[System.Enum.GetValues(typeof(FillPattern)).Length];

    static PatternTextures()
    {
        foreach (FillPattern pattern in System.Enum.GetValues(typeof(FillPattern)))
        {
            if (pattern != FillPattern.None)
            {
                tiles[(int)pattern] = Make(pattern);
            }
        }
    }

    public static Texture2D For(FillPattern pattern) => tiles[(int)pattern];

    private static Texture2D Make(FillPattern pattern)
    {
        Texture2D tex = new Texture2D(Size, Size, TextureFormat.RGBA32, true)
        {
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Bilinear,
            name = "BLO.Pattern." + pattern,
        };
        for (int py = 0; py < Size; py++)
        {
            for (int px = 0; px < Size; px++)
            {
                // Supersampled coverage keeps thin lines smooth at the game's cell sizes.
                int hits = 0;
                for (int sy = 0; sy < Samples; sy++)
                {
                    for (int sx = 0; sx < Samples; sx++)
                    {
                        float u = (px + (sx + 0.5f) / Samples) / Size;
                        float v = (py + (sy + 0.5f) / Samples) / Size;
                        if (Covered(pattern, u, v))
                        {
                            hits++;
                        }
                    }
                }
                tex.SetPixel(px, py, new Color(1f, 1f, 1f, hits / (float)(Samples * Samples)));
            }
        }
        tex.Apply(true, true);
        return tex;
    }

    private static float Frac(float x) => x - Mathf.Floor(x);

    // Distance to the nearest whole number, so a line width is measured from its centre.
    private static float Dist(float x) => Mathf.Abs(Frac(x + 0.5f) - 0.5f);

    private static bool Covered(FillPattern pattern, float u, float v)
    {
        switch (pattern)
        {
            case FillPattern.Diagonal:
                // Two stripes per cell, running up and to the right.
                return Dist(2f * (u + v)) < 0.07f;
            case FillPattern.Crosshatch:
                return Dist(u + v) < 0.045f || Dist(u - v) < 0.045f;
            case FillPattern.Dots:
            {
                // Two by two dots per cell.
                float du = Frac(2f * u) - 0.5f;
                float dv = Frac(2f * v) - 0.5f;
                return du * du + dv * dv < 0.17f * 0.17f;
            }
            case FillPattern.Horizontal:
                return Dist(2f * v) < 0.06f;
            case FillPattern.Waves:
            {
                // Two wavy lines per cell, one full wave across the cell.
                float wave = 0.07f * Mathf.Sin(2f * Mathf.PI * u);
                return Mathf.Abs(v - 0.25f - wave) < 0.035f || Mathf.Abs(v - 0.75f - wave) < 0.035f;
            }
            default:
                return false;
        }
    }
}
