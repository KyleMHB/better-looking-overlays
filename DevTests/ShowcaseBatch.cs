using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorldDevTests;
using UnityEngine;
using Verse;

namespace BetterLookingOverlays.DevTests;

// Films the Workshop footage, with --record --show-ui: one small colony scene (four zone types, an allowed area
// and a placement ring with its footprint), shown as vanilla draws it and then as the mod does, followed by each option:
//   compare-*    the same scene, vanilla then ours, twice
//   selected-*   the stockpile selected, vanilla's strips then our thin line
//   line-*       the four line styles
//   corners-*    rounded corners off, then on
//   patterns-*   fill patterns off, then on (each zone type's default)
//   pattern-*    every pattern in turn, on all four zone types at once
//   highlight-*  the selected stockpile's pattern, plain then highlighted
//   labels-*     zone names on the floor, then the camera pulling out as they fade
//   fill-*       the default fills, then stronger zone and area fills
//   lineup-*     the stockpile close up: vanilla, the defaults, a strong fill, patterns with floor names, then each
//                line style with patterns off
//   settings-*   the settings window and its live preview, switched through a few options
// Writes shots.json (marks on the game's monotonic clock) to the run folder for tools/render_promo.py,
// tools/render_workshop_gifs.py and tools/workshop_gallery.py. Vanilla is the mod's own per-type vanilla mode for zones, the
// opt-out scope for everything drawn through DrawFieldEdges, and the area prefix unpatched. Not a behaviour test: the case
// passes when every beat happened on film. Not part of run-all.
public sealed class ShowcaseBatch : Batch
{
    private const int Width = 56, Height = 34;
    private const float Wide = 13f, Close = 8f;

    public override string Id => "blo-showcase"; // not translated
    public override bool IsShowcase => true;
    public override int MapSize => 120;
    public override TimeSpan WallLimit => TimeSpan.FromMinutes(6);
    public override int SegmentCount => 1;
    public override IReadOnlyList<PlannedCase> Plan { get; } = new[] { new PlannedCase("showcase.filmed", Levels.Evidence) };

    private static readonly string[] ZoneKeys = { ZonePatterns.StockpileKey, ZonePatterns.DumpingKey, ZonePatterns.GrowingKey, ZonePatterns.FishingKey };

    private readonly List<(string name, double t)> marks = new List<(string, double)>();
    private static double Now() => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
    private void Mark(string name) => marks.Add((name, Now())); // not translated
    private static string Num(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    private Map map;
    private readonly List<Zone> zones = new List<Zone>();
    private readonly List<Thing> things = new List<Thing>();
    private readonly List<Area> drawAreas = new List<Area>();
    private Area_Allowed allowed;
    private Zone stockpile;

    // Vanilla mode state: an open opt-out scope and whether the area prefix is unpatched, both undone in finally.
    private VanillaOverlayOptOut.Scope optOut;
    private bool areaUnpatched;

    private Vector3 look;
    private float size = Wide;
    private IntVec3 ringCentre;
    private List<IntVec3> footprint;

    public override IEnumerable<Wait> Segment(int index, BatchContext ctx)
    {
        map = ctx.Map;
        Kit.RemoveStartingColonists(ctx);
        yield return Wait.Ticks(1);
        foreach (var w in Find.WindowStack.Windows.Where(w => w is Dialog_MessageBox || w is Dialog_NodeTree).ToList()) w.Close(false);
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        // The game marks home around every zone cell added while this is on, which would put a home area under every zone.
        bool autoHome = Find.PlaySettings.autoHomeArea;
        Find.PlaySettings.autoHomeArea = false;
        ctx.Setup("Developer turned off the auto home area before making the zones"); // not translated
        CellRect room = OverlayProbe.ClearRoom(ctx, Width, Height);
        // The dev tools' "Clear area" (roofs and everything destroyable), then one terrain under the whole shot, so the
        // overlays sit on an even floor.
        GenDebug.ClearArea(room, map);
        foreach (IntVec3 cell in room) map.terrainGrid.SetTerrain(cell, TerrainDefOf.Concrete);
        ctx.Setup($"Developer cleared {room} with the dev tools' clear area and set it all to concrete"); // not translated
        ClearScene();
        Daylight();
        ctx.Setup("Developer set midday and clear weather"); // not translated
        OverlayProbe.ResetSettings();

        var config = Find.CameraDriver.config;
        var range = config.sizeRange;
        config.sizeRange = new FloatRange(Close - 1f, Math.Max(range.max, 45f));
        bool tutor = Prefs.AdaptiveTrainingEnabled;
        Prefs.AdaptiveTrainingEnabled = false;
        bool showZones = Find.PlaySettings.showZones;
        Find.PlaySettings.showZones = true;
        float scale = Prefs.UIScale;
        ctx.Setup("Developer turned off the learning helper and showed zones for the shots"); // not translated

        Dialog_ModSettings window = null;
        var shown = new List<string>();
        try
        {
            Colony(room.minX + 6, room.minZ + 6);
            look = new Vector3(room.minX + 6 + 19f, 0f, room.minZ + 6 + 10f);
            Vector3 zonesLook = new Vector3(room.minX + 6 + 12f, 0f, room.minZ + 6 + 7f);
            ModHarness.FrameHook = () =>
            {
                Find.CameraDriver.SetRootPosAndSize(look, size);
                // The test colony's pawns post messages and letters (role changes) that would sit over the shots.
                Messages.Clear();
                foreach (Letter letter in Find.LetterStack.LettersListForReading.ToList()) Find.LetterStack.RemoveLetter(letter);
                foreach (Area a in drawAreas) a.MarkForDraw();
                GenDraw.DrawRadiusRing(ringCentre, 6.9f);
                GenDraw.DrawFieldEdges(footprint, Color.white, null, null, 3600);
            };
            Find.Selector.ClearSelection();
            yield return Wait.Frames(10);
            if (RunRecording.Enabled)
            {
                RunRecording.Ready();
                yield return Wait.Recorder();
            }

            // ----- Vanilla against ours, the same scene, twice so a GIF loops on the change -----
            foreach (string round in new[] { "", "-2" })
            {
                foreach (var w in Beat(ctx, "compare-vanilla" + round, round == "" ? 3.5 : 2.5, () => Vanilla(ctx, true))) yield return w;
                foreach (var w in Beat(ctx, "compare-ours" + round, round == "" ? 3.5 : 2.5, () => Vanilla(ctx, false))) yield return w;
            }
            shown.Add("compare");

            // ----- The selected zone: vanilla's strips, then our thin line -----
            Find.Selector.Select(stockpile, playSound: false, forceDesignatorDeselect: false);
            foreach (var w in Beat(ctx, "selected-vanilla", 3, () => Vanilla(ctx, true))) yield return w;
            foreach (var w in Beat(ctx, "selected-ours", 3, () => Vanilla(ctx, false))) yield return w;
            Find.Selector.ClearSelection();
            shown.Add("selected");

            // ----- Line styles (zones bake them in, areas read them each frame) -----
            foreach (LineStyle style in Enum.GetValues(typeof(LineStyle)))
            {
                foreach (var w in Beat(ctx, "line-" + style.ToString().ToLowerInvariant(), 2.2, () =>
                {
                    OverlayProbe.Settings.lineStyle = style;
                    ZoneFill.RebuildZoneMeshes();
                })) yield return w;
            }
            OverlayProbe.Settings.lineStyle = LineStyle.Solid;
            ZoneFill.RebuildZoneMeshes();
            shown.Add("line styles");

            // ----- Rounded corners, closer on the zones -----
            look = zonesLook;
            size = Close + 1f;
            foreach (bool rounded in new[] { false, true })
            {
                foreach (var w in Beat(ctx, rounded ? "corners-on" : "corners-off", 3, () =>
                {
                    OverlayProbe.Settings.roundedCorners = rounded;
                    ZoneFill.RebuildZoneMeshes();
                })) yield return w;
            }
            OverlayProbe.Settings.roundedCorners = false;
            ZoneFill.RebuildZoneMeshes();
            shown.Add("rounded corners");

            // ----- Fill patterns: off, then each type's default -----
            size = Close;
            foreach (bool on in new[] { false, true })
            {
                foreach (var w in Beat(ctx, on ? "patterns-on" : "patterns-off", 3, () =>
                {
                    OverlayProbe.Settings.fillPatterns = on;
                    ZoneFill.RebuildZoneMeshes();
                })) yield return w;
            }
            shown.Add("patterns");

            // ----- Every pattern in turn, on all four zone types at once -----
            var patterns = Enum.GetValues(typeof(FillPattern)).Cast<FillPattern>().Where(p => p != FillPattern.None).ToList();
            foreach (FillPattern pattern in patterns)
            {
                foreach (var w in Beat(ctx, "pattern-" + pattern.ToString().ToLowerInvariant(), 2.0, () =>
                {
                    foreach (string key in ZoneKeys) ZonePatterns.SetPattern(key, pattern);
                    ZoneFill.RebuildZoneMeshes();
                })) yield return w;
            }
            OverlayProbe.Settings.zonePatterns = new Dictionary<string, string>();
            ZoneFill.RebuildZoneMeshes();
            shown.Add($"{patterns.Count} patterns");

            // ----- The selected zone's pattern, plain then highlighted -----
            Find.Selector.Select(stockpile, playSound: false, forceDesignatorDeselect: false);
            foreach (bool on in new[] { false, true })
            {
                foreach (var w in Beat(ctx, on ? "highlight-on" : "highlight-off", 3, () =>
                {
                    OverlayProbe.Settings.highlightSelectedPattern = on;
                    ZoneFill.RebuildZoneMeshes();
                })) yield return w;
            }
            Find.Selector.ClearSelection();
            OverlayProbe.Settings.highlightSelectedPattern = false;
            OverlayProbe.Settings.fillPatterns = false;
            ZoneFill.RebuildZoneMeshes();
            shown.Add("highlight");

            // ----- Zone names on the floor, then the camera pulls out and they fade -----
            size = Close + 1f;
            foreach (var w in Beat(ctx, "labels-off", 2.5, () => OverlayProbe.Settings.zoneNames = ZoneNameMode.Off)) yield return w;
            foreach (var w in Beat(ctx, "labels-on", 3, () => OverlayProbe.Settings.zoneNames = ZoneNameMode.Always)) yield return w;
            Mark("labels-zoom");
            for (float s = size; s < 44f; s += 0.5f)
            {
                size = s;
                yield return Wait.Frames(1);
            }
            // The pull-out takes a frame count, not a time, so its end gets a mark of its own for the cuts to end on.
            Mark("labels-zoomed");
            yield return Wait.Seconds(1.5);
            OverlayProbe.Settings.zoneNames = ZoneNameMode.Off;
            shown.Add("floor labels");

            // ----- Fill strength: the defaults, then stronger zone and area fills -----
            look = new Vector3(room.minX + 6 + 19f, 0f, room.minZ + 6 + 10f);
            size = Wide;
            foreach (var w in Beat(ctx, "fill-default", 3, () => OverlayProbe.ResetSettings())) yield return w;
            foreach (var w in Beat(ctx, "fill-strong", 3, () =>
            {
                OverlayProbe.Settings.zoneFill = 0.3f;
                OverlayProbe.Settings.areaFill = 0.4f;
                ZoneFill.Apply();
            })) yield return w;
            OverlayProbe.ResetSettings();
            shown.Add("fill");

            // ----- The stockpile close up, same camera: vanilla, the defaults, a strong fill, patterns with floor names (the
            // gallery's side-by-side), and each line style with patterns off, close enough that the style reads -----
            Vector3 wideLook = look;
            look = zonesLook;
            size = Close;
            var lineup = new List<(string name, Action apply)>
            {
                ("lineup-vanilla", () => Vanilla(ctx, true)),
                ("lineup-default", () =>
                {
                    Vanilla(ctx, false);
                    OverlayProbe.ResetSettings();
                    ZoneFill.Apply();
                    ZoneFill.RebuildZoneMeshes();
                }),
                ("lineup-fill-high", () => { OverlayProbe.Settings.zoneFill = 0.35f; ZoneFill.Apply(); }),
                ("lineup-patterns-labels", () =>
                {
                    OverlayProbe.Settings.zoneFill = BetterLookingOverlaysSettings.DefaultZoneFill;
                    OverlayProbe.Settings.fillPatterns = true;
                    OverlayProbe.Settings.zoneNames = ZoneNameMode.Always;
                    ZoneFill.Apply();
                    ZoneFill.RebuildZoneMeshes();
                }),
            };
            foreach (LineStyle style in Enum.GetValues(typeof(LineStyle)))
            {
                lineup.Add(("lineup-line-" + style.ToString().ToLowerInvariant(), () =>
                {
                    OverlayProbe.Settings.fillPatterns = false;
                    OverlayProbe.Settings.zoneNames = ZoneNameMode.Off;
                    OverlayProbe.Settings.lineStyle = style;
                    ZoneFill.RebuildZoneMeshes();
                }));
            }
            foreach (var (name, apply) in lineup)
            {
                foreach (var w in Beat(ctx, name, 2.2, apply)) yield return w;
            }
            Find.Selector.ClearSelection();
            OverlayProbe.ResetSettings();
            ZoneFill.Apply();
            ZoneFill.RebuildZoneMeshes();
            look = wideLook;
            size = Wide;
            shown.Add("lineup");

            // ----- The settings window and its live preview -----
            var mod = LoadedModManager.ModHandles.OfType<BetterLookingOverlaysMod>().First();
            window = new Dialog_ModSettings(mod);
            Find.WindowStack.Add(window);
            // UI scale 1.5 so the window's small text survives the 1080p downscale.
            Prefs.UIScale = 1.5f;
            // The rect was placed at the old scale, so it is centred again once the new scale is in.
            yield return Wait.Frames(2);
            Vector2 initial = window.InitialSize;
            float ww = Math.Min(initial.x, UI.screenWidth - 40f), wh = Math.Min(initial.y, UI.screenHeight - 40f);
            window.windowRect = new Rect((UI.screenWidth - ww) / 2f, (UI.screenHeight - wh) / 2f, ww, wh);
            yield return Wait.Frames(13);
            var steps = new (string name, Action apply)[]
            {
                ("settings-default", () => { }),
                ("settings-dashed", () => { OverlayProbe.Settings.lineStyle = LineStyle.Dashed; ZoneFill.RebuildZoneMeshes(); }),
                ("settings-rounded", () => { OverlayProbe.Settings.roundedCorners = true; ZoneFill.RebuildZoneMeshes(); }),
                ("settings-patterns", () => { OverlayProbe.Settings.fillPatterns = true; ZoneFill.RebuildZoneMeshes(); }),
                ("settings-labels", () => OverlayProbe.Settings.zoneNames = ZoneNameMode.Always),
            };
            foreach (var (name, apply) in steps)
            {
                foreach (var w in Beat(ctx, name, 2.5, apply)) yield return w;
            }
            shown.Add("settings window");
            Mark("end");
            // The recorder can lose the last seconds when the game quits.
            yield return Wait.Seconds(2.0);
        }
        finally
        {
            // Closing the window writes the settings file, so the shipped look goes back first.
            OverlayProbe.ResetSettings();
            if (window != null) window.Close(false);
            VanillaOff();
            OverlayProbe.ResetSettings();
            ModHarness.FrameHook = null;
            ClearScene();
            Prefs.UIScale = scale;
            config.sizeRange = range;
            Prefs.AdaptiveTrainingEnabled = tutor;
            Find.PlaySettings.showZones = showZones;
            Find.PlaySettings.autoHomeArea = autoHome;
            Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
            File.WriteAllText(Path.Combine(OverlayProbe.RunDir(), "shots.json"),
                "{\"marks\":[" + string.Join(",", marks.Select(m => $"{{\"name\":\"{m.name}\",\"t\":{Num(m.t)}}}")) + "]}");
            ctx.Setup("Developer put back the settings, the area patch, the camera, the UI scale and the scene"); // not translated
        }

        var c = ctx.Begin("showcase.filmed")
            .Observe("shown", string.Join(", ", shown))
            .Observe("marks", string.Join(", ", marks.Select(m => m.name)));
        c.Evidence("shots.json in the run folder"); // not translated
        c.Check(shown.Count == 11 && !VanillaOverlayOptOut.IsActive && !areaUnpatched,
            "a beat did not happen on film, or vanilla mode was left on"); // not translated
    }

    // Applies a change, marks it and holds it on screen. The mark comes after the change; the renderers start each cut a
    // little after its mark, past the frame that still shows the old mesh.
    private IEnumerable<Wait> Beat(BatchContext ctx, string name, double seconds, Action apply)
    {
        apply();
        yield return Wait.Frames(2);
        Mark(name);
        yield return Wait.Seconds(seconds);
    }

    // Vanilla's look for the whole scene: every vanilla zone type set to the mod's own vanilla mode, the options that draw
    // something of their own off, the opt-out scope open for whatever goes through DrawFieldEdges (the selected zone's
    // strips, the ring, the footprint), and the area prefix unpatched, since areas are drawn apart from DrawFieldEdges.
    private void Vanilla(BatchContext ctx, bool on)
    {
        if (!on)
        {
            VanillaOff();
            return;
        }
        var s = OverlayProbe.Settings;
        s.roundedCorners = false;
        s.fillPatterns = false;
        s.zoneNames = ZoneNameMode.Off;
        s.vanillaZoneTypes = ZoneKeys.ToList();
        ZoneFill.Apply();
        if (!VanillaOverlayOptOut.IsActive) optOut = VanillaOverlayOptOut.Begin();
        if (!areaUnpatched)
        {
            var harmony = new Harmony(BetterLookingOverlaysMod.HarmonyId);
            harmony.Unpatch(AccessTools.Method(typeof(Area), nameof(Area.AreaUpdate)), HarmonyPatchType.Prefix, BetterLookingOverlaysMod.HarmonyId);
            areaUnpatched = true;
        }
    }

    private void VanillaOff()
    {
        optOut.Dispose();
        optOut = default;
        if (areaUnpatched)
        {
            new Harmony(BetterLookingOverlaysMod.HarmonyId).CreateClassProcessor(typeof(Area_AreaUpdate_Patch)).Patch();
            areaUnpatched = false;
        }
        OverlayProbe.Settings.vanillaZoneTypes = new List<string>();
        ZoneFill.Apply();
    }

    // ---- scene building ----------------------------------------------------------------------------------------------

    // A small base: a growing zone, an L-shaped stockpile, a dumping stockpile and a fishing zone, with an
    // allowed area beside it and a building being placed (its ring and footprint).
    private void Colony(int x, int z)
    {
        Zone growing = Make(new Zone_Growing(map.zoneManager), new CellRect(x + 2, z + 2, 10, 6));
        foreach (IntVec3 c in new CellRect(x + 9, z + 6, 3, 2)) growing.RemoveCell(c);
        stockpile = Make(new Zone_Stockpile(StorageSettingsPreset.DefaultStockpile, map.zoneManager), new CellRect(x + 14, z + 2, 8, 4));
        foreach (IntVec3 c in new CellRect(x + 14, z + 6, 3, 4)) stockpile.AddCell(c);
        Make(new Zone_Stockpile(StorageSettingsPreset.DumpingStockpile, map.zoneManager), new CellRect(x + 19, z + 8, 5, 5));
        Make(new Zone_Fishing(map.zoneManager), new CellRect(x + 2, z + 10, 7, 4));

        if (map.areaManager.TryMakeNewAllowed(out allowed))
        {
            foreach (IntVec3 c in new CellRect(x + 29, z + 1, 8, 7)) allowed[c] = true;
            drawAreas.Add(allowed);
        }
        ringCentre = new IntVec3(x + 33, 0, z + 14);
        footprint = new CellRect(ringCentre.x - 1, ringCentre.z - 1, 3, 3).Cells.ToList();
    }

    private Zone Make(Zone zone, CellRect rect)
    {
        map.zoneManager.RegisterZone(zone);
        foreach (IntVec3 c in rect) zone.AddCell(c);
        zones.Add(zone);
        return zone;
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
