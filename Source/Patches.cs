using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace BetterLookingOverlays;

// The one common point every field-edge overlay goes through: radius rings, placement previews,
// pens, room highlights and the selected zone. Priority.First so TD Enhancement Pack's prefix on the
// same method is skipped when we draw (Harmony skips later prefixes once one returns false).
[HarmonyPatch(typeof(GenDraw), nameof(GenDraw.DrawFieldEdges),
    new[] { typeof(List<IntVec3>), typeof(Color), typeof(float?), typeof(HashSet<IntVec3>), typeof(int) })]
public static class GenDraw_DrawFieldEdges_Patch
{
    [HarmonyPriority(Priority.First)]
    public static bool Prefix(List<IntVec3> cells, Color color, float? altOffset, HashSet<IntVec3> ignoreBorderCells, int renderQueue)
    {
        // Debug overlays and other mods' opt-out scopes keep vanilla; the only caller passing
        // altOffset or ignoreBorderCells (substructure footprints) does too.
        if (VanillaOverlayOptOut.IsActive || altOffset.HasValue || ignoreBorderCells != null || cells == null)
        {
            return true;
        }
        Map map = Find.CurrentMap;
        if (map == null)
        {
            return true;
        }

        Zone selectedZone = Find.Selector.SelectedZone;
        if (selectedZone != null && selectedZone.Map == map && cells == selectedZone.Cells)
        {
            Color zoneColor = selectedZone.color;
            zoneColor.a = 1f;
            zoneColor = Color.Lerp(OverlayTextures.Mute(zoneColor), Color.white, 0.3f);
            FieldEdgeDrawer.Draw(cells, map, zoneColor, OverlayTextures.SelectedZoneWidth, OverlayTextures.Line,
                AltitudeLayer.Zone.AltitudeFor(2f), SectionLayer_ZoneBorders.RenderQueue + 1,
                cornerRadius: BetterLookingOverlaysMod.Settings.ZoneCornerRadius);
            return false;
        }

        // Vanilla's per-colour altitude jitter, so overlapping overlays of different colours keep their order.
        float y = AltitudeLayer.MetaOverlays.AltitudeFor() + Rand.ValueSeeded(color.ToOpaque().GetHashCode()) * Altitudes.AltInc / 10f;
        // Same look as an unselected zone: border, inward glow and a faint fill.
        FieldEdgeDrawer.Draw(cells, map, OverlayTextures.Mute(color), OverlayTextures.ZoneBorderWidth + OverlayTextures.ZoneGlowWidth,
            OverlayTextures.ZoneBorderGlow, y, renderQueue, BetterLookingOverlaysMod.Settings.overlayFill);
        return false;
    }
}

// Areas draw through CellBoolDrawer, not DrawFieldEdges, so they need their own takeover.
[HarmonyPatch(typeof(Area), nameof(Area.MarkForDraw))]
public static class Area_MarkForDraw_Patch
{
    [HarmonyPriority(Priority.First)]
    public static bool Prefix(Area __instance)
    {
        // Same conditions as vanilla.
        if (__instance.Map == Find.CurrentMap && !Find.ScreenshotModeHandler.Active)
        {
            AreaOutlines.Draw(__instance);
        }
        return false;
    }
}

// Vanilla dirties only the edited cell's section. A border also depends on the neighbours' zone,
// so an edit on a section edge must regenerate the section next door too.
[HarmonyPatch(typeof(Zone), nameof(Zone.AddCell))]
public static class Zone_AddCell_Patch
{
    public static void Postfix(Zone __instance, IntVec3 c)
    {
        __instance.Map?.mapDrawer.MapMeshDirty(c, MapMeshFlagDefOf.Zone, true, false);
        FloorLabels.Invalidate(__instance);
    }
}

// Prefix rather than postfix: removing the last cell deregisters the zone, which drops its map.
[HarmonyPatch(typeof(Zone), nameof(Zone.RemoveCell))]
public static class Zone_RemoveCell_Patch
{
    public static void Prefix(Zone __instance, IntVec3 c)
    {
        __instance.Map?.mapDrawer.MapMeshDirty(c, MapMeshFlagDefOf.Zone, true, false);
        FloorLabels.Invalidate(__instance);
    }
}
