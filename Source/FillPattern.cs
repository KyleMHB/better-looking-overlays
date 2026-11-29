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
    Vertical,
    Grid,
    Zigzag,
    Bricks,
    Rings,
    Crosses,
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
            case FillPattern.Vertical:
                return Dist(2f * u) < 0.06f;
            case FillPattern.Grid:
                // Lines at the quarter marks, so none of them sits on the cell edge under the zone border.
                return Dist(2f * u - 0.5f) < 0.045f || Dist(2f * v - 0.5f) < 0.045f;
            case FillPattern.Zigzag:
            {
                // Two zigzag lines per cell, one peak across the cell; Dist(u) is a triangle wave that tiles.
                float offset = 0.1f * (4f * Dist(u) - 1f);
                return Dist(2f * (v - offset) - 0.5f) < 0.07f;
            }
            case FillPattern.Bricks:
            {
                // Two courses per cell, each offset half a brick from the one below.
                if (Dist(2f * v) < 0.045f)
                {
                    return true;
                }
                float course = Mathf.Floor(2f * v);
                return Dist(u + 0.5f * course) < 0.0225f;
            }
            case FillPattern.Rings:
            {
                float du = u - 0.5f;
                float dv = v - 0.5f;
                return Mathf.Abs(Mathf.Sqrt(du * du + dv * dv) - 0.3f) < 0.035f;
            }
            case FillPattern.Crosses:
            {
                // Two by two plus signs per cell, on the same centres as the dots.
                float du = Mathf.Abs(Frac(2f * u) - 0.5f);
                float dv = Mathf.Abs(Frac(2f * v) - 0.5f);
                return (du < 0.06f && dv < 0.24f) || (dv < 0.06f && du < 0.24f);
            }
            default:
                return false;
        }
    }
}
