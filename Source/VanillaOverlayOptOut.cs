using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace BetterLookingOverlays;

/// <summary>
/// Lets code keep vanilla's soft edge strips for the field-edge overlays it draws. While any scope is open,
/// <c>GenDraw.DrawFieldEdges</c> is left to vanilla (and to any other mod patching it).
/// Other mods can call this without a compile-time reference, for example through reflection on
/// <c>BetterLookingOverlays.VanillaOverlayOptOut.Begin</c>, and must dispose the scope on the same thread.
/// </summary>
public static class VanillaOverlayOptOut
{
    private static int depth;

    // Build Coverage Preview learns a building's range by running its placement drawing with a capturing prefix on
    // DrawFieldEdges. Our prefixes run first and skip vanilla, so that capture would come back empty and its
    // preview would never show. While it captures, everything is left to vanilla and to its prefix.
    private static readonly AccessTools.FieldRef<bool> coveragePreviewCapturing = FindCoveragePreviewFlag();

    private static AccessTools.FieldRef<bool> FindCoveragePreviewFlag()
    {
        FieldInfo field = AccessTools.TypeByName("BuildCoveragePreview.Startup")?.GetField("capturing", AccessTools.all);
        return field != null && field.IsStatic && field.FieldType == typeof(bool)
            ? AccessTools.StaticFieldRefAccess<bool>(field)
            : null;
    }

    /// <summary>True while at least one scope is open, or another mod is capturing the overlays it asks for.</summary>
    public static bool IsActive => depth > 0 || (coveragePreviewCapturing != null && coveragePreviewCapturing());

    /// <summary>
    /// Opens a scope. Wrap the drawing calls in <c>using (VanillaOverlayOptOut.Begin()) { ... }</c> so the
    /// scope is closed even when the drawing throws. Scopes nest.
    /// </summary>
    public static Scope Begin()
    {
        Enter();
        return new Scope { open = true };
    }

    public struct Scope : IDisposable
    {
        internal bool open;

        // Closes the scope once; a default Scope, or a second Dispose, changes nothing.
        public void Dispose()
        {
            if (open)
            {
                open = false;
                Exit();
            }
        }
    }

    internal static void Enter() => depth++;

    internal static void Exit()
    {
        if (depth > 0)
        {
            depth--;
        }
    }
}

// The five debug overlays that go through DrawFieldEdges keep vanilla's strips. They are patched by name
// so a method missing from one game version is skipped instead of failing the whole patch set.
[HarmonyPatch]
public static class DebugOverlays_KeepVanilla_Patch
{
    private static readonly (string type, string method)[] Targets =
    {
        ("Verse.Region", "DebugDraw"),
        ("Verse.Region", "DebugDrawMouseover"),
        ("Verse.GenSight", "DebugDrawFOVSymmetry_Update"),
        ("Verse.AI.PawnDuty", "DrawDebug"),
        ("RimWorld.CompGrowsFleshmassTendrils", "DrawDebug"),
    };

    public static IEnumerable<MethodBase> TargetMethods()
    {
        foreach ((string typeName, string methodName) in Targets)
        {
            Type type = AccessTools.TypeByName(typeName);
            if (type == null)
            {
                continue;
            }
            foreach (MethodInfo method in AccessTools.GetDeclaredMethods(type).Where(m => m.Name == methodName && !m.IsAbstract))
            {
                yield return method;
            }
        }
    }

    [HarmonyPriority(Priority.First)]
    public static void Prefix(ref bool __state)
    {
        VanillaOverlayOptOut.Enter();
        __state = true;
    }

    // A finalizer runs even when the draw method throws; __state keeps the count right if another
    // mod's prefix skipped ours.
    public static void Finalizer(bool __state)
    {
        if (__state)
        {
            VanillaOverlayOptOut.Exit();
        }
    }
}
