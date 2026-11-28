using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace BetterLookingOverlays;

// Draws areas (home, allowed areas, roof areas, ...) with the zone look instead of vanilla's
// 33% cell fill (ours is lighter, see the area fill setting). Vanilla's own CellBoolDrawer dirty flag tells us when the area's cells changed:
// we never run that drawer, so the flag stays set until we consume it.
public static class AreaOutlines
{
    private static readonly AccessTools.FieldRef<Area, CellBoolDrawer> drawerRef =
        AccessTools.FieldRefAccess<Area, CellBoolDrawer>("drawer");
    private static readonly AccessTools.FieldRef<CellBoolDrawer, bool> dirtyRef =
        AccessTools.FieldRefAccess<CellBoolDrawer, bool>("dirty");

    private class State
    {
        public readonly List<IntVec3> cells = new List<IntVec3>();
        public bool built;
        public int lastDrawnFrame = -1;
    }

    private static readonly ConditionalWeakTable<Area, State> states = new ConditionalWeakTable<Area, State>();

    public static void Draw(Area area)
    {
        State state = states.GetOrCreateValue(area);
        // Several callers can mark the same area in one frame; vanilla draws it once.
        int frame = Time.frameCount;
        if (state.lastDrawnFrame == frame)
        {
            return;
        }
        state.lastDrawnFrame = frame;

        CellBoolDrawer drawer = drawerRef(area);
        if (!state.built || (drawer != null && dirtyRef(drawer)))
        {
            state.cells.Clear();
            state.cells.AddRange(area.ActiveCells);
            state.built = true;
            if (drawer != null)
            {
                dirtyRef(drawer) = false;
            }
        }

        FieldEdgeDrawer.Draw(state.cells, area.Map, OverlayTextures.Mute(area.Color),
            OverlayTextures.ZoneBorderWidth + OverlayTextures.ZoneGlowWidth,
            OverlayTextures.ZoneBorderFor(BetterLookingOverlaysMod.Settings.lineStyle),
            AltitudeLayer.MapDataOverlay.AltitudeFor(), RenderQueue, BetterLookingOverlaysMod.Settings.areaFill,
            BetterLookingOverlaysMod.Settings.ZoneCornerRadius);
    }

    // Vanilla's area render queue.
    private const int RenderQueue = 3650;
}
