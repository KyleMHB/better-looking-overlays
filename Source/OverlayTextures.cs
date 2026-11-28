using UnityEngine;
using Verse;

namespace BetterLookingOverlays;

// Strip profiles, generated so the mod ships no art. V runs across the strip: 0 at the cell edge, 1 at the inner end.
[StaticConstructorOnStartup]
public static class OverlayTextures
{
    // Unselected zones: a thin solid border, then a glow fading inward.
    public const float ZoneBorderWidth = 0.04f;
    public const float ZoneGlowWidth = 0.6f;
    public static readonly Texture2D ZoneBorderGlow = MakeProfile(ZoneBorderWidth / (ZoneBorderWidth + ZoneGlowWidth), 0.7f, 0.22f);

    // Pulls a colour toward its own grey and darkens it, so outlines sit in the game's palette instead of glowing neon.
    public static Color Mute(Color c)
    {
        float grey = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
        Color muted = Color.Lerp(c, new Color(grey, grey, grey, c.a), 0.35f) * 0.85f;
        muted.a = c.a;
        return muted;
    }

    // Other overlays get the zone look too, with vanilla's zone fill strength.
    public const float OverlayFillAlpha = 0.09f;

    // Areas overlap each other and zones, so they need more fill to tell apart (vanilla uses 0.33).
    public const float AreaFillAlpha = 0.2f;

    // Selected zones and every other overlay: a solid line with a soft inner edge.
    public const float SelectedZoneWidth = 0.08f;
    public const float OverlayLineWidth = 0.06f;
    public static readonly Texture2D Line = MakeProfile(0.7f, 1f, 0f);

    private const int Rows = 128;

    private static Texture2D MakeProfile(float solidFraction, float solidAlpha, float glowAlpha)
    {
        Texture2D tex = new Texture2D(2, Rows, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            name = "BLO.Profile",
        };
        for (int row = 0; row < Rows; row++)
        {
            float v = (row + 0.5f) / Rows;
            float alpha;
            if (v < solidFraction)
            {
                alpha = solidAlpha;
            }
            else
            {
                float t = (v - solidFraction) / (1f - solidFraction);
                // A line with no glow still gets a short soft fade so its inner edge is not aliased.
                float start = glowAlpha > 0f ? glowAlpha : solidAlpha;
                alpha = start * Mathf.Pow(1f - t, 1.5f);
            }
            Color c = new Color(1f, 1f, 1f, alpha);
            tex.SetPixel(0, row, c);
            tex.SetPixel(1, row, c);
        }
        tex.Apply(false, true);
        return tex;
    }
}
