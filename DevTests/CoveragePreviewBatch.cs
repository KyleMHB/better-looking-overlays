using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using RimWorldDevTests;
using Verse;

namespace BetterLookingOverlays.DevTests;

// Build Coverage Preview (Firework.BuildCoveragePreview) learns a building's range by running its placement drawing
// with a capturing prefix on DrawFieldEdges. Our prefixes run first and skip vanilla, so that capture must be let
// through. Run on its own: `run blo-coverage-preview --mods coveragepreview`.
public sealed class CoveragePreviewBatch : Batch
{
    public override string Id => "blo-coverage-preview"; // not translated
    public override int SegmentCount => 1;
    public override IReadOnlyList<PlannedCase> Plan { get; } = new[]
    {
        new PlannedCase("compat.coverage-preview-captures-a-radius-ring", Levels.Mechanical),
        new PlannedCase("compat.coverage-preview-captures-field-edges", Levels.Mechanical),
        new PlannedCase("compat.coverage-preview-leaves-normal-rings-to-us", Levels.Mechanical),
    };

    public override IEnumerable<Wait> Segment(int index, BatchContext ctx)
    {
        var map = ctx.Map;
        Kit.RemoveStartingColonists(ctx);
        Find.CameraDriver.JumpToCurrentMapLoc(map.Center);
        yield return Wait.Frames(5);

        Type startup = AccessTools.TypeByName("BuildCoveragePreview.Startup");
        var probe = startup == null ? null : AccessTools.Method(startup, "Probe");
        var others = startup == null ? null : AccessTools.Field(startup, "others");

        // A turret's ring comes through DrawRadiusRing, a trade beacon's shape through DrawFieldEdges directly.
        var targets = new (string caseId, string defName)[]
        {
            ("compat.coverage-preview-captures-a-radius-ring", "Turret_MiniTurret"),
            ("compat.coverage-preview-captures-field-edges", "OrbitalTradeBeacon"),
        };
        foreach (var (caseId, defName) in targets)
        {
            var c = ctx.Begin(caseId);
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (probe == null || others == null || def == null)
            {
                c.SetupFailed("Build Coverage Preview's Startup.Probe/others or the def " + defName + " was not found; run with --mods coveragepreview");
                continue;
            }
            OverlayProbe.ClearCache();
            probe.Invoke(null, new object[] { def, map.Center, Rot4.North, map });
            int captured = ((ICollection)others.GetValue(null)).Count;
            int used = OverlayProbe.UsedThisFrame();
            c.Observe("cellsCaptured", captured).Observe("meshesUsedThisFrame", used);
            c.Step(captured > 0, "Build Coverage Preview captured the range of " + defName + " (cells: " + captured + ")");
            c.Step(used == 0, "the mod drew nothing while the range was being captured");
            c.Conclude();
        }

        var normal = ctx.Begin("compat.coverage-preview-leaves-normal-rings-to-us");
        OverlayProbe.ClearCache();
        GenDraw.DrawRadiusRing(map.Center, 8.9f);
        int drawn = OverlayProbe.UsedThisFrame();
        normal.Observe("meshesUsedThisFrame", drawn);
        normal.Step(drawn >= 1, "outside a capture, a radius ring still goes through the mod's drawer");
        normal.Conclude();
    }
}
