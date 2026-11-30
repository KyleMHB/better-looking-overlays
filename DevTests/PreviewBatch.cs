using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorldDevTests;
using UnityEngine;
using Verse;

namespace BetterLookingOverlays.DevTests;

// Shoots the Workshop preview's three panels: one round stockpile coloured white, as vanilla draws it, with the mod's
// defaults, and with the mod's crosshatch fill pattern. tools/workshop_preview.py composes them. Not part of run-all.
public sealed class PreviewBatch : Batch
{
    private const float Radius = 7.9f, CameraSize = 9.5f;

    public override string Id => "blo-preview"; // not translated
    public override bool IsShowcase => true;
    public override int MapSize => 120;
    public override TimeSpan WallLimit => TimeSpan.FromMinutes(3);
    public override int SegmentCount => 1;
    public override IReadOnlyList<PlannedCase> Plan { get; } = new[] { new PlannedCase("preview.shots", Levels.Evidence) };

    public override IEnumerable<Wait> Segment(int index, BatchContext ctx)
    {
        Map map = ctx.Map;
        Kit.RemoveStartingColonists(ctx);
        yield return Wait.Ticks(1);
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        bool autoHome = Find.PlaySettings.autoHomeArea;
        Find.PlaySettings.autoHomeArea = false;
        bool showZones = Find.PlaySettings.showZones;
        Find.PlaySettings.showZones = true;
        bool tutor = Prefs.AdaptiveTrainingEnabled;
        Prefs.AdaptiveTrainingEnabled = false;
        CellRect room = OverlayProbe.ClearRoom(ctx, 30, 24);
        GenDebug.ClearArea(room, map);
        foreach (IntVec3 cell in room) map.terrainGrid.SetTerrain(cell, TerrainDefOf.Concrete);
        foreach (IntVec3 c in map.areaManager.Home.ActiveCells.ToList()) map.areaManager.Home[c] = false;
        Daylight(map);
        OverlayProbe.ResetSettings();
        ctx.Setup($"Developer cleared {room} to concrete, set midday, showed zones and turned off the auto home area"); // not translated

        Zone zone = null;
        VanillaOverlayOptOut.Scope optOut = default;
        var shots = new List<string>();
        try
        {
            IntVec3 centre = room.CenterCell;
            zone = new Zone_Stockpile(StorageSettingsPreset.DefaultStockpile, map.zoneManager);
            map.zoneManager.RegisterZone(zone);
            zone.color = new Color(1f, 1f, 1f, 0.09f); // vanilla zone colours carry 9% alpha
            foreach (IntVec3 c in GenRadial.RadialCellsAround(centre, Radius, true)) zone.AddCell(c);
            Vector3 look = centre.ToVector3Shifted();
            ModHarness.FrameHook = () =>
            {
                Find.CameraDriver.SetRootPosAndSize(look, CameraSize);
                Messages.Clear();
            };
            Find.Selector.ClearSelection();

            var s = OverlayProbe.Settings;
            s.vanillaZoneTypes = new List<string> { ZonePatterns.StockpileKey };
            ZoneFill.Apply();
            optOut = VanillaOverlayOptOut.Begin();
            foreach (var w in OverlayProbe.Shoot(ctx, "preview-vanilla", shots, 20)) yield return w;

            optOut.Dispose();
            optOut = default;
            s.vanillaZoneTypes = new List<string>();
            ZoneFill.Apply();
            foreach (var w in OverlayProbe.Shoot(ctx, "preview-ours", shots, 20)) yield return w;

            s.fillPatterns = true;
            ZonePatterns.SetPattern(ZonePatterns.StockpileKey, FillPattern.Crosshatch);
            ZoneFill.RebuildZoneMeshes();
            foreach (var w in OverlayProbe.Shoot(ctx, "preview-crosshatch", shots, 20)) yield return w;
        }
        finally
        {
            ModHarness.FrameHook = null;
            optOut.Dispose();
            OverlayProbe.ResetSettings();
            ZoneFill.Apply();
            if (zone?.Map != null) zone.Delete(playSound: false);
            Find.PlaySettings.showZones = showZones;
            Find.PlaySettings.autoHomeArea = autoHome;
            Prefs.AdaptiveTrainingEnabled = tutor;
            ctx.Setup("Developer put back the settings and removed the zone"); // not translated
        }

        var c2 = ctx.Begin("preview.shots").Observe("shots", shots.Count.ToString());
        c2.Evidence(string.Join(", ", shots));
        c2.Check(shots.Count == 3, "a preview screenshot was not written"); // not translated
    }

    private static void Daylight(Map map)
    {
        int dayTick = GenLocalDate.DayTick(map);
        const int Target = 11 * 2500;
        if (dayTick < 9 * 2500 || dayTick >= 15 * 2500)
            Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + (Target - dayTick + GenDate.TicksPerDay) % GenDate.TicksPerDay);
        map.weatherManager.curWeather = map.weatherManager.lastWeather = WeatherDefOf.Clear;
        map.weatherDecider.DisableRainFor(GenDate.TicksPerDay);
    }
}
