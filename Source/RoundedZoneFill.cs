using System;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace BetterLookingOverlays;

// A translucent square fill cannot be trimmed after the fact, so with rounded corners vanilla's zone fill is
// switched off and SectionLayer_ZoneBorders draws the rounded fill itself, with the same material.
[HarmonyPatch]
public static class RoundedZoneFill_Patch
{
    private static readonly Type layerType = AccessTools.TypeByName("Verse.SectionLayer_Zones");

    private static readonly Action<SectionLayer, MeshParts> clearSubMeshes =
        AccessTools.MethodDelegate<Action<SectionLayer, MeshParts>>(AccessTools.Method(typeof(SectionLayer), "ClearSubMeshes"));

    // The class is internal, so it is looked up by name; if a game version moves it, the fill just stays vanilla.
    public static bool Prepare() => layerType != null;

    public static MethodBase TargetMethod() => AccessTools.Method(layerType, "Regenerate");

    [HarmonyPriority(Priority.First)]
    public static bool Prefix(SectionLayer __instance)
    {
        if (BetterLookingOverlaysMod.Settings.ZoneCornerRadius <= 0f)
        {
            return true;
        }
        // Drop any square fill built while the setting was off.
        clearSubMeshes(__instance, MeshParts.All);
        return false;
    }
}
