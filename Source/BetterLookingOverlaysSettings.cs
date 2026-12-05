using System.Collections.Generic;
using Verse;

namespace BetterLookingOverlays;

// The border line pattern of zones and areas. Saved by name, so keep the names.
public enum LineStyle
{
    Solid,
    Dashed,
    LongDash,
    Dotted,
}

// When zone names are drawn. Saved by name, so keep the names.
public enum ZoneNameMode
{
    Off,
    Always,
    OnHover,
}

// Global settings, saved by the game's mod settings file. Each option joins as one field and one Scribe line.
// Fills are stored as 0..1 alpha. Scribe omits a value equal to its default, so the defaults here
// must stay what they were when the file was written.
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
    public ZoneNameMode zoneNames = ZoneNameMode.Off;

    // Rounds the convex corners of zones and areas (border, glow and fill); off until the player asks.
    public bool roundedCorners;
    public float ZoneCornerRadius => roundedCorners ? OutlineGeometry.CornerRadius : 0f;

    // Fill patterns: off by default. Choices are pattern names keyed by zone or area class full name; a missing key means the type's default.
    public bool fillPatterns;
    public Dictionary<string, string> zonePatterns = new Dictionary<string, string>();
    // The selected zone's pattern brightens with its line; off until the player asks.
    public bool highlightSelectedPattern;
    // Zone type keys (as in zonePatterns) drawn as vanilla does: vanilla fill and selection strips, no border or pattern.
    public List<string> vanillaZoneTypes = new List<string>();

    // Back to the shipped look: every option off or at its default, and every type on its default pattern.
    public void ResetToDefaults()
    {
        zoneFill = DefaultZoneFill;
        overlayFill = DefaultOverlayFill;
        areaFill = DefaultAreaFill;
        lineStyle = LineStyle.Solid;
        roundedCorners = false;
        fillPatterns = false;
        highlightSelectedPattern = false;
        zoneNames = ZoneNameMode.Off;
        zonePatterns = new Dictionary<string, string>();
        vanillaZoneTypes = new List<string>();
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref roundedCorners, "roundedCorners", false);
        Scribe_Values.Look(ref zoneNames, "zoneNames", ZoneNameMode.Off);
        // Up to 0.1.5 this was a checkbox saved as floorLabels. It is read once and never written again,
        // so choosing Off later is not undone by the old key.
        if (Scribe.mode == LoadSaveMode.LoadingVars)
        {
            bool legacyFloorLabels = false;
            Scribe_Values.Look(ref legacyFloorLabels, "floorLabels", false);
            if (legacyFloorLabels && zoneNames == ZoneNameMode.Off)
            {
                zoneNames = ZoneNameMode.Always;
            }
        }
        Scribe_Values.Look(ref fillPatterns, "fillPatterns", false);
        Scribe_Values.Look(ref highlightSelectedPattern, "highlightSelectedPattern", false);
        Scribe_Collections.Look(ref zonePatterns, "zonePatterns", LookMode.Value, LookMode.Value);
        if (Scribe.mode == LoadSaveMode.PostLoadInit && zonePatterns == null)
        {
            zonePatterns = new Dictionary<string, string>();
        }
        Scribe_Collections.Look(ref vanillaZoneTypes, "vanillaZoneTypes", LookMode.Value);
        if (Scribe.mode == LoadSaveMode.PostLoadInit && vanillaZoneTypes == null)
        {
            vanillaZoneTypes = new List<string>();
        }
        Scribe_Values.Look(ref zoneFill, "zoneFill", DefaultZoneFill);
        Scribe_Values.Look(ref overlayFill, "overlayFill", DefaultOverlayFill);
        Scribe_Values.Look(ref areaFill, "areaFill", DefaultAreaFill);
        Scribe_Values.Look(ref lineStyle, "lineStyle", LineStyle.Solid);
    }
}
