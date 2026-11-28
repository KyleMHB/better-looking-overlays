using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace BetterLookingOverlays;

// Draws each zone's pattern over its fill as one textured quad per cell. Every quad uses the full 0..1 UV
// range of a one-cell tile, so the pattern is fixed to the world grid and never shifts when a zone is edited.
public class SectionLayer_ZonePatterns : SectionLayer
{
    private readonly Dictionary<Zone, FillPattern> patternByZone = new Dictionary<Zone, FillPattern>();
    private readonly SectionLayer_ZoneBorders.ZoneShape shape = new SectionLayer_ZoneBorders.ZoneShape();

    public SectionLayer_ZonePatterns(Section section) : base(section)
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
        if (BetterLookingOverlaysMod.Settings.fillPatterns && OverlayDrawHandler.ShouldDrawZones)
        {
            base.DrawLayer();
        }
    }

    public override void Regenerate()
    {
        ClearSubMeshes(MeshParts.All);
        if (BetterLookingOverlaysMod.Settings.fillPatterns)
        {
            Map map = Map;
            ZoneManager zoneManager = map.zoneManager;
            // Just under the border strips (same queue), so the border draws on top.
            float y = AltitudeLayer.Zone.AltitudeFor(1f) - 0.001f;
            CellRect rect = section.CellRect;
            rect.ClipInsideMap(map);
            patternByZone.Clear();
            float radius = BetterLookingOverlaysMod.Settings.ZoneCornerRadius;
            shape.map = map;
            foreach (IntVec3 c in rect)
            {
                Zone zone = zoneManager.ZoneAt(c);
                if (zone == null || zone.Hidden)
                {
                    continue;
                }
                if (!patternByZone.TryGetValue(zone, out FillPattern pattern))
                {
                    pattern = ZonePatterns.PatternFor(ZonePatterns.KeyFor(zone));
                    patternByZone[zone] = pattern;
                }
                if (pattern == FillPattern.None)
                {
                    continue;
                }
                LayerSubMesh subMesh = GetSubMesh(MaterialFor(zone, pattern));
                if (radius > 0f)
                {
                    // Cut at rounded corners like the fill below it; the UVs stay the cell's 0..1 tile.
                    shape.zone = zone;
                    OutlineGeometry.AddCellFill(shape, c.x, c.z, y, Vector3.zero, radius, subMesh.verts, subMesh.uvs, subMesh.tris);
                }
                else
                {
                    AddQuad(subMesh, c.x, c.z, y);
                }
            }
            shape.zone = null;
            patternByZone.Clear();
        }
        FinalizeMesh(MeshParts.All);
    }

    private static void AddQuad(LayerSubMesh subMesh, int x, int z, float y)
    {
        int start = subMesh.verts.Count;
        subMesh.verts.Add(new Vector3(x, y, z));
        subMesh.verts.Add(new Vector3(x, y, z + 1));
        subMesh.verts.Add(new Vector3(x + 1, y, z + 1));
        subMesh.verts.Add(new Vector3(x + 1, y, z));
        subMesh.uvs.Add(new Vector3(0f, 0f, 0f));
        subMesh.uvs.Add(new Vector3(0f, 1f, 0f));
        subMesh.uvs.Add(new Vector3(1f, 1f, 0f));
        subMesh.uvs.Add(new Vector3(1f, 0f, 0f));
        subMesh.tris.Add(start);
        subMesh.tris.Add(start + 1);
        subMesh.tris.Add(start + 2);
        subMesh.tris.Add(start);
        subMesh.tris.Add(start + 2);
        subMesh.tris.Add(start + 3);
    }

    // The zone's live colour, read at mesh build; zone colour changes already rebuild zone meshes.
    private static Material MaterialFor(Zone zone, FillPattern pattern)
    {
        Color color = zone.color;
        color.a = ZonePatterns.Alpha;
        return MaterialPool.MatFrom(PatternTextures.For(pattern), ShaderDatabase.Transparent, color, SectionLayer_ZoneBorders.RenderQueue);
    }
}
