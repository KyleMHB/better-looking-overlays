using System.Collections.Generic;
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

    private const float PreviewWidth = 340f;
    private const float ColumnGap = 16f;
    private const float ScrollBarWidth = 16f;

    private Vector2 optionsScroll;
    // The zone fill was changed and the zone meshes still need rebuilding.
    private bool zoneFillPending;
    // Measured while drawing; the first frame's guess is replaced by the real height right away.
    private float optionsHeight = 900f;

    // One scrolling options column with the live preview pinned beside it.
    public override void DoSettingsWindowContents(Rect inRect)
    {
        float previewWidth = Mathf.Min(PreviewWidth, inRect.width * 0.45f);
        Rect options = new Rect(inRect.x, inRect.y, inRect.width - previewWidth - ColumnGap, inRect.height);
        Rect preview = new Rect(inRect.xMax - previewWidth, inRect.y,
            previewWidth, Mathf.Min(inRect.height, previewWidth * SettingsPreview.SceneHeight / SettingsPreview.SceneWidth));

        Rect view = new Rect(0f, 0f, options.width - ScrollBarWidth, optionsHeight);
        Widgets.BeginScrollView(options, ref optionsScroll, view);
        // The view's height is last frame's content height, so rows added this frame (patterns switched on) would
        // otherwise spill into a second column outside the scroll view and leave the visible column empty.
        Listing_Standard listing = new Listing_Standard { maxOneColumn = true };
        listing.Begin(view);

        // TD Enhancement Pack - Continued prefixes the same drawing method. Ours runs first and skips it,
        // so its settings are left alone and only mentioned.
        if (ModsConfig.IsActive("MemeGoddess.TDPack"))
        {
            listing.Label("BetterLookingOverlays_TdPackNote".Translate());
            listing.Gap();
        }

        Section(listing, "BetterLookingOverlays_SectionOutline");
        LineStyleRows(listing);
        DoRoundedCornersRow(listing);
        listing.Gap();
        float zone = FillSlider(listing, "BetterLookingOverlays_ZoneFill", Settings.zoneFill);
        if (zone != Settings.zoneFill)
        {
            Settings.zoneFill = zone;
            zoneFillPending = true;
        }
        // Rebuilding every zone mesh per drag step is wasteful, so it waits for the mouse button to come up.
        if (zoneFillPending && !Input.GetMouseButton(0))
        {
            zoneFillPending = false;
            ZoneFill.Apply();
        }
        // Fills are read when drawing, so these two need nothing rebuilt.
        Settings.overlayFill = FillSlider(listing, "BetterLookingOverlays_OverlayFill", Settings.overlayFill);
        Settings.areaFill = FillSlider(listing, "BetterLookingOverlays_AreaFill", Settings.areaFill);

        Section(listing, "BetterLookingOverlays_SectionZoneExtras");
        ZonePatterns.DoSettings(listing);
        listing.Gap();
        DoFloorLabelsRow(listing);

        listing.GapLine();
        if (listing.ButtonText("BetterLookingOverlays_ResetToDefaults".Translate()))
        {
            // No confirmation: every value is one click away again.
            Settings.ResetToDefaults();
            zoneFillPending = false;
            ZoneFill.Apply();
        }

        optionsHeight = listing.CurHeight;
        listing.End();
        Widgets.EndScrollView();

        SettingsPreview.DoPreview(preview);
    }

    // The window's close handler: the preview's camera, render texture and meshes are only needed while it is open.
    public override void WriteSettings()
    {
        base.WriteSettings();
        if (zoneFillPending)
        {
            zoneFillPending = false;
            ZoneFill.Apply();
        }
        SettingsPreview.Free();
    }

    private static void Section(Listing_Standard listing, string key)
    {
        listing.Gap();
        Text.Font = GameFont.Medium;
        listing.Label(key.Translate());
        Text.Font = GameFont.Small;
        listing.GapLine(6f);
    }

    // Zone borders bake their texture into the section meshes, so a changed style rebuilds them.
    // Areas read the style each frame.
    private static void LineStyleRows(Listing_Standard listing)
    {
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
        Rect row = listing.GetRect(28f);
        Rect button = new Rect(row.xMax - ZoneNamesButtonWidth, row.y, ZoneNamesButtonWidth, row.height);
        Widgets.Label(new Rect(row.x, row.y, row.width - ZoneNamesButtonWidth - 8f, row.height), "BetterLookingOverlays_FloorLabels".Translate());
        TooltipHandler.TipRegion(row, "BetterLookingOverlays_FloorLabelsTip".Translate());
        if (Widgets.ButtonText(button, ZoneNamesLabel(Settings.zoneNames)))
        {
            List<FloatMenuOption> options = new List<FloatMenuOption>();
            foreach (ZoneNameMode mode in System.Enum.GetValues(typeof(ZoneNameMode)))
            {
                ZoneNameMode chosen = mode;
                options.Add(new FloatMenuOption(ZoneNamesLabel(chosen), () => Settings.zoneNames = chosen));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }
        // Nothing is switched off automatically; the player decides.
        if (ModsConfig.IsActive("falconne.LabelsOnFloor"))
        {
            listing.Label("BetterLookingOverlays_FloorLabelsConflict".Translate());
        }
    }

    private const float ZoneNamesButtonWidth = 140f;

    private static string ZoneNamesLabel(ZoneNameMode mode) => ("BetterLookingOverlays_ZoneNames_" + mode).Translate();

    private static float FillSlider(Listing_Standard listing, string key, float value)
    {
        listing.Label(key.Translate(Mathf.RoundToInt(value * 100f)));
        // Whole percents, so the label and the stored value agree.
        return Mathf.Round(listing.Slider(value, 0f, MaxFill) * 100f) / 100f;
    }
}
