using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace BetterLookingOverlays;

// Vanilla's SectionLayer_Zones keeps drawing the zone fill; we only set its alpha.
public static class ZoneFill
{
    private static readonly AccessTools.FieldRef<Zone, Material> materialRef =
        AccessTools.FieldRefAccess<Zone, Material>("materialInt");

    // Vanilla's zone material is a per-colour material pooled by SolidColorMaterials, so it is replaced, not edited.
    public static Material MaterialFor(Zone zone)
    {
        Color color = zone.color;
        color.a = BetterLookingOverlaysMod.Settings.zoneFill;
        Material material = SolidColorMaterials.SimpleSolidColorMaterial(color);
        material.renderQueue = 3600;
        return material;
    }

    // Rebuilds every zone mesh, for settings baked into them at generation (the border line style).
    public static void RebuildZoneMeshes()
    {
        if (Current.ProgramState != ProgramState.Playing)
        {
            return;
        }
        foreach (Map map in Find.Maps)
        {
            map.mapDrawer.WholeMapChanged(MapMeshFlagDefOf.Zone);
        }
    }

    // Zones cache their material, so a changed fill needs it dropped and the zone meshes rebuilt.
    public static void Apply()
    {
        if (Current.ProgramState != ProgramState.Playing)
        {
            return;
        }
        foreach (Map map in Find.Maps)
        {
            foreach (Zone zone in map.zoneManager.AllZones)
            {
                materialRef(zone) = null;
            }
            map.mapDrawer.WholeMapChanged(MapMeshFlagDefOf.Zone);
        }
    }
}

[HarmonyPatch(typeof(Zone), "CreateMaterial")]
public static class Zone_CreateMaterial_Patch
{
    public static void Postfix(Zone __instance, ref Material __result)
    {
        __result = ZoneFill.MaterialFor(__instance);
    }
}
