using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorldDevTests;
using UnityEngine;
using Verse;

namespace BetterLookingOverlays.DevTests;

// The mod's seven Harmony patch classes are attached, in the order the spec needs, and a radius ring reaches the mod's
// field-edge prefix. Mechanical: it proves the patches are on, not that they draw well (the look batch does that).
public sealed class PatchesBatch : Batch
{
    private const string Owner = BetterLookingOverlaysMod.HarmonyId;
    private static readonly Type[] FieldEdgeArgs = { typeof(List<IntVec3>), typeof(Color), typeof(float?), typeof(HashSet<IntVec3>), typeof(int) };

    public override string Id => "blo-patches"; // not translated
    public override int SegmentCount => 1;
    public override IReadOnlyList<PlannedCase> Plan { get; } = new[]
    {
        new PlannedCase("patches.applied", Levels.Mechanical),
        new PlannedCase("patches.field-edge-prefix-runs-first", Levels.Mechanical),
        new PlannedCase("patches.radius-ring-reaches-the-prefix", Levels.Mechanical),
        new PlannedCase("patches.debug-overlays-keep-vanilla", Levels.Mechanical),
    };

    public override IEnumerable<Wait> Segment(int index, BatchContext ctx)
    {
        var map = ctx.Map;
        Kit.RemoveStartingColonists(ctx);
        Find.CameraDriver.JumpToCurrentMapLoc(map.Center);
        yield return Wait.Frames(5);

        // ---- Every patch method attached, with the minimum the game version allows. -------------------------------------
        var counts = Kit.PatchCounts(Owner);
        int debugTargets = DebugOverlays_KeepVanilla_Patch.TargetMethods().Count();
        var minimums = new (string method, int min)[]
        {
            ("BetterLookingOverlays.GenDraw_DrawFieldEdges_Patch.Prefix", 1),
            ("BetterLookingOverlays.Area_MarkForDraw_Patch.Prefix", 1),
            ("BetterLookingOverlays.Zone_AddCell_Patch.Postfix", 1),
            ("BetterLookingOverlays.Zone_RemoveCell_Patch.Prefix", 1),
            ("BetterLookingOverlays.Zone_CreateMaterial_Patch.Postfix", 1),
            ("BetterLookingOverlays.ThingOverlays_ThingOverlaysOnGUI_Patch.Prefix", 1),
            ("BetterLookingOverlays.RoundedZoneFill_Patch.Prefix", 1),
            // One prefix and one finalizer on each debug overlay method the game has.
            ("BetterLookingOverlays.DebugOverlays_KeepVanilla_Patch.Prefix", Math.Max(1, debugTargets)),
            ("BetterLookingOverlays.DebugOverlays_KeepVanilla_Patch.Finalizer", Math.Max(1, debugTargets)),
        };
        var applied = ctx.Begin("patches.applied");
        foreach (var (method, min) in minimums)
        {
            counts.TryGetValue(method, out int n);
            applied.Observe(method.Replace("BetterLookingOverlays.", ""), n);
            applied.Step(n >= min, $"{method.Replace("BetterLookingOverlays.", "")} is attached to {min}+ method(s) (found {n})"); // not translated
        }
        applied.Observe("debugOverlayMethodsFound", debugTargets);
        applied.Step(debugTargets >= 4, $"at least 4 of the 5 debug overlay methods exist in this game (found {debugTargets})"); // not translated
        applied.Conclude();

        // ---- The prefix on the single common point goes first, so a TD Enhancement Pack prefix is skipped. ---------------
        var edgeCase = ctx.Begin("patches.field-edge-prefix-runs-first");
        var drawFieldEdges = AccessTools.Method(typeof(GenDraw), nameof(GenDraw.DrawFieldEdges), FieldEdgeArgs);
        if (drawFieldEdges == null) edgeCase.SetupFailed("GenDraw.DrawFieldEdges with five arguments not found");
        else
        {
            var info = Harmony.GetPatchInfo(drawFieldEdges);
            var first = info?.Prefixes.OrderByDescending(p => p.priority).ThenBy(p => p.index).FirstOrDefault();
            edgeCase.Observe("firstPrefixOwner", first?.owner ?? "none").Observe("firstPrefixPriority", first?.priority ?? -1);
            edgeCase.Step(first != null && first.owner == Owner, "our prefix on DrawFieldEdges runs before every other mod's");
            edgeCase.Step(first != null && first.priority == Priority.First, "its priority is Priority.First");
            edgeCase.Conclude();
        }

        // ---- DrawRadiusRing: our own Priority.First prefix on the 4-argument overload draws the ring. --------------------
        var ring = ctx.Begin("patches.radius-ring-reaches-the-prefix");
        var drawRing = AccessTools.Method(typeof(GenDraw), nameof(GenDraw.DrawRadiusRing),
            new[] { typeof(IntVec3), typeof(float), typeof(Color), typeof(Func<IntVec3, bool>) });
        var ringFirst = Harmony.GetPatchInfo(drawRing)?.Prefixes.OrderByDescending(p => p.priority).ThenBy(p => p.index).FirstOrDefault();
        ring.Observe("firstRingPrefixOwner", ringFirst?.owner ?? "none").Observe("firstRingPrefixPriority", ringFirst?.priority ?? -1);
        ring.Step(ringFirst != null && ringFirst.owner == Owner && ringFirst.priority == Priority.First,
            "our Priority.First prefix on the 4-argument GenDraw.DrawRadiusRing runs before every other mod's"); // not translated
        OverlayProbe.ClearCache();
        // A ring radius no other case uses, so a cache entry used this frame can only come from this call.
        GenDraw.DrawRadiusRing(map.Center, 7.9f);
        int used = OverlayProbe.UsedThisFrame();
        ring.Observe("meshesUsedThisFrame", used).Observe("cachedMeshes", OverlayProbe.CachedMeshes);
        ring.Step(used >= 1, "drawing one radius ring put a mesh through the mod's drawer");
        ring.Conclude();

        // ---- A debug overlay runs vanilla's strips and leaves the opt-out scope balanced. -----------------------------------
        var debug = ctx.Begin("patches.debug-overlays-keep-vanilla");
        bool optOutBefore = VanillaOverlayOptOut.IsActive;
        bool trav = DebugViewSettings.drawRegionTraversal, regions = DebugViewSettings.drawRegions;
        OverlayProbe.ClearCache();
        DebugViewSettings.drawRegionTraversal = true;
        DebugViewSettings.drawRegions = true;
        yield return Wait.Frames(5);
        int drawn = OverlayProbe.UsedThisFrame(within: 3);
        bool optOutAfter = VanillaOverlayOptOut.IsActive;
        DebugViewSettings.drawRegionTraversal = trav;
        DebugViewSettings.drawRegions = regions;
        debug.Observe("meshesUsedByRegionDebug", drawn).Observe("optOutBefore", optOutBefore).Observe("optOutAfter", optOutAfter);
        debug.Step(drawn == 0, "region debug overlays drew no mesh through the mod's drawer");
        debug.Step(!optOutBefore && !optOutAfter, "the vanilla opt-out scope is closed again after the debug overlays drew");
        debug.Conclude();
    }
}
