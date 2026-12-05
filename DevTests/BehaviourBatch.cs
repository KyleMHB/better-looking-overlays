using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using HarmonyLib;
using RimWorld;
using RimWorldDevTests;
using UnityEngine;
using Verse;

namespace BetterLookingOverlays.DevTests;

// The behaviours the store description and the spec promise, checked from the meshes and settings the mod builds rather
// than from screenshots: settings survive a save and reset cleanly, a zone's border follows its live colour, hidden zones
// draw nothing, edits on a section edge rebuild the neighbour, rounded corners swap vanilla's fill for ours, fill patterns
// follow their per-type choices, other mods' zone materials are left alone, the opt-out API and vanilla's own fall-through
// cases keep vanilla, the selected zone gets its thin line, floor labels track their zone and fade with zoom, a pen goes
// through the mod, and a saved game holds no trace of the mod. Mechanical: each case reads state, no screenshot.
public sealed class BehaviourBatch : Batch
{
    private static readonly Type zonesLayerType = AccessTools.TypeByName("Verse.SectionLayer_Zones");
    private static readonly IDictionary drawerCache = (IDictionary)AccessTools.Field(typeof(FieldEdgeDrawer), "cache").GetValue(null);
    private static readonly Type shapeKeyType = AccessTools.Inner(typeof(FieldEdgeDrawer), "ShapeKey");
    private static readonly Type entryType = AccessTools.Inner(typeof(FieldEdgeDrawer), "Entry");

    public override string Id => "blo-behaviour"; // not translated
    public override int SegmentCount => 2;
    public override IReadOnlyList<PlannedCase> Plan { get; } = new[]
    {
        new PlannedCase("behaviour.canary", Levels.Mechanical),
        new PlannedCase("settings.round-trip", Levels.Mechanical),
        new PlannedCase("settings.missing-patterns-load-empty", Levels.Mechanical),
        new PlannedCase("settings.reset-to-defaults", Levels.Mechanical),
        new PlannedCase("zones.border-follows-live-colour", Levels.Mechanical),
        new PlannedCase("zones.line-style-baked-into-border", Levels.Mechanical),
        new PlannedCase("zones.fill-alpha-follows-setting", Levels.Mechanical),
        new PlannedCase("zones.hidden-zone-draws-nothing", Levels.Mechanical),
        new PlannedCase("zones.edge-edit-dirties-neighbour-section", Levels.Mechanical),
        new PlannedCase("zones.rounded-corners-swap-the-fill", Levels.Mechanical),
        new PlannedCase("patterns.follow-the-toggle-and-choice", Levels.Mechanical),
        new PlannedCase("patterns.keys-and-fallbacks", Levels.Mechanical),
        new PlannedCase("zones.other-mods-materials-untouched", Levels.Mechanical),
        new PlannedCase("optout.scope-keeps-vanilla", Levels.Mechanical),
        new PlannedCase("optout.reachable-by-reflection", Levels.Mechanical),
        new PlannedCase("overlays.vanilla-fall-through", Levels.Mechanical),
        new PlannedCase("zones.selected-zone-thin-line", Levels.Mechanical),
        new PlannedCase("zones.selected-pattern-highlight", Levels.Mechanical),
        new PlannedCase("labels.anchor-follows-edits", Levels.Mechanical),
        new PlannedCase("labels.fade-with-zoom", Levels.Mechanical),
        new PlannedCase("overlays.pen-through-the-mod", Levels.Mechanical),
        new PlannedCase("save.no-mod-data", Levels.Mechanical),
        new PlannedCase("save.zones-draw-after-load", Levels.Mechanical),
    };

    private const string SaveName = "BloTest-no-mod-data"; // not translated
    private Map map;
    // Cases name cells from (20, 20) to (36, 44); they sit inside the cleared room at origin + (10..46, 10..60), since a
    // modpack's map can have rock or ruins anywhere outside it.
    private IntVec3 origin;
    private readonly List<Zone> zones = new List<Zone>();
    private readonly List<Thing> things = new List<Thing>();

    public override IEnumerable<Wait> Segment(int index, BatchContext ctx)
    {
        map = ctx.Map;
        return index == 0 ? Checks(ctx) : AfterLoad(ctx);
    }

    private IEnumerable<Wait> Checks(BatchContext ctx)
    {
        Kit.RemoveStartingColonists(ctx);
        CellRect room = OverlayProbe.ClearRoom(ctx, 60, 50);
        origin = new IntVec3(room.minX - 10, 0, room.minZ - 10);
        // The player's own saved settings are loaded at startup; every case starts from the shipped look.
        OverlayProbe.ResetSettings();
        Find.Selector.ClearSelection();
        bool showZones = Find.PlaySettings.showZones;
        Vector3 camPos = Find.CameraDriver.MapPosition.ToVector3();
        float camSize = Find.CameraDriver.RootSize;
        Find.PlaySettings.showZones = true;
        ctx.Setup("Developer reset the mod's settings to their defaults, showed zones and cleared the selection"); // not translated
        yield return Wait.Frames(3);

        try
        {
            Canary(ctx);
            if (ctx.Selected("settings.round-trip")) RoundTrip(ctx);
            if (ctx.Selected("settings.missing-patterns-load-empty")) MissingPatterns(ctx);
            if (ctx.Selected("settings.reset-to-defaults")) Reset(ctx);
            if (ctx.Selected("zones.border-follows-live-colour")) LiveColour(ctx);
            if (ctx.Selected("zones.line-style-baked-into-border")) LineStyleBaked(ctx);
            if (ctx.Selected("zones.fill-alpha-follows-setting")) FillAlpha(ctx);
            if (ctx.Selected("zones.hidden-zone-draws-nothing")) Hidden(ctx);
            if (ctx.Selected("zones.edge-edit-dirties-neighbour-section")) NeighbourSection(ctx);
            if (ctx.Selected("zones.rounded-corners-swap-the-fill")) RoundedFill(ctx);
            if (ctx.Selected("patterns.follow-the-toggle-and-choice")) Patterns(ctx);
            if (ctx.Selected("patterns.keys-and-fallbacks")) PatternKeys(ctx);
            if (ctx.Selected("zones.other-mods-materials-untouched")) OtherModsZones(ctx);
            if (ctx.Selected("optout.scope-keeps-vanilla")) OptOutScope(ctx);
            if (ctx.Selected("optout.reachable-by-reflection")) OptOutReflection(ctx);
            if (ctx.Selected("overlays.vanilla-fall-through")) FallThrough(ctx);
            if (ctx.Selected("zones.selected-zone-thin-line")) SelectedZone(ctx);
            if (ctx.Selected("zones.selected-pattern-highlight")) SelectedHighlight(ctx);
            if (ctx.Selected("labels.anchor-follows-edits")) LabelAnchor(ctx);
            if (ctx.Selected("labels.fade-with-zoom")) foreach (var w in LabelFade(ctx)) yield return w;
            if (ctx.Selected("overlays.pen-through-the-mod")) foreach (var w in Pen(ctx)) yield return w;
        }
        finally
        {
            ClearScene();
            OverlayProbe.ResetSettings();
            Find.PlaySettings.showZones = showZones;
            Find.CameraDriver.SetRootPosAndSize(camPos, camSize);
        }

        // ---- A saved game names none of the mod's types, so the mod can leave a save. The zone stays for after the load. --
        if (ctx.Selected("save.no-mod-data") || ctx.Selected("save.zones-draw-after-load"))
        {
            Zone kept = MakeStockpile(Rect(20, 40, 5, 4));
            ctx.Remember("keptCell", $"{kept.Cells[0].x},{kept.Cells[0].z}");
            ctx.Setup("Developer made a 5x4 stockpile at (20, 40) to check after the reload"); // not translated
            if (ctx.Selected("save.no-mod-data")) SaveHasNoModData(ctx);
        }
        yield return Wait.Reload();
    }

    // ---- behaviour.canary ------------------------------------------------------------------------------------------------
    private void Canary(BatchContext ctx)
    {
        var c = ctx.Begin("behaviour.canary");
        var fresh = new BetterLookingOverlaysSettings();
        c.Observe("mapSize", map.Size.x).Observe("differences", string.Join(", ", Differences(OverlayProbe.Settings, fresh)));
        c.Step(map != null && Current.ProgramState == ProgramState.Playing, "a colony map is loaded and playing");
        c.Step(!Differences(OverlayProbe.Settings, fresh).Any(), "the live settings equal a freshly made settings object after reset");
        Zone zone = MakeStockpile(Rect(20, 20, 4, 4));
        int verts = Regen(SectionOf(zone), typeof(SectionLayer_ZoneBorders)).verts;
        c.Observe("borderVerts", verts);
        c.Step(verts > 0, "a new 4x4 stockpile gets a border mesh from the mod's zone layer");
        Drop(zone);
        c.Conclude();
    }

    // ---- settings.round-trip ----------------------------------------------------------------------------------------------
    private void RoundTrip(BatchContext ctx)
    {
        var c = ctx.Begin("settings.round-trip");
        string path = Path.Combine(OverlayProbe.RunDir(), "blo-settings-roundtrip.xml"); // not translated
        var saved = NonDefault();
        try
        {
            Scribe.saver.InitSaving(path, "SettingsBlock");
            try { Scribe_Deep.Look(ref saved, "ModSettings"); }
            finally { Scribe.saver.FinalizeSaving(); }
            BetterLookingOverlaysSettings loaded = Load(path);
            var diff = loaded == null ? new List<string> { "nothing loaded" } : Differences(loaded, NonDefault()).ToList();
            c.Evidence("saved to " + path).Observe("differences", string.Join(", ", diff));
            c.Step(loaded != null, "the saved settings file loads back");
            c.Step(diff.Count == 0, "every option, including the line style and a per-type pattern, loads back as it was saved");
        }
        finally { TryDelete(path); }
        c.Conclude();
    }

    // ---- settings.missing-patterns-load-empty ----------------------------------------------------------------------------
    // A settings file written before patterns existed has no zonePatterns node; the guard must leave an empty dictionary.
    private void MissingPatterns(BatchContext ctx)
    {
        var c = ctx.Begin("settings.missing-patterns-load-empty");
        string path = Path.Combine(OverlayProbe.RunDir(), "blo-settings-old.xml"); // not translated
        try
        {
            File.WriteAllText(path, "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<SettingsBlock><ModSettings><floorLabels>True</floorLabels></ModSettings></SettingsBlock>\n"); // not translated
            BetterLookingOverlaysSettings loaded = Load(path);
            c.Observe("zonePatterns", loaded?.zonePatterns == null ? "null" : loaded.zonePatterns.Count.ToString());
            c.Step(loaded != null && loaded.zoneNames == ZoneNameMode.Always, "an old file with only floorLabels loads, and zone names come back as Always");
            c.Step(loaded?.zonePatterns != null && loaded.zonePatterns.Count == 0, "its missing zone patterns load as an empty choice list, not null");
            ZonePatterns.SetPattern(ZonePatterns.GrowingKey, FillPattern.None); // the live path also copes with a choice being written
            c.Step(ZonePatterns.PatternFor(ZonePatterns.GrowingKey) == FillPattern.None, "a choice can be written after that load");
        }
        finally
        {
            TryDelete(path);
            OverlayProbe.Settings.zonePatterns = new Dictionary<string, string>();
        }
        c.Conclude();
    }

    // ---- settings.reset-to-defaults ---------------------------------------------------------------------------------------
    private void Reset(BatchContext ctx)
    {
        var c = ctx.Begin("settings.reset-to-defaults");
        var s = NonDefault();
        int changed = Differences(s, new BetterLookingOverlaysSettings()).Count();
        s.ResetToDefaults();
        var left = Differences(s, new BetterLookingOverlaysSettings()).ToList();
        c.Observe("optionsChangedBefore", changed).Observe("stillDifferent", string.Join(", ", left));
        c.Step(changed >= 9, $"the test settings differ from the defaults in every option ({changed})");
        c.Step(left.Count == 0, "Reset to defaults puts every option back, the per-type patterns included");
        c.Conclude();
    }

    // ---- zones.border-follows-live-colour ---------------------------------------------------------------------------------
    private void LiveColour(BatchContext ctx)
    {
        var c = ctx.Begin("zones.border-follows-live-colour");
        Zone zone = MakeStockpile(Rect(20, 20, 4, 4));
        Section section = SectionOf(zone);
        Color before = BorderColour(zone.color);
        c.Step(HasSubMesh(Regen(section, typeof(SectionLayer_ZoneBorders)).layer, m => Near(m.color, before)),
            "the border is drawn in the zone's own colour, muted, at full strength");
        zone.color = new Color(0.15f, 0.75f, 0.35f, 0.09f);
        Color after = BorderColour(zone.color);
        var layer = Regen(section, typeof(SectionLayer_ZoneBorders)).layer;
        c.Observe("before", before).Observe("after", after);
        c.Step(HasSubMesh(layer, m => Near(m.color, after)), "after the colour changes, the rebuilt border uses the new colour");
        c.Step(!HasSubMesh(layer, m => Near(m.color, before)), "and no border submesh keeps the old colour");
        Drop(zone);
        c.Conclude();
    }

    // ---- zones.line-style-baked-into-border -------------------------------------------------------------------------------
    private void LineStyleBaked(BatchContext ctx)
    {
        var c = ctx.Begin("zones.line-style-baked-into-border");
        Zone zone = MakeStockpile(Rect(20, 20, 4, 4));
        Section section = SectionOf(zone);
        try
        {
            foreach (LineStyle style in Enum.GetValues(typeof(LineStyle)))
            {
                OverlayProbe.Settings.lineStyle = style;
                var layer = Regen(section, typeof(SectionLayer_ZoneBorders)).layer;
                c.Step(HasSubMesh(layer, m => m.mainTexture == OverlayTextures.ZoneBorderFor(style)), $"with {style} the border uses the {style} texture");
            }
        }
        finally
        {
            OverlayProbe.Settings.lineStyle = LineStyle.Solid;
            Drop(zone);
        }
        c.Conclude();
    }

    // ---- zones.fill-alpha-follows-setting ---------------------------------------------------------------------------------
    private void FillAlpha(BatchContext ctx)
    {
        var c = ctx.Begin("zones.fill-alpha-follows-setting");
        Zone zone = MakeStockpile(Rect(20, 20, 4, 4));
        try
        {
            float a0 = zone.Material.color.a;
            OverlayProbe.Settings.zoneFill = 0.3f;
            ZoneFill.Apply();
            float a1 = zone.Material.color.a;
            c.Observe("fillAlphaDefault", a0).Observe("fillAlphaAt30", a1);
            c.Step(Mathf.Abs(a0 - BetterLookingOverlaysSettings.DefaultZoneFill) < 0.01f, "a new zone's fill uses the default 9% alpha");
            c.Step(Mathf.Abs(a1 - 0.3f) < 0.01f, "after the zone fill is set to 30%, the existing zone's fill material uses 30%");
            c.Step(Near(zone.Material.color, new Color(zone.color.r, zone.color.g, zone.color.b, a1)), "the fill keeps the zone's own colour");
        }
        finally
        {
            OverlayProbe.Settings.zoneFill = BetterLookingOverlaysSettings.DefaultZoneFill;
            ZoneFill.Apply();
            Drop(zone);
        }
        c.Conclude();
    }

    // ---- zones.hidden-zone-draws-nothing ----------------------------------------------------------------------------------
    private void Hidden(BatchContext ctx)
    {
        var c = ctx.Begin("zones.hidden-zone-draws-nothing");
        Zone zone = MakeStockpile(Rect(20, 20, 4, 4));
        Section section = SectionOf(zone);
        OverlayProbe.Settings.fillPatterns = true;
        try
        {
            int shown = Regen(section, typeof(SectionLayer_ZoneBorders)).verts;
            int shownPattern = Regen(section, typeof(SectionLayer_ZonePatterns)).verts;
            zone.Hidden = true;
            int hidden = Regen(section, typeof(SectionLayer_ZoneBorders)).verts;
            int hiddenPattern = Regen(section, typeof(SectionLayer_ZonePatterns)).verts;
            zone.Hidden = false;
            int again = Regen(section, typeof(SectionLayer_ZoneBorders)).verts;
            c.Observe("borderVertsShown", shown).Observe("borderVertsHidden", hidden).Observe("borderVertsShownAgain", again)
                .Observe("patternVertsShown", shownPattern).Observe("patternVertsHidden", hiddenPattern);
            c.Step(shown > 0 && shownPattern > 0, "a shown stockpile has a border and, with patterns on, a pattern");
            c.Step(hidden == 0 && hiddenPattern == 0, "hidden, it has neither");
            c.Step(again == shown, "shown again, its border comes back the same size");
        }
        finally
        {
            OverlayProbe.Settings.fillPatterns = false;
            Drop(zone);
        }
        c.Conclude();
    }

    // ---- zones.edge-edit-dirties-neighbour-section ------------------------------------------------------------------------
    private void NeighbourSection(BatchContext ctx)
    {
        var c = ctx.Begin("zones.edge-edit-dirties-neighbour-section");
        int size = Section.Size;
        // The last column of a section inside the cleared room, and the section to its right. The rows z - 1 to z + 4 sit
        // inside one section row, so no edit dirties the section above or below instead of the one watched.
        int edgeX = (origin.x + 10) / size * size + 2 * size - 1;
        int z = (origin.z + 10 + size - 1) / size * size + 4;
        Section own = map.mapDrawer.SectionAt(new IntVec3(edgeX, 0, z));
        Section next = map.mapDrawer.SectionAt(new IntVec3(edgeX + 1, 0, z));
        Zone zone = MakeStockpile(new CellRect(edgeX - 3, z, 3, 3));
        ulong flag = MapMeshFlagDefOf.Zone;

        own.dirtyFlags = 0; next.dirtyFlags = 0;
        zone.AddCell(new IntVec3(edgeX - 1, 0, z + 3)); // interior: its neighbours are all in its own section
        bool interiorOwn = (own.dirtyFlags & flag) != 0, interiorNext = (next.dirtyFlags & flag) != 0;

        own.dirtyFlags = 0; next.dirtyFlags = 0;
        zone.AddCell(new IntVec3(edgeX, 0, z + 1));
        bool edgeOwn = (own.dirtyFlags & flag) != 0, edgeNext = (next.dirtyFlags & flag) != 0;

        own.dirtyFlags = 0; next.dirtyFlags = 0;
        zone.RemoveCell(new IntVec3(edgeX, 0, z + 1));
        bool removeNext = (next.dirtyFlags & flag) != 0;

        c.Observe("interiorAdd", $"own {interiorOwn}, next {interiorNext}").Observe("edgeAdd", $"own {edgeOwn}, next {edgeNext}").Observe("edgeRemoveNext", removeNext);
        c.Step(interiorOwn && !interiorNext, "adding a cell inside a section dirties that section's zone mesh only");
        c.Step(edgeOwn && edgeNext, "adding a cell on the section's edge also dirties the section next door");
        c.Step(removeNext, "removing that edge cell dirties the section next door too");
        Drop(zone);
        c.Conclude();
    }

    // ---- zones.rounded-corners-swap-the-fill ------------------------------------------------------------------------------
    private void RoundedFill(BatchContext ctx)
    {
        var c = ctx.Begin("zones.rounded-corners-swap-the-fill");
        if (zonesLayerType == null) { c.EnvironmentUnavailable("Verse.SectionLayer_Zones not found in this game"); return; }
        Zone zone = MakeStockpile(Rect(20, 20, 4, 4));
        Section section = SectionOf(zone);
        try
        {
            int squareVanilla = Regen(section, zonesLayerType).verts;
            bool squareOurs = HasSubMesh(Regen(section, typeof(SectionLayer_ZoneBorders)).layer, m => m == zone.Material);
            OverlayProbe.Settings.roundedCorners = true;
            int roundVanilla = Regen(section, zonesLayerType).verts;
            bool roundOurs = HasSubMesh(Regen(section, typeof(SectionLayer_ZoneBorders)).layer, m => m == zone.Material);
            c.Observe("vanillaFillVertsSquare", squareVanilla).Observe("vanillaFillVertsRounded", roundVanilla)
                .Observe("ourFillSquare", squareOurs).Observe("ourFillRounded", roundOurs);
            c.Step(squareVanilla > 0 && !squareOurs, "with square corners, vanilla draws the zone fill and the mod's layer does not");
            c.Step(roundVanilla == 0 && roundOurs, "with rounded corners, vanilla's fill is empty and the mod's layer draws it with the zone's material");
        }
        finally
        {
            OverlayProbe.Settings.roundedCorners = false;
            Regen(section, zonesLayerType);
            Drop(zone);
        }
        c.Conclude();
    }

    // ---- patterns.follow-the-toggle-and-choice ----------------------------------------------------------------------------
    private void Patterns(BatchContext ctx)
    {
        var c = ctx.Begin("patterns.follow-the-toggle-and-choice");
        Zone zone = MakeGrowing(Rect(20, 20, 4, 4));
        Section section = SectionOf(zone);
        try
        {
            int off = Regen(section, typeof(SectionLayer_ZonePatterns)).verts;
            OverlayProbe.Settings.fillPatterns = true;
            var on = Regen(section, typeof(SectionLayer_ZonePatterns));
            bool dots = HasSubMesh(on.layer, m => m.mainTexture == PatternTextures.For(FillPattern.Dots));
            ZonePatterns.SetPattern(ZonePatterns.GrowingKey, FillPattern.Diagonal);
            bool diagonal = HasSubMesh(Regen(section, typeof(SectionLayer_ZonePatterns)).layer, m => m.mainTexture == PatternTextures.For(FillPattern.Diagonal));
            ZonePatterns.SetPattern(ZonePatterns.GrowingKey, FillPattern.None);
            int none = Regen(section, typeof(SectionLayer_ZonePatterns)).verts;
            c.Observe("vertsOff", off).Observe("vertsOn", on.verts).Observe("vertsNone", none);
            c.Step(off == 0, "with fill patterns off, a growing zone has no pattern mesh");
            c.Step(on.verts > 0 && dots, "turned on, it gets its default dots pattern");
            c.Step(diagonal, "choosing diagonal for growing zones switches its pattern to diagonal");
            c.Step(none == 0, "choosing none for growing zones leaves no pattern mesh");
        }
        finally
        {
            OverlayProbe.Settings.fillPatterns = false;
            OverlayProbe.Settings.zonePatterns = new Dictionary<string, string>();
            Drop(zone);
        }
        c.Conclude();
    }

    // ---- patterns.keys-and-fallbacks --------------------------------------------------------------------------------------
    private void PatternKeys(BatchContext ctx)
    {
        var c = ctx.Begin("patterns.keys-and-fallbacks");
        Zone stockpile = MakeStockpile(Rect(20, 20, 2, 2));
        var dump = new Zone_Stockpile(StorageSettingsPreset.DumpingStockpile, map.zoneManager);
        map.zoneManager.RegisterZone(dump);
        zones.Add(dump);
        dump.AddCell(At(25, 20));
        Zone growing = MakeGrowing(Rect(28, 20, 2, 2));
        try
        {
            c.Observe("stockpileKey", ZonePatterns.KeyFor(stockpile)).Observe("dumpingKey", ZonePatterns.KeyFor(dump)).Observe("growingKey", ZonePatterns.KeyFor(growing));
            c.Step(ZonePatterns.KeyFor(stockpile) == ZonePatterns.StockpileKey, "a stockpile's pattern key is the stockpile type");
            c.Step(ZonePatterns.KeyFor(dump) == ZonePatterns.DumpingKey, "a dumping stockpile gets the dumping key of its own");
            c.Step(ZonePatterns.KeyFor(growing) == ZonePatterns.GrowingKey, "a growing zone's key is the growing type");
            c.Step(ZonePatterns.PatternFor(ZonePatterns.StockpileKey) == FillPattern.Crosshatch && ZonePatterns.PatternFor(ZonePatterns.DumpingKey) == FillPattern.Diagonal
                && ZonePatterns.PatternFor(ZonePatterns.GrowingKey) == FillPattern.Dots && ZonePatterns.PatternFor(ZonePatterns.FishingKey) == FillPattern.Waves,
                "with no choices, the defaults are crosshatch, diagonal, dots and waves");
            c.Step(ZonePatterns.PatternFor("Some.Other.Zone") == FillPattern.None, "a zone type with no default and no choice has no pattern");
            OverlayProbe.Settings.zonePatterns[ZonePatterns.StockpileKey] = "NotAPattern"; // not translated
            c.Step(ZonePatterns.PatternFor(ZonePatterns.StockpileKey) == FillPattern.Crosshatch, "a choice saved under an unknown pattern name falls back to the type's default");
            OverlayProbe.Settings.zonePatterns = null;
            c.Step(ZonePatterns.PatternFor(ZonePatterns.StockpileKey) == FillPattern.Crosshatch, "a missing choice list falls back to the default");
            ZonePatterns.SetPattern(ZonePatterns.StockpileKey, FillPattern.Dots);
            c.Step(ZonePatterns.PatternFor(ZonePatterns.StockpileKey) == FillPattern.Dots, "a choice set after that is kept");
        }
        finally
        {
            OverlayProbe.Settings.zonePatterns = new Dictionary<string, string>();
            Drop(stockpile); Drop(dump); Drop(growing);
        }
        c.Conclude();
    }

    // ---- zones.other-mods-materials-untouched -----------------------------------------------------------------------------
    private void OtherModsZones(BatchContext ctx)
    {
        var c = ctx.Begin("zones.other-mods-materials-untouched");
        var own = new TestZoneWithOwnMaterial(map.zoneManager);
        var plain = new TestZoneWithVanillaMaterial(map.zoneManager);
        Material ownMaterial = own.Material, plainMaterial = plain.Material;
        c.Observe("ownMaterialAlpha", ownMaterial.color.a).Observe("plainMaterialAlpha", plainMaterial.color.a);
        c.Step(!ZoneFill.UsesVanillaMaterial(own), "a mod zone type that overrides CreateMaterial is recognised as having its own look");
        c.Step(ownMaterial == TestZoneWithOwnMaterial.Look, "and its material is the one it made, not replaced by the mod's fill");
        c.Step(ZoneFill.UsesVanillaMaterial(plain), "a mod zone type that does not override it is treated as vanilla");
        c.Step(Mathf.Abs(plainMaterial.color.a - OverlayProbe.Settings.zoneFill) < 0.01f, "and its fill gets the mod's zone fill alpha");
        c.Step(ZonePatterns.KeyFor(plain) == typeof(TestZoneWithVanillaMaterial).FullName && ZonePatterns.PatternFor(ZonePatterns.KeyFor(plain)) == FillPattern.None,
            "a mod zone type's pattern key is its class name, with no pattern by default");
        c.Conclude();
    }

    // ---- optout.scope-keeps-vanilla ---------------------------------------------------------------------------------------
    private void OptOutScope(BatchContext ctx)
    {
        var c = ctx.Begin("optout.scope-keeps-vanilla");
        List<IntVec3> cells = Rect(30, 30, 3, 2).Cells.ToList();
        OverlayProbe.ClearCache();
        using (VanillaOverlayOptOut.Begin()) GenDraw.DrawFieldEdges(cells, Color.white, null, null, 2900);
        int inside = OverlayProbe.CachedMeshes;
        GenDraw.DrawFieldEdges(cells, Color.white, null, null, 2900);
        int outside = OverlayProbe.CachedMeshes;
        c.Observe("meshesInsideScope", inside).Observe("meshesAfterScope", outside);
        c.Step(inside == 0, "a field edge drawn inside an opt-out scope puts no mesh through the mod's drawer");
        c.Step(outside == 1, "the same field edge after the scope closes does");

        var a = VanillaOverlayOptOut.Begin();
        var b = VanillaOverlayOptOut.Begin();
        b.Dispose();
        bool afterInner = VanillaOverlayOptOut.IsActive;
        b.Dispose();
        bool afterSecondDispose = VanillaOverlayOptOut.IsActive;
        default(VanillaOverlayOptOut.Scope).Dispose();
        bool afterDefault = VanillaOverlayOptOut.IsActive;
        a.Dispose();
        bool afterOuter = VanillaOverlayOptOut.IsActive;
        c.Step(afterInner, "closing an inner scope leaves the outer one open (scopes nest)");
        c.Step(afterSecondDispose, "disposing a scope a second time changes nothing");
        c.Step(afterDefault, "disposing a default scope changes nothing");
        c.Step(!afterOuter, "closing the outer scope turns the opt-out off");
        c.Conclude();
    }

    // ---- optout.reachable-by-reflection -----------------------------------------------------------------------------------
    // Other mods are told to call it without a compile-time reference.
    private void OptOutReflection(BatchContext ctx)
    {
        var c = ctx.Begin("optout.reachable-by-reflection");
        Type type = AccessTools.TypeByName("BetterLookingOverlays.VanillaOverlayOptOut");
        var begin = type?.GetMethod("Begin", Type.EmptyTypes);
        c.Step(begin != null && begin.IsPublic && begin.IsStatic, "BetterLookingOverlays.VanillaOverlayOptOut.Begin is found by name, public and static");
        if (begin != null)
        {
            object scope = begin.Invoke(null, null);
            bool active = VanillaOverlayOptOut.IsActive;
            (scope as IDisposable)?.Dispose();
            c.Step(scope is IDisposable && active, "its result is an IDisposable and opens the scope");
            c.Step(!VanillaOverlayOptOut.IsActive, "disposing it through IDisposable closes the scope");
        }
        c.Conclude();
    }

    // ---- overlays.vanilla-fall-through ------------------------------------------------------------------------------------
    // Field edges with an altitude offset or ignored border cells (substructure footprints) stay vanilla. A ring with a
    // predicate skips the mod's ring cache, but vanilla builds its cells and calls DrawFieldEdges, so it is still outlined.
    private void FallThrough(BatchContext ctx)
    {
        var c = ctx.Begin("overlays.vanilla-fall-through");
        IntVec3 centre = At(35, 30);
        List<IntVec3> cells = Rect(30, 30, 4, 3).Cells.ToList();
        (string what, Action draw, bool vanilla)[] calls =
        {
            ("a radius ring with a cell predicate", () => GenDraw.DrawRadiusRing(centre, 6.9f, Color.white, _ => true), false),
            ("the same ring without a predicate", () => GenDraw.DrawRadiusRing(centre, 6.9f, Color.white), false),
            ("a field edge with an altitude offset", () => GenDraw.DrawFieldEdges(cells, Color.white, 0.1f, null, 2900), true),
            ("a field edge with ignored border cells", () => GenDraw.DrawFieldEdges(cells, Color.white, null, new HashSet<IntVec3>(), 2900), true),
            ("the same field edge with neither", () => GenDraw.DrawFieldEdges(cells, Color.white, null, null, 2900), false),
        };
        foreach (var (what, draw, vanilla) in calls)
        {
            OverlayProbe.ClearCache();
            draw();
            int n = OverlayProbe.CachedMeshes;
            c.Observe(what, n);
            c.Step(vanilla ? n == 0 : n >= 1, vanilla ? what + " keeps vanilla's strips" : what + " goes through the mod's drawer");
        }
        c.Conclude();
    }

    // ---- zones.selected-zone-thin-line ------------------------------------------------------------------------------------
    private void SelectedZone(BatchContext ctx)
    {
        var c = ctx.Begin("zones.selected-zone-thin-line");
        Zone zone = MakeStockpile(Rect(30, 30, 4, 3));
        try
        {
            Find.Selector.Select(zone, playSound: false, forceDesignatorDeselect: false);
            OverlayProbe.ClearCache();
            GenDraw.DrawFieldEdges(zone.Cells, Color.white, null, null, 2900);
            var selected = Entries();
            OverlayProbe.ClearCache();
            GenDraw.DrawFieldEdges(zone.Cells.ToList(), Color.white, null, null, 2900); // the same cells, but not the zone's own list
            var other = Entries();
            c.Observe("selectedDepth", selected.Select(e => e.depth).FirstOrDefault()).Observe("otherDepth", other.Select(e => e.depth).FirstOrDefault());
            c.Step(selected.Count == 1 && Mathf.Approximately(selected[0].depth, OverlayTextures.SelectedZoneDepth),
                "the selected zone's own cells are drawn as the selected line and glow");
            c.Step(other.Count == 1 && Mathf.Approximately(other[0].depth, OverlayTextures.ZoneBorderWidth + OverlayTextures.ZoneGlowWidth),
                "a copy of the same cells is drawn with the overlay's border and glow");
        }
        finally
        {
            Find.Selector.ClearSelection();
            Drop(zone);
        }
        c.Conclude();
    }

    // ---- zones.selected-pattern-highlight ---------------------------------------------------------------------------------
    private void SelectedHighlight(BatchContext ctx)
    {
        var c = ctx.Begin("zones.selected-pattern-highlight");
        Zone zone = MakeStockpile(Rect(30, 30, 4, 3));
        try
        {
            Find.Selector.Select(zone, playSound: false, forceDesignatorDeselect: false);
            bool Fill(bool patterns, bool highlight)
            {
                OverlayProbe.Settings.fillPatterns = patterns;
                OverlayProbe.Settings.highlightSelectedPattern = highlight;
                OverlayProbe.ClearCache();
                GenDraw.DrawFieldEdges(zone.Cells, Color.white, null, null, 2900);
                return Entries().Any(e => e.fillBuilt);
            }
            bool neither = Fill(false, false), highlightOnly = Fill(false, true), patternsOnly = Fill(true, false), both = Fill(true, true);
            c.Observe("fill", $"neither {neither}, highlight only {highlightOnly}, patterns only {patternsOnly}, both {both}");
            c.Step(!neither && !highlightOnly && !patternsOnly, "the selected line has no pattern unless both fill patterns and the highlight are on");
            c.Step(both, "with both on, the selected zone's pattern is drawn again under its line");
            c.Step(ZonePatterns.SelectedPatternFor(zone) == FillPattern.Crosshatch, "the highlighted pattern is the stockpile's own crosshatch");
        }
        finally
        {
            OverlayProbe.Settings.fillPatterns = false;
            OverlayProbe.Settings.highlightSelectedPattern = false;
            Find.Selector.ClearSelection();
            Drop(zone);
        }
        c.Conclude();
    }

    // ---- labels.anchor-follows-edits --------------------------------------------------------------------------------------
    private void LabelAnchor(BatchContext ctx)
    {
        var c = ctx.Begin("labels.anchor-follows-edits");
        var anchorCell = AccessTools.MethodDelegate<Func<Zone, IntVec3>>(AccessTools.Method(typeof(FloorLabels), "AnchorCell"));
        Zone zone = MakeStockpile(Rect(30, 30, 4, 3));
        IntVec3 first = anchorCell(zone);
        IntVec3 above = At(32, 33);
        zone.AddCell(above);
        IntVec3 grown = anchorCell(zone);
        zone.RemoveCell(above);
        IntVec3 shrunk = anchorCell(zone);
        c.Observe("anchor", first).Observe("afterAdd", grown).Observe("afterRemove", shrunk);
        c.Step(first == At(30, 32), "a rectangular zone's label sits in its top-left cell");
        c.Step(grown == above, "adding a cell above the zone moves the label to it");
        c.Step(shrunk == first, "removing that cell moves the label back");
        Drop(zone);
        c.Conclude();
    }

    // ---- labels.fade-with-zoom --------------------------------------------------------------------------------------------
    private IEnumerable<Wait> LabelFade(BatchContext ctx)
    {
        var c = ctx.Begin("labels.fade-with-zoom");
        var fade = AccessTools.MethodDelegate<Func<float>>(AccessTools.Method(typeof(FloorLabels), "FadeAlpha"));
        var sizes = new[] { 15f, 33f, 55f };
        var alphas = new List<float>();
        foreach (float size in sizes)
        {
            Find.CameraDriver.SetRootPosAndSize(map.Center.ToVector3(), size);
            yield return Wait.Frames(3);
            alphas.Add(fade());
            c.Observe($"alphaAtRootSize{size}", alphas.Last()).Observe($"rootSizeSet{size}", Find.CameraDriver.RootSize);
        }
        c.Step(alphas[0] > 0.99f, "zoomed in (root size 15), labels are fully opaque");
        c.Step(alphas[1] > 0.02f && alphas[1] < 0.98f, "halfway (root size 33), they are part faded");
        c.Step(alphas[2] < 0.02f, "zoomed out (root size 55), they are gone");
        c.Conclude();
    }

    // ---- overlays.pen-through-the-mod -------------------------------------------------------------------------------------
    private IEnumerable<Wait> Pen(BatchContext ctx)
    {
        var c = ctx.Begin("overlays.pen-through-the-mod");
        ThingDef markerDef = Kit.DefOrNull("PenMarker"), fenceDef = Kit.DefOrNull("Fence");
        if (markerDef == null || fenceDef == null) { c.EnvironmentUnavailable("PenMarker or Fence def not found in this game"); yield break; }
        var pen = Rect(26, 20, 10, 8);
        foreach (IntVec3 cell in pen.EdgeCells) TryPlace(ctx, fenceDef, cell);
        Thing marker = TryPlace(ctx, markerDef, new IntVec3(pen.minX + 2, 0, pen.minZ + 2));
        if (marker == null) { c.SetupFailed("the pen marker could not be placed"); yield break; }
        Find.CameraDriver.SetRootPosAndSize(pen.CenterVector3, 20f);
        yield return Wait.Ticks(30);
        OverlayProbe.DismissPopups(ctx);
        OverlayProbe.ClearCache();
        yield return Wait.Frames(5);
        int unselected = OverlayProbe.UsedThisFrame(within: 4);
        Find.Selector.Select(marker, playSound: false, forceDesignatorDeselect: false);
        yield return Wait.Frames(5);
        int selected = OverlayProbe.UsedThisFrame(within: 4);
        Find.Selector.ClearSelection();
        c.Observe("meshesUnselected", unselected).Observe("meshesSelected", selected);
        c.Step(unselected == 0, "with nothing selected, no overlay goes through the mod's drawer");
        c.Step(selected >= 1, "with the pen marker selected, the pen's outline goes through the mod's drawer");
        c.Conclude();
    }

    // ---- save.no-mod-data -------------------------------------------------------------------------------------------------
    private void SaveHasNoModData(BatchContext ctx)
    {
        var c = ctx.Begin("save.no-mod-data");
        string path = GenFilePaths.FilePathForSavedGame(SaveName);
        try
        {
            GameDataSaveLoader.SaveGame(SaveName);
            string text = File.Exists(path) ? File.ReadAllText(path) : null;
            c.Step(text != null, "the colony saves to a file");
            if (text != null)
            {
                // The meta header lists the active mods by package id and name; anything else naming the mod is save data.
                string body = Regex.Replace(text, @"<meta>.*?</meta>", "", RegexOptions.Singleline);
                int types = Regex.Matches(body, "BetterLookingOverlays").Count;
                int ids = Regex.Matches(body, "kylemhb\\.betterlookingoverlays", RegexOptions.IgnoreCase).Count;
                c.Observe("saveBytes", text.Length).Observe("modTypeMentions", types).Observe("modIdMentions", ids);
                c.Step(text.Contains("Zone_Stockpile"), "the save holds the test stockpile (the check reads the right file)");
                c.Step(types == 0 && ids == 0, "outside the mod list, the save never names the mod or its types");
            }
        }
        finally { TryDelete(path); }
        c.Conclude();
    }

    // ---- save.zones-draw-after-load (segment 2) ---------------------------------------------------------------------------
    private IEnumerable<Wait> AfterLoad(BatchContext ctx)
    {
        yield return Wait.Frames(3);
        if (!ctx.Selected("save.zones-draw-after-load")) yield break;
        var c = ctx.Begin("save.zones-draw-after-load");
        string[] xz = (ctx.Recall("keptCell") ?? "").Split(',');
        if (xz.Length != 2) { c.SetupFailed("the kept stockpile's cell was not remembered before the reload"); yield break; }
        var cell = new IntVec3(int.Parse(xz[0]), 0, int.Parse(xz[1]));
        Zone zone = map.zoneManager.ZoneAt(cell);
        c.Step(zone is Zone_Stockpile, "the stockpile made before the reload is still there");
        if (zone != null)
        {
            var (layer, verts) = Regen(map.mapDrawer.SectionAt(cell), typeof(SectionLayer_ZoneBorders));
            c.Observe("borderVerts", verts);
            c.Step(verts > 0 && HasSubMesh(layer, m => Near(m.color, BorderColour(zone.color))), "after the load, it gets the mod's border in its own colour");
            c.Step(Mathf.Abs(zone.Material.color.a - OverlayProbe.Settings.zoneFill) < 0.01f, "and its fill uses the mod's fill alpha");
            zone.Delete(playSound: false);
        }
        c.Conclude();
    }

    // ---- helpers --------------------------------------------------------------------------------------------------------

    private static BetterLookingOverlaysSettings NonDefault() => new BetterLookingOverlaysSettings
    {
        zoneFill = 0.31f, overlayFill = 0.42f, areaFill = 0.53f, lineStyle = LineStyle.Dotted, zoneNames = ZoneNameMode.Always,
        roundedCorners = true, fillPatterns = true, highlightSelectedPattern = true,
        zonePatterns = new Dictionary<string, string> { { ZonePatterns.StockpileKey, nameof(FillPattern.Waves) } },
    };

    private static IEnumerable<string> Differences(BetterLookingOverlaysSettings a, BetterLookingOverlaysSettings b)
    {
        if (!Mathf.Approximately(a.zoneFill, b.zoneFill)) yield return "zoneFill";
        if (!Mathf.Approximately(a.overlayFill, b.overlayFill)) yield return "overlayFill";
        if (!Mathf.Approximately(a.areaFill, b.areaFill)) yield return "areaFill";
        if (a.lineStyle != b.lineStyle) yield return "lineStyle";
        if (a.zoneNames != b.zoneNames) yield return "zoneNames";
        if (a.roundedCorners != b.roundedCorners) yield return "roundedCorners";
        if (a.fillPatterns != b.fillPatterns) yield return "fillPatterns";
        if (a.highlightSelectedPattern != b.highlightSelectedPattern) yield return "highlightSelectedPattern";
        var pa = a.zonePatterns ?? new Dictionary<string, string>();
        var pb = b.zonePatterns ?? new Dictionary<string, string>();
        if (pa.Count != pb.Count || pa.Any(kv => !pb.TryGetValue(kv.Key, out string v) || v != kv.Value)) yield return "zonePatterns";
    }

    // Loads a settings file the way the game loads mod settings.
    private static BetterLookingOverlaysSettings Load(string path)
    {
        BetterLookingOverlaysSettings loaded = null;
        Scribe.loader.InitLoading(path);
        try
        {
            Scribe_Deep.Look(ref loaded, "ModSettings");
            Scribe.loader.FinalizeLoading();
        }
        catch
        {
            Scribe.ForceStop();
            throw;
        }
        return loaded;
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch (IOException) { }
    }

    private Zone MakeStockpile(CellRect rect) => Register(new Zone_Stockpile(StorageSettingsPreset.DefaultStockpile, map.zoneManager), rect);
    private Zone MakeGrowing(CellRect rect) => Register(new Zone_Growing(map.zoneManager), rect);

    private Zone Register(Zone zone, CellRect rect)
    {
        map.zoneManager.RegisterZone(zone);
        foreach (IntVec3 c in rect) zone.AddCell(c);
        zones.Add(zone);
        return zone;
    }

    private void Drop(Zone zone)
    {
        if (zone?.Map != null) zone.Delete(playSound: false);
        zones.Remove(zone);
    }

    private Thing TryPlace(BatchContext ctx, ThingDef def, IntVec3 cell)
    {
        try
        {
            Thing t = Kit.Place(ctx, def, cell, Rot4.North, null, quiet: true);
            things.Add(t);
            return t;
        }
        catch (SetupException) { return null; }
    }

    private void ClearScene()
    {
        Find.Selector.ClearSelection();
        foreach (Zone zone in zones.ToList()) if (zone.Map != null) zone.Delete(playSound: false);
        zones.Clear();
        foreach (Thing t in things) if (t != null && !t.Destroyed) t.Destroy();
        things.Clear();
    }

    private CellRect Rect(int x, int z, int width, int height) => new CellRect(origin.x + x, origin.z + z, width, height);
    private IntVec3 At(int x, int z) => new IntVec3(origin.x + x, 0, origin.z + z);

    private Section SectionOf(Zone zone) => map.mapDrawer.SectionAt(zone.Cells[0]);

    // Rebuilds one layer of a section now and counts its vertices.
    private static (SectionLayer layer, int verts) Regen(Section section, Type layerType)
    {
        SectionLayer layer = section.GetLayer(layerType);
        section.RegenerateSingleLayer(layer);
        int verts = layer.subMeshes.Where(m => m.finalized && !m.disabled && m.mesh != null).Sum(m => m.mesh.vertexCount);
        return (layer, verts);
    }

    private static bool HasSubMesh(SectionLayer layer, Func<Material, bool> match) =>
        layer.subMeshes.Any(m => m.finalized && !m.disabled && m.mesh != null && m.mesh.vertexCount > 0 && match(m.material));

    private static Color BorderColour(Color zoneColour)
    {
        zoneColour.a = 1f;
        return OverlayTextures.Mute(zoneColour);
    }

    private static bool Near(Color a, Color b) =>
        Mathf.Abs(a.r - b.r) < 0.01f && Mathf.Abs(a.g - b.g) < 0.01f && Mathf.Abs(a.b - b.b) < 0.01f && Mathf.Abs(a.a - b.a) < 0.01f;

    // The drawer's cached shapes with the depth they were built at and whether a fill was built.
    private static List<(float depth, bool fillBuilt)> Entries()
    {
        var depth = AccessTools.Field(shapeKeyType, "depth");
        var fillBuilt = AccessTools.Field(entryType, "fillBuilt");
        var list = new List<(float, bool)>();
        foreach (DictionaryEntry e in drawerCache) list.Add(((float)depth.GetValue(e.Key), (bool)fillBuilt.GetValue(e.Value)));
        return list;
    }

    // Two zone types as another mod would write them. Never registered on a map.
    private sealed class TestZoneWithOwnMaterial : Zone
    {
        public static readonly Material Look = SolidColorMaterials.NewSolidColorMaterial(new Color(1f, 0f, 1f, 0.5f), ShaderDatabase.MetaOverlay);
        public TestZoneWithOwnMaterial() { }
        public TestZoneWithOwnMaterial(ZoneManager manager) : base("BloTestZone", manager) { } // not translated
        protected override Color NextZoneColor => new Color(1f, 0f, 1f, 0.09f);
        protected override Material CreateMaterial() => Look;
    }

    private sealed class TestZoneWithVanillaMaterial : Zone
    {
        public TestZoneWithVanillaMaterial() { }
        public TestZoneWithVanillaMaterial(ZoneManager manager) : base("BloTestZone", manager) { } // not translated
        protected override Color NextZoneColor => new Color(0f, 1f, 1f, 0.09f);
    }
}
