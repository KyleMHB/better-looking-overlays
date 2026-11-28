using Verse;

namespace BetterLookingOverlays;

// Global settings, saved by the game's mod settings file. Each option joins as one field and one Scribe line.
// Fills are stored as 0..1 alpha. Scribe omits a value equal to its default, so the defaults here
// must stay what they were when the file was written.
// The border line pattern of zones and areas. Saved by name, so keep the names.
public enum LineStyle
{
    Solid,
    Dashed,
    LongDash,
    Dotted,
}

public class BetterLookingOverlaysSettings : ModSettings
{
    // Vanilla's zone fill is 9%.
    public const float DefaultZoneFill = 0.09f;
    // Other overlays get the zone look with the same strength.
    public const float DefaultOverlayFill = 0.09f;
    // Areas overlap each other and zones, so they need more fill to tell apart (vanilla uses 33%).
    public const float DefaultAreaFill = 0.2f;

    public float zoneFill = DefaultZoneFill;
    public float overlayFill = DefaultOverlayFill;
    public float areaFill = DefaultAreaFill;

    public LineStyle lineStyle = LineStyle.Solid;
    // Zone names drawn at each zone's top-left cell; off until the player asks.
    public bool floorLabels;

    // Rounds the convex corners of zones and areas (border, glow and fill); off until the player asks.
    public bool roundedCorners;
    public float ZoneCornerRadius => roundedCorners ? OutlineGeometry.CornerRadius : 0f;

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref roundedCorners, "roundedCorners", false);
        Scribe_Values.Look(ref floorLabels, "floorLabels", false);
        Scribe_Values.Look(ref zoneFill, "zoneFill", DefaultZoneFill);
        Scribe_Values.Look(ref overlayFill, "overlayFill", DefaultOverlayFill);
        Scribe_Values.Look(ref areaFill, "areaFill", DefaultAreaFill);
        Scribe_Values.Look(ref lineStyle, "lineStyle", LineStyle.Solid);
    }
}
