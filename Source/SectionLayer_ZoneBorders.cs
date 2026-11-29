using RimWorld;
using UnityEngine;
using Verse;

namespace BetterLookingOverlays;

// Draws every zone's border and inward glow over vanilla's faint fill (SectionLayer_Zones, alpha 0.09).
// The game finds SectionLayer subclasses by reflection, so this needs no registration.
public class SectionLayer_ZoneBorders : SectionLayer
{
    public const int RenderQueue = 3601;

    private readonly ZoneShape shape = new ZoneShape();
    // Per regeneration, so a stockpile's filter is scanned once per zone rather than once per cell.
    private readonly System.Collections.Generic.Dictionary<Zone, bool> vanillaByZone = new System.Collections.Generic.Dictionary<Zone, bool>();

    public SectionLayer_ZoneBorders(Section section) : base(section)
    {
        relevantChangeTypes = MapMeshFlagDefOf.Zone;
    }

    // Same conditions as vanilla's zone layer.
    public override bool Visible =>
        DebugViewSettings.drawWorldOverlays
        && !WorldComponent_GravshipController.CutsceneInProgress
        && !WorldComponent_GravshipController.GravshipRenderInProgess;

    public override void DrawLayer()
    {
        if (OverlayDrawHandler.ShouldDrawZones)
        {
            base.DrawLayer();
        }
    }

    public override void Regenerate()
    {
        ClearSubMeshes(MeshParts.All);
        Map map = Map;
        ZoneManager zoneManager = map.zoneManager;
        float y = AltitudeLayer.Zone.AltitudeFor(1f);
        CellRect rect = section.CellRect;
        rect.ClipInsideMap(map);
        shape.map = map;
        float radius = BetterLookingOverlaysMod.Settings.ZoneCornerRadius;
        foreach (IntVec3 c in rect)
        {
            Zone zone = zoneManager.ZoneAt(c);
            if (zone == null || zone.Hidden)
            {
                continue;
            }
            shape.zone = zone;
            if (!vanillaByZone.TryGetValue(zone, out bool vanilla))
            {
                vanilla = ZonePatterns.IsVanilla(zone);
                vanillaByZone[zone] = vanilla;
            }
            if (vanilla)
            {
                // No border. Vanilla's fill layer is off while corners are rounded, so its square fill is drawn here.
                if (radius > 0f)
                {
                    LayerSubMesh squareMesh = GetSubMesh(zone.Material);
                    OutlineGeometry.AddCellFill(shape, c.x, c.z, AltitudeLayer.Zone.AltitudeFor(), Vector3.zero, 0f,
                        squareMesh.verts, squareMesh.uvs, squareMesh.tris);
                }
                continue;
            }
            LayerSubMesh subMesh = GetSubMesh(MaterialFor(zone));
            OutlineGeometry.AddCellEdges(shape, c.x, c.z, OverlayTextures.ZoneBorderWidth + OverlayTextures.ZoneGlowWidth,
                y, Vector3.zero, subMesh.verts, subMesh.uvs, subMesh.tris, radius);
            if (radius > 0f)
            {
                // Vanilla's square fill is switched off while corners are rounded (RoundedZoneFill_Patch), so it is drawn here.
                LayerSubMesh fillMesh = GetSubMesh(zone.Material);
                OutlineGeometry.AddCellFill(shape, c.x, c.z, AltitudeLayer.Zone.AltitudeFor(), Vector3.zero, radius,
                    fillMesh.verts, fillMesh.uvs, fillMesh.tris);
            }
        }
        shape.zone = null;
        vanillaByZone.Clear();
        FinalizeMesh(MeshParts.All);
    }

    // Zone colours carry a low fill alpha; the border uses the colour at full strength.
    private static Material MaterialFor(Zone zone)
    {
        Color color = zone.color;
        color.a = 1f;
        color = OverlayTextures.Mute(color);
        return MaterialPool.MatFrom(OverlayTextures.ZoneBorderFor(BetterLookingOverlaysMod.Settings.lineStyle), ShaderDatabase.Transparent, color, RenderQueue);
    }

    public class ZoneShape : CellShape
    {
        public Map map;
        public Zone zone;

        public override bool Inside(int x, int z)
        {
            IntVec3 c = new IntVec3(x, 0, z);
            return !c.InBounds(map) || map.zoneManager.ZoneAt(c) == zone;
        }
    }
}
