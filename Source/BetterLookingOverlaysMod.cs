using HarmonyLib;
using UnityEngine;
using Verse;

namespace BetterLookingOverlays;

public class BetterLookingOverlaysMod : Mod
{
    public const string HarmonyId = "kylemhb.betterlookingoverlays";

    private const float MaxFill = 0.6f;

    public static BetterLookingOverlaysSettings Settings { get; private set; }

    public BetterLookingOverlaysMod(ModContentPack content) : base(content)
    {
        Settings = GetSettings<BetterLookingOverlaysSettings>();
        new Harmony(HarmonyId).PatchAll(typeof(BetterLookingOverlaysMod).Assembly);
    }

    public override string SettingsCategory() => "BetterLookingOverlays_SettingsCategory".Translate();

    // Temporary plain window; the final layout replaces it.
    public override void DoSettingsWindowContents(Rect inRect)
    {
        Listing_Standard listing = new Listing_Standard();
        listing.Begin(inRect);

        float zone = FillSlider(listing, "BetterLookingOverlays_ZoneFill", Settings.zoneFill);
        if (zone != Settings.zoneFill)
        {
            Settings.zoneFill = zone;
            ZoneFill.Apply();
        }

        // Fills are read when drawing, so these two need nothing rebuilt.
        Settings.overlayFill = FillSlider(listing, "BetterLookingOverlays_OverlayFill", Settings.overlayFill);
        Settings.areaFill = FillSlider(listing, "BetterLookingOverlays_AreaFill", Settings.areaFill);

        LineStyleRows(listing);
        DoRoundedCornersRow(listing);
        ZonePatterns.DoSettings(listing);
        DoFloorLabelsRow(listing);

        listing.End();
    }

    // Zone borders bake their texture into the section meshes, so a changed style rebuilds them.
    // Areas read the style each frame.
    private static void LineStyleRows(Listing_Standard listing)
    {
        listing.Gap();
        listing.Label("BetterLookingOverlays_LineStyle".Translate());
        foreach (LineStyle style in System.Enum.GetValues(typeof(LineStyle)))
        {
            if (listing.RadioButton(("BetterLookingOverlays_LineStyle_" + style).Translate(), Settings.lineStyle == style)
                && Settings.lineStyle != style)
            {
                Settings.lineStyle = style;
                ZoneFill.RebuildZoneMeshes();
            }
        }
    }

    // Zone meshes bake the corner shape in, so a changed setting rebuilds them. Areas read it each frame.
    private static void DoRoundedCornersRow(Listing_Standard listing)
    {
        bool rounded = Settings.roundedCorners;
        listing.CheckboxLabeled("BetterLookingOverlays_RoundedCorners".Translate(), ref rounded,
            "BetterLookingOverlays_RoundedCornersTip".Translate());
        if (rounded != Settings.roundedCorners)
        {
            Settings.roundedCorners = rounded;
            ZoneFill.RebuildZoneMeshes();
        }
    }

    private static void DoFloorLabelsRow(Listing_Standard listing)
    {
        listing.CheckboxLabeled("BetterLookingOverlays_FloorLabels".Translate(), ref Settings.floorLabels,
            "BetterLookingOverlays_FloorLabelsTip".Translate());
        // Nothing is switched off automatically; the player decides.
        if (ModsConfig.IsActive("falconne.LabelsOnFloor"))
        {
            listing.Label("BetterLookingOverlays_FloorLabelsConflict".Translate());
        }
    }

    private static float FillSlider(Listing_Standard listing, string key, float value)
    {
        listing.Label(key.Translate() + ": " + Mathf.RoundToInt(value * 100f) + "%");
        // Whole percents, so the label and the stored value agree.
        return Mathf.Round(listing.Slider(value, 0f, MaxFill) * 100f) / 100f;
    }
}
