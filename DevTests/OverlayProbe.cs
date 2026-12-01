using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using RimWorldDevTests;
using UnityEngine;
using Verse;

namespace BetterLookingOverlays.DevTests;

// Reads the mod's private draw state by reflection, so a case can tell that an overlay went through the mod's drawer rather
// than through vanilla's strips, and takes the numbered screenshots the user judges by eye.
internal static class OverlayProbe
{
    private static readonly Type entryType = AccessTools.Inner(typeof(FieldEdgeDrawer), "Entry");
    private static readonly IDictionary cache = (IDictionary)AccessTools.Field(typeof(FieldEdgeDrawer), "cache").GetValue(null);
    private static readonly AccessTools.FieldRef<object, int> lastUsedFrame = AccessTools.FieldRefAccess<int>(entryType, "lastUsedFrame");
    private static readonly AccessTools.FieldRef<object, Mesh> meshRef = AccessTools.FieldRefAccess<Mesh>(entryType, "mesh");
    private static readonly AccessTools.FieldRef<object, Mesh> fillRef = AccessTools.FieldRefAccess<Mesh>(entryType, "fill");

    public static int CachedMeshes => cache.Count;

    // Cached meshes drawn this frame, or within the last `within` frames: a map draw may run after the case's own step.
    public static int UsedThisFrame(int within = 0)
    {
        int frame = Time.frameCount, n = 0;
        foreach (object entry in cache.Values) if (lastUsedFrame(entry) >= frame - within) n++;
        return n;
    }

    // Forces the next draw of any shape to build its mesh again, for timing a rebuild.
    public static void ClearCache()
    {
        foreach (object entry in cache.Values)
        {
            if (meshRef(entry) != null) UnityEngine.Object.Destroy(meshRef(entry));
            if (fillRef(entry) != null) UnityEngine.Object.Destroy(fillRef(entry));
        }
        cache.Clear();
    }

    // The largest vertex count of any cached outline or fill mesh, and whether one of them needed 32-bit indices.
    public static (int maxVertices, bool uint32) LargestMesh()
    {
        int max = 0;
        bool wide = false;
        foreach (object entry in cache.Values)
        {
            foreach (Mesh mesh in new[] { meshRef(entry), fillRef(entry) })
            {
                if (mesh == null) continue;
                max = Math.Max(max, mesh.vertexCount);
                wide |= mesh.indexFormat == UnityEngine.Rendering.IndexFormat.UInt32;
            }
        }
        return (max, wide);
    }

    public static BetterLookingOverlaysSettings Settings => BetterLookingOverlaysMod.Settings;

    // Back to the shipped look, with the zone meshes rebuilt for it.
    public static void ResetSettings()
    {
        Settings.ResetToDefaults();
        ZoneFill.Apply();
    }

    // The active run's evidence folder (the runner writes its path to active.txt), or the evidence root.
    public static string RunDir()
    {
        string pointer = Path.Combine(TestRunner.EvidenceRoot, "active.txt");
        string dir = File.Exists(pointer) ? File.ReadAllText(pointer).Trim() : null;
        return !string.IsNullOrEmpty(dir) && Directory.Exists(dir) ? dir : TestRunner.EvidenceRoot;
    }

    // The overlays are drawn over any terrain, so a scene area is cleared of plants, items and buildings instead of searched for.
    public static CellRect ClearRoom(BatchContext ctx, int width, int height)
    {
        Map map = ctx.Map;
        CellRect rect = CellRect.CenteredOn(map.Center, width, height).ClipInsideMap(map);
        int removed = 0;
        // Colonists (and their drop pods' animals) wander into the scene and block footprints, so every pawn goes.
        foreach (Pawn p in map.mapPawns.AllPawnsSpawned.ToList()) { p.Destroy(); removed++; }
        foreach (IntVec3 c in rect)
        {
            map.fogGrid.Unfog(c);
            foreach (Thing t in c.GetThingList(map).ToList())
            {
                if (t is Pawn || !t.def.destroyable) continue;
                t.Destroy();
                removed++;
            }
        }
        // A cleared mountain leaves its roof, which then collapses into the scene as rubble.
        int roofs = 0;
        foreach (IntVec3 c in rect)
        {
            if (!c.Roofed(map)) continue;
            map.roofGrid.SetRoof(c, null);
            roofs++;
        }
        ctx.Setup($"Developer cleared {removed} thing(s) (plants, items, rock) and {roofs} roofed cell(s) from {rect}"); // not translated
        return rect;
    }

    // Closes dialogs another mod opened over the map, such as the Discoveries popup shown the first time a thing is spawned:
    // they cover the screenshot and stop the selection's overlays from being drawn. The harness's and these batches' own
    // windows stay.
    public static void DismissPopups(BatchContext ctx)
    {
        var own = new[] { typeof(TestRunner).Assembly, typeof(OverlayProbe).Assembly };
        var popups = Find.WindowStack.Windows
            // The settings window is the subject of the settings batch's screenshots, not a popup.
            .Where(w => w.layer == WindowLayer.Dialog && !(w is ImmediateWindow) && !(w is RimWorld.Dialog_ModSettings)
                && !own.Contains(w.GetType().Assembly))
            .ToList();
        foreach (Window w in popups) w.Close(doCloseSound: false);
        if (popups.Count > 0) ctx.Setup("Developer closed " + string.Join(", ", popups.Select(w => w.GetType().FullName))); // not translated
    }

    // Runs after the caller has set the scene: lets frames pass, then captures the screen. Names must be unique across the run.
    public static IEnumerable<Wait> Shoot(BatchContext ctx, string name, List<string> taken, int settleFrames = 12)
    {
        DismissPopups(ctx);
        yield return Wait.Frames(settleFrames);
        DismissPopups(ctx);
        string path = Path.Combine(RunDir(), "blo-" + name + ".png"); // not translated
        ScreenCapture.CaptureScreenshot(path);
        int i = 0;
        for (; i < 300 && !Written(path); i++) yield return Wait.Frames(2); // the engine renders nothing while the display is off or the session locked
        bool ok = Written(path);
        ctx.Setup($"Screenshot {name}: {path}" + (ok ? "" : " (NOT WRITTEN)")); // not translated
        if (ok) taken.Add(path);
    }

    private static bool Written(string path) => File.Exists(path) && new FileInfo(path).Length > 0;
}
