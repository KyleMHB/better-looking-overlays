using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorldDevTests;
using UnityEngine;
using Verse;

namespace BetterLookingOverlays.DevTests;

// One screenshot (or a few) per overlay type and per setting, for the user to judge by eye: zones, the selected zone, each
// line style, rounded corners on and off, fill patterns for each vanilla zone type, floor labels, areas, radius rings,
// a placement preview, a pen and a debug overlay beside a turret ring. A case passes when its shots were written and the
// overlay went through the mod's drawer; whether it looks right is the user's call. Showcase: its own camera, no panel.
public sealed class LookBatch : Batch
{
    private const int Width = 56, Height = 34;

    public override string Id => "blo-look"; // not translated
    public override bool IsShowcase => true;
    public override int MapSize => 120;
    public override TimeSpan WallLimit => TimeSpan.FromMinutes(10);
    public override int SegmentCount => 1;
    public override IReadOnlyList<PlannedCase> Plan { get; } = new[]
    {
        "look.zones", "look.selected-zone", "look.line-styles", "look.rounded-corners", "look.fill-patterns", "look.floor-labels",
        "look.areas", "look.radius-rings", "look.placement-preview", "look.pen", "look.debug-beside-ring",
    }.Select(id => new PlannedCase(id, Levels.Evidence)).ToArray();

    private enum Kind { Growing, Stockpile, Dumping, Fishing }

    private Map map;
    private CellRect room;
    private readonly List<Zone> zones = new List<Zone>();
    private readonly List<Thing> things = new List<Thing>();
    private readonly List<Area> drawAreas = new List<Area>();
    private Area_Allowed allowed;

    public override IEnumerable<Wait> Segment(int index, BatchContext ctx)
    {
        map = ctx.Map;
        Kit.RemoveStartingColonists(ctx);
        room = ClearRoom(ctx);
        // The colony starts with a home area around its landing spot; every scene starts from none.
        ClearScene();
        bool showZones = Find.PlaySettings.showZones;
        try
        {
            Find.PlaySettings.showZones = true;
            Find.Selector.ClearSelection();
            Daylight();
            ctx.Setup($"Developer set midday, showed zones and cleared the selection; scene area {room}"); // not translated
            ModHarness.FrameHook = () => { foreach (Area a in drawAreas) a.MarkForDraw(); };

            // ---- zones, one of each vanilla type, with patterns off ----------------------------------------------------
            var shots = new List<string>();
            Row(room.minX + 2, room.minZ + 20, null);
            Look(room.minX, room.minZ + 9, 36, 20, 12f);
            foreach (var w in OverlayProbe.Shoot(ctx, "zones", shots)) yield return w;
            Finish(ctx, "look.zones", shots, 1, "growing, stockpile, dumping stockpile and fishing zone with their default colours");

            // ---- the selected zone -------------------------------------------------------------------------------------
            shots = new List<string>();
            Find.Selector.Select(zones[1], playSound: false, forceDesignatorDeselect: false);
            foreach (var w in OverlayProbe.Shoot(ctx, "selected-zone", shots)) yield return w;
            Finish(ctx, "look.selected-zone", shots, 1, "the stockpile selected: brighter, thicker line");
            Find.Selector.ClearSelection();

            // ---- each line style (zones bake it into their meshes, areas read it each frame) --------------------------
            shots = new List<string>();
            Home(room.minX + 4, room.minZ + 14, 12, 4);
            foreach (LineStyle style in Enum.GetValues(typeof(LineStyle)))
            {
                OverlayProbe.Settings.lineStyle = style;
                ZoneFill.RebuildZoneMeshes();
                foreach (var w in OverlayProbe.Shoot(ctx, "line-" + style.ToString().ToLowerInvariant(), shots)) yield return w;
            }
            OverlayProbe.Settings.lineStyle = LineStyle.Solid;
            ZoneFill.RebuildZoneMeshes();
            Finish(ctx, "look.line-styles", shots, 4, "solid, dashed, long dash and dotted borders on four zones and a home area");

            // ---- rounded corners off and on, on shapes with convex and concave corners and a one-cell zone ---------------
            ClearScene();
            shots = new List<string>();
            Shapes(room.minX + 2, room.minZ + 18);
            Home(room.minX + 28, room.minZ + 16, 8, 6);
            Look(room.minX, room.minZ + 10, 40, 24, 12f);
            foreach (bool rounded in new[] { false, true })
            {
                OverlayProbe.Settings.roundedCorners = rounded;
                ZoneFill.RebuildZoneMeshes();
                foreach (var w in OverlayProbe.Shoot(ctx, rounded ? "rounded-on" : "rounded-off", shots)) yield return w;
            }
            OverlayProbe.Settings.roundedCorners = false;
            ZoneFill.RebuildZoneMeshes();
            Finish(ctx, "look.rounded-corners", shots, 2, "an L, a plus, a notched block, a one-cell zone and a home area, corners square then rounded");

            // ---- fill patterns for each vanilla type ---------------------------------------------------------------------
            ClearScene();
            shots = new List<string>();
            Row(room.minX + 2, room.minZ + 20, null);
            Look(room.minX, room.minZ + 9, 36, 20, 12f);
            OverlayProbe.Settings.fillPatterns = true;
            ZoneFill.RebuildZoneMeshes();
            foreach (var w in OverlayProbe.Shoot(ctx, "patterns-on", shots)) yield return w;
            OverlayProbe.Settings.fillPatterns = false;
            ZoneFill.RebuildZoneMeshes();
            Finish(ctx, "look.fill-patterns", shots, 1, "dots on growing, crosshatch on stockpile, diagonal on dumping stockpile, waves on fishing");

            // ---- floor labels, near and far ----------------------------------------------------------------------------
            ClearScene();
            shots = new List<string>();
            Row(room.minX + 2, room.minZ + 20, null);
            Look(room.minX, room.minZ + 9, 36, 20, 12f);
            OverlayProbe.Settings.zoneNames = ZoneNameMode.Always;
            foreach (var w in OverlayProbe.Shoot(ctx, "floor-labels-near", shots)) yield return w;
            Look(room.minX, room.minZ + 9, 36, 20, 45f);
            foreach (var w in OverlayProbe.Shoot(ctx, "floor-labels-far", shots)) yield return w;
            OverlayProbe.Settings.zoneNames = ZoneNameMode.Off;
            Finish(ctx, "look.floor-labels", shots, 2, "zone names at each zone's top-left cell at full strength, then faded out at a far zoom");

            // ---- areas: home and an allowed area, drawn through the Area.AreaUpdate patch --------------------------------
            ClearScene();
            shots = new List<string>();
            Home(room.minX + 3, room.minZ + 18, 14, 8);
            Home(room.minX + 6, room.minZ + 26, 8, 4);
            AllowedArea(room.minX + 22, room.minZ + 20, 10, 8);
            Look(room.minX, room.minZ + 14, 36, 22, 12f);
            foreach (var w in OverlayProbe.Shoot(ctx, "areas", shots)) yield return w;
            Finish(ctx, "look.areas", shots, 1, "a home area (two blocks) and an allowed area with the 20% area fill");

            // ---- radius rings of selected turrets --------------------------------------------------------------------------
            ClearScene();
            shots = new List<string>();
            Thing mortar = Place(ctx, "Turret_Mortar", new IntVec3(room.minX + 20, 0, room.minZ + 14));
            Thing mini = Place(ctx, "Turret_MiniTurret", new IntVec3(room.minX + 36, 0, room.minZ + 20));
            Look(room.minX, room.minZ, 56, 34, 28f);
            if (mortar != null) Find.Selector.Select(mortar, playSound: false, forceDesignatorDeselect: false);
            if (mini != null) Find.Selector.Select(mini, playSound: false, forceDesignatorDeselect: false);
            foreach (var w in OverlayProbe.Shoot(ctx, "radius-rings", shots, 20)) yield return w;
            int ringMeshes = OverlayProbe.UsedThisFrame(within: 3);
            Finish(ctx, "look.radius-rings", shots, 1, "a mortar's range and minimum range rings and a mini-turret's ring, selected", ringMeshes, mortar != null && mini != null);
            Find.Selector.ClearSelection();

            // ---- a placement preview: the ring and footprint a designator draws around the cell under the cursor -----------
            ClearScene();
            shots = new List<string>();
            IntVec3 preview = new IntVec3(room.minX + 28, 0, room.minZ + 17);
            var footprint = new CellRect(preview.x - 1, preview.z - 1, 3, 3).Cells.ToList();
            ModHarness.FrameHook = () =>
            {
                GenDraw.DrawRadiusRing(preview, 9.9f);
                GenDraw.DrawFieldEdges(footprint, Color.white, null, null, 3600);
            };
            Look(room.minX + 8, room.minZ + 4, 40, 26, 14f);
            foreach (var w in OverlayProbe.Shoot(ctx, "placement-preview", shots, 8)) yield return w;
            Finish(ctx, "look.placement-preview", shots, 1, "a ring of radius 9.9 and a 3x3 footprint drawn straight through GenDraw (a cursor-driven designator was not driven)", OverlayProbe.UsedThisFrame(within: 3), true);
            ModHarness.FrameHook = () => { foreach (Area a in drawAreas) a.MarkForDraw(); };

            // ---- a pen: fenced enclosure with a pen marker, selected --------------------------------------------------------
            ClearScene();
            shots = new List<string>();
            ThingDef markerDef = Kit.DefOrNull("PenMarker"), fenceDef = Kit.DefOrNull("Fence");
            if (markerDef == null || fenceDef == null)
            {
                ctx.Begin("look.pen").Skip("PenMarker or Fence def not found in this game", CoverageReasons.Environment);
            }
            else
            {
                var pen = new CellRect(room.minX + 20, room.minZ + 14, 12, 8);
                foreach (IntVec3 c in pen.EdgeCells) things.Add(TryPlace(ctx, fenceDef, c));
                Thing marker = TryPlace(ctx, markerDef, new IntVec3(pen.minX + 2, 0, pen.minZ + 2));
                things.Add(marker);
                Look(room.minX + 6, room.minZ + 6, 40, 24, 12f);
                yield return Wait.Ticks(30);
                if (marker != null) Find.Selector.Select(marker, playSound: false, forceDesignatorDeselect: false);
                foreach (var w in OverlayProbe.Shoot(ctx, "pen", shots, 20)) yield return w;
                Finish(ctx, "look.pen", shots, 1, "a fenced pen with its marker selected: the pen's extent outlined", OverlayProbe.UsedThisFrame(within: 3), marker != null);
                Find.Selector.ClearSelection();
            }

            // ---- a debug overlay (region traversal) keeps vanilla's strips, beside a turret ring in the mod's outline -------
            ClearScene();
            shots = new List<string>();
            Thing mini2 = Place(ctx, "Turret_MiniTurret", new IntVec3(room.minX + 20, 0, room.minZ + 17));
            Home(room.minX + 36, room.minZ + 12, 8, 8);
            Look(room.minX + 4, room.minZ + 2, 48, 30, 18f);
            if (mini2 != null) Find.Selector.Select(mini2, playSound: false, forceDesignatorDeselect: false);
            DebugViewSettings.drawRegionTraversal = true;
            DebugViewSettings.drawRegions = true;
            foreach (var w in OverlayProbe.Shoot(ctx, "debug-beside-ring", shots, 20)) yield return w;
            DebugViewSettings.drawRegionTraversal = false;
            DebugViewSettings.drawRegions = false;
            Finish(ctx, "look.debug-beside-ring", shots, 1, "region debug in vanilla's soft strips next to the selected mini-turret's ring and a home area in the mod's outline", OverlayProbe.UsedThisFrame(within: 3), mini2 != null);
            Find.Selector.ClearSelection();
        }
        finally
        {
            ClearScene();
            DebugViewSettings.drawRegionTraversal = false;
            DebugViewSettings.drawRegions = false;
            Find.PlaySettings.showZones = showZones;
            Find.Selector.ClearSelection();
            ModHarness.FrameHook = null;
            OverlayProbe.ResetSettings();
            ctx.Setup("Developer deleted the scene's zones, areas and things, and put settings, debug flags and the zone overlay back"); // not translated
        }
    }

    // The overlays are drawn over any terrain, so the scene area is cleared of plants, items and buildings instead of searched for.
    private CellRect ClearRoom(BatchContext ctx) => OverlayProbe.ClearRoom(ctx, Width, Height);

    // Passes when every shot was written and, where given, the overlay went through the mod's drawer.
    private static void Finish(BatchContext ctx, string id, List<string> shots, int expected, string shows, int meshes = -1, bool subjectsPlaced = true)
    {
        var c = ctx.Begin(id).Expect("screenshots", expected).Observe("screenshots", shots.Count).Observe("shows", shows);
        for (int i = 0; i < shots.Count; i++) c.Evidence("screenshot " + shots[i]); // not translated
        if (meshes >= 0) c.Observe("meshesThroughTheModsDrawer", meshes);
        if (!subjectsPlaced) { c.SetupFailed("the scene's things could not be placed"); return; } // not translated
        c.Check(shots.Count == expected && (meshes < 0 || meshes >= 1), shots.Count != expected
            ? $"only {shots.Count} of {expected} screenshots written" // not translated
            : "no mesh went through the mod's drawer, so the overlay was drawn by vanilla or not at all"); // not translated
    }

    // ---- scene building ----------------------------------------------------------------------------------------------

    // A row of the four vanilla zone types, 7 cells apart, each 6x5; stockpile second.
    private void Row(int x, int z, string unused)
    {
        var kinds = new[] { Kind.Growing, Kind.Stockpile, Kind.Dumping, Kind.Fishing };
        for (int i = 0; i < kinds.Length; i++) Make(kinds[i], new CellRect(x + i * 8, z, 6, 5));
        Make(Kind.Stockpile, new CellRect(x + 4, z - 8, 5, 3)); // a second stockpile, to show two colours of one type
    }

    // L, plus, notched block and a one-cell zone: convex and concave corners.
    private void Shapes(int x, int z)
    {
        Zone l = Make(Kind.Stockpile, new CellRect(x, z, 3, 7));
        foreach (IntVec3 c in new CellRect(x + 3, z, 4, 3)) l.AddCell(c);
        Zone plus = Make(Kind.Growing, new CellRect(x + 10, z + 2, 7, 3));
        foreach (IntVec3 c in new CellRect(x + 12, z, 3, 7)) if (!plus.ContainsCell(c)) plus.AddCell(c);
        Zone notch = Make(Kind.Dumping, new CellRect(x + 20, z, 6, 6));
        foreach (IntVec3 c in new[] { new IntVec3(x + 22, 0, z + 5), new IntVec3(x + 23, 0, z + 5), new IntVec3(x + 25, 0, z + 2) }) notch.RemoveCell(c);
        Make(Kind.Stockpile, new CellRect(x + 29, z + 2, 1, 1));
    }

    private Zone Make(Kind kind, CellRect rect)
    {
        Zone zone;
        switch (kind)
        {
            case Kind.Growing: zone = new Zone_Growing(map.zoneManager); break;
            case Kind.Dumping: zone = new Zone_Stockpile(StorageSettingsPreset.DumpingStockpile, map.zoneManager); break;
            case Kind.Fishing: zone = new Zone_Fishing(map.zoneManager); break;
            default: zone = new Zone_Stockpile(StorageSettingsPreset.DefaultStockpile, map.zoneManager); break;
        }
        map.zoneManager.RegisterZone(zone);
        foreach (IntVec3 c in rect) zone.AddCell(c);
        zones.Add(zone);
        return zone;
    }

    private void Home(int x, int z, int w, int h)
    {
        foreach (IntVec3 c in new CellRect(x, z, w, h)) map.areaManager.Home[c] = true;
        if (!drawAreas.Contains(map.areaManager.Home)) drawAreas.Add(map.areaManager.Home);
    }

    private void AllowedArea(int x, int z, int w, int h)
    {
        if (allowed == null && !map.areaManager.TryMakeNewAllowed(out allowed)) return;
        foreach (IntVec3 c in new CellRect(x, z, w, h)) allowed[c] = true;
        if (!drawAreas.Contains(allowed)) drawAreas.Add(allowed);
    }

    private Thing Place(BatchContext ctx, string def, IntVec3 cell)
    {
        ThingDef d = Kit.DefOrNull(def);
        if (d == null) return null;
        // A colonist still standing on the cell (drop pods land around tick 300) refuses the footprint: take the nearest free one.
        foreach (IntVec3 c in GenRadial.RadialCellsAround(cell, 8f, true))
        {
            try
            {
                Thing t = Kit.Place(ctx, d, c, Rot4.North, null, quiet: true);
                things.Add(t);
                return t;
            }
            catch (SetupException) { }
        }
        return null;
    }

    private static Thing TryPlace(BatchContext ctx, ThingDef def, IntVec3 cell)
    {
        try { return Kit.Place(ctx, def, cell, Rot4.North, null, quiet: true); }
        catch (SetupException) { return null; }
    }

    private void Look(int x, int z, int w, int h, float size)
    {
        Find.CameraDriver.SetRootPosAndSize(new Vector3(x + w / 2f, 0f, z + h / 2f), size);
    }

    private void ClearScene()
    {
        Find.Selector.ClearSelection();
        foreach (Zone zone in zones.ToList()) if (zone.Map != null) zone.Delete(playSound: false);
        zones.Clear();
        foreach (Thing t in things) if (t != null && !t.Destroyed) t.Destroy();
        things.Clear();
        drawAreas.Clear();
        foreach (IntVec3 c in map.areaManager.Home.ActiveCells.ToList()) map.areaManager.Home[c] = false;
        if (allowed != null)
        {
            foreach (IntVec3 c in allowed.ActiveCells.ToList()) allowed[c] = false;
        }
    }

    private void Daylight()
    {
        int dayTick = GenLocalDate.DayTick(map);
        const int Target = 11 * 2500;
        if (dayTick < 9 * 2500 || dayTick >= 15 * 2500)
            Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + (Target - dayTick + GenDate.TicksPerDay) % GenDate.TicksPerDay);
        map.weatherManager.curWeather = map.weatherManager.lastWeather = WeatherDefOf.Clear;
        map.weatherDecider.DisableRainFor(GenDate.TicksPerDay);
    }
}
