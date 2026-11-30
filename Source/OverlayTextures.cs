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
    private const float ZoneBorderFraction = ZoneBorderWidth / (ZoneBorderWidth + ZoneGlowWidth);
    public static readonly Texture2D ZoneBorderGlow = MakeProfile(ZoneBorderFraction, 0.7f, 0.22f, LineStyle.Solid);

    // Zone and area borders in the player's line style. Overlays and the selected zone keep their solid textures.
    private static readonly Texture2D[] zoneBorderByStyle =
    {
        ZoneBorderGlow,
        MakeProfile(ZoneBorderFraction, 0.7f, 0.22f, LineStyle.Dashed),
        MakeProfile(ZoneBorderFraction, 0.7f, 0.22f, LineStyle.LongDash),
        MakeProfile(ZoneBorderFraction, 0.7f, 0.22f, LineStyle.Dotted),
    };

    public static Texture2D ZoneBorderFor(LineStyle style) => zoneBorderByStyle[(int)style];

    // U runs 0 to 1 along one cell side and each pattern is mirror-symmetric about the side's middle, so a dash
    // always reaches both cell corners. Returns 1 where the border line is drawn.
    // Dotted puts a dot on every quarter, corners included: along a straight run that is 4 dots per cell,
    // and each corner gets one dot made of two half dots from its two sides.
    private const float DashedGap = 0.35f;
    private const float LongDashGap = 0.2f;
    private const float DotWidth = 0.08f;

    private static float PatternMask(LineStyle style, float u)
    {
        switch (style)
        {
            case LineStyle.Dashed:
                return Mathf.Abs(u - 0.5f) < DashedGap / 2f ? 0f : 1f;
            case LineStyle.LongDash:
                return Mathf.Abs(u - 0.5f) < LongDashGap / 2f ? 0f : 1f;
            case LineStyle.Dotted:
                return Mathf.Abs(u * 4f - Mathf.Round(u * 4f)) / 4f <= DotWidth / 2f ? 1f : 0f;
            default:
                return 1f;
        }
    }

    // Pulls a colour toward its own grey and darkens it, so outlines sit in the game's palette instead of glowing neon.
    public static Color Mute(Color c)
    {
        float grey = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
        Color muted = Color.Lerp(c, new Color(grey, grey, grey, c.a), 0.35f) * 0.85f;
        muted.a = c.a;
        return muted;
    }

    // The selected zone's line: its muted colour at full strength, lightened.
    public static Color SelectedLineColor(Color zoneColor)
    {
        zoneColor.a = 1f;
        return Color.Lerp(Mute(zoneColor), Color.white, 0.3f);
    }

    // Selected zones: a solid line with a bright glow fading inward, so the selection stands out as clearly as
    // vanilla's white strips while keeping the zone's colour.
    public const float SelectedZoneWidth = 0.08f;
    public const float SelectedGlowWidth = 0.5f;
    public const float SelectedZoneDepth = SelectedZoneWidth + SelectedGlowWidth;
    public static readonly Texture2D SelectedLineGlow = MakeProfile(SelectedZoneWidth / SelectedZoneDepth, 1f, 0.5f, LineStyle.Solid);

    // A plain solid line with a soft inner edge.
    public static readonly Texture2D Line = MakeProfile(0.7f, 1f, 0f, LineStyle.Solid);

    private const int Rows = 128;

    // Columns along U. A solid line needs only two; a pattern needs enough for crisp gap edges and dot sides.
    private const int PatternColumns = 256;

    // The pattern masks only the solid border rows (V below solidFraction), so the glow stays continuous.
    private static Texture2D MakeProfile(float solidFraction, float solidAlpha, float glowAlpha, LineStyle style)
    {
        int columns = style == LineStyle.Solid ? 2 : PatternColumns;
        Texture2D tex = new Texture2D(columns, Rows, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            name = "BLO.Profile." + style,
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
            for (int col = 0; col < columns; col++)
            {
                float a = alpha;
                if (style != LineStyle.Solid && v < solidFraction)
                {
                    a *= PatternMask(style, (col + 0.5f) / columns);
                }
                tex.SetPixel(col, row, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply(false, true);
        return tex;
    }
}
