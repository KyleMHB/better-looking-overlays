using System;
using System.Collections.Generic;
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

    // Counts every settings change that rebakes the zone meshes (fill, line style, corners, patterns), so a
    // cache of what the settings looked like can compare one number.
    public static int Revision { get; private set; }

    public static void NoteSettingsChanged() => Revision++;

    // Rebuilds every zone mesh, for settings baked into them at generation (line style, corners, patterns).
    // A changed fill also needs the zones' cached material dropped.
    public static void Rebuild(bool dropMaterials = false)
    {
        NoteSettingsChanged();
        if (Current.ProgramState != ProgramState.Playing)
        {
            return;
        }
        foreach (Map map in Find.Maps)
        {
            if (dropMaterials)
            {
                foreach (Zone zone in map.zoneManager.AllZones)
                {
                    materialRef(zone) = null;
                }
            }
            map.mapDrawer.WholeMapChanged(MapMeshFlagDefOf.Zone);
        }
    }

    public static void RebuildZoneMeshes() => Rebuild();

    public static void Apply() => Rebuild(true);

    private static readonly Dictionary<Type, bool> vanillaMaterial = new Dictionary<Type, bool>();

    // A zone type from another mod that overrides CreateMaterial has its own look; leave that alone.
    public static bool UsesVanillaMaterial(Zone zone)
    {
        Type type = zone.GetType();
        if (!vanillaMaterial.TryGetValue(type, out bool vanilla))
        {
            vanilla = true;
            for (Type t = type; t != null && t != typeof(Zone); t = t.BaseType)
            {
                if (AccessTools.DeclaredMethod(t, "CreateMaterial") != null && t.Assembly != typeof(Zone).Assembly)
                {
                    vanilla = false;
                    break;
                }
            }
            vanillaMaterial[type] = vanilla;
        }
        return vanilla;
    }
}

[HarmonyPatch(typeof(Zone), "CreateMaterial")]
public static class Zone_CreateMaterial_Patch
{
    public static void Postfix(Zone __instance, ref Material __result)
    {
        // A zone type switched to vanilla keeps vanilla's own fill strength.
        if (ZoneFill.UsesVanillaMaterial(__instance) && !ZonePatterns.IsVanilla(__instance))
        {
            __result = ZoneFill.MaterialFor(__instance);
        }
    }
}
