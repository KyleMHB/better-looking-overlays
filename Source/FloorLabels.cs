using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace BetterLookingOverlays;

// Zone names drawn as GUI text. Vanilla has no portable mesh text, and GUI text stays crisp at every
// zoom, reads zone.label live and draws above crops and items that would hide a floor-level label.
public static class FloorLabels
{
    // Root sizes the fade runs between: full at the starting zoom, gone at vanilla's Middle/Far boundary.
    private const float FullRootSize = 24f;
    private const float ZeroRootSize = 42f;
    private const float MinAlpha = 0.02f;

    private const float LightenToWhite = 0.35f;
    // Keeps the text inside the anchor cell's top-left corner.
    public const float OffsetX = 2f;
    public const float OffsetY = 1f;

    private class Anchor
    {
        public bool valid;
        public IntVec3 cell;
    }

    // Held weakly so removed zones fall out; nothing is added to the zone or the save.
    private static readonly ConditionalWeakTable<Zone, Anchor> anchors = new ConditionalWeakTable<Zone, Anchor>();

    // GenUI's width cache is keyed on the string alone, so it would hand back Small-font widths.
    private static readonly Dictionary<string, float> widths = new Dictionary<string, float>();
    private const int MaxCachedWidths = 512;

    // Called when a zone's cells change; the anchor is rescanned on the next draw.
    public static void Invalidate(Zone zone)
    {
        if (anchors.TryGetValue(zone, out Anchor anchor))
        {
            anchor.valid = false;
        }
    }

    public static void Draw()
    {
        if (!BetterLookingOverlaysMod.Settings.floorLabels || Event.current.type != EventType.Repaint)
        {
            return;
        }
        Map map = Find.CurrentMap;
        if (map == null || !OverlayDrawHandler.ShouldDrawZones || Find.ScreenshotModeHandler.Active)
        {
            return;
        }

        float alpha = FadeAlpha();
        if (alpha < MinAlpha)
        {
            return;
        }

        using var textScope = new TextScope();

        List<Zone> zones = map.zoneManager.AllZones;
        Rect screen = new Rect(0f, 0f, UI.screenWidth, UI.screenHeight);
        for (int i = 0; i < zones.Count; i++)
        {
            Zone zone = zones[i];
            if (zone.Hidden || zone.cells.Count == 0 || string.IsNullOrEmpty(zone.label))
            {
                continue;
            }
            IntVec3 cell = AnchorCell(zone);
            if (map.fogGrid.IsFogged(cell))
            {
                continue;
            }

            // Top-left corner of the anchor cell.
            Vector2 pos = new Vector3(cell.x, AltitudeLayer.MetaOverlays.AltitudeFor(), cell.z + 1f).MapToUIPosition();
            string text = zone.label;
            Rect rect = new Rect(pos.x + OffsetX, pos.y + OffsetY, TextWidth(text), Text.LineHeight);
            if (!rect.Overlaps(screen))
            {
                continue;
            }

            Color color = LabelColor(zone.color);
            color.a = alpha;
            GUI.color = color;
            Widgets.Label(rect, text);
        }
    }

    // Label text style (tiny, top-left, no wrap) for the scope's lifetime; the caller's font, anchor, wrap and
    // GUI colour come back on dispose. Shared with the settings preview.
    public readonly struct TextScope : System.IDisposable
    {
        private readonly GameFont font;
        private readonly TextAnchor anchor;
        private readonly bool wrap;
        private readonly Color color;

        public TextScope()
        {
            font = Text.Font;
            anchor = Text.Anchor;
            wrap = Text.WordWrap;
            color = GUI.color;
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.UpperLeft;
            Text.WordWrap = false;
        }

        public void Dispose()
        {
            Text.Font = font;
            Text.Anchor = anchor;
            Text.WordWrap = wrap;
            GUI.color = color;
        }
    }

    // The zone's colour, muted and lightened so it reads on any floor. Shared with the settings preview.
    public static Color LabelColor(Color zoneColor)
    {
        zoneColor.a = 1f;
        return Color.Lerp(OverlayTextures.Mute(zoneColor), Color.white, LightenToWhite);
    }

    // Smoothstep on pixels per cell, so UI scale and resolution do not skew the thresholds.
    private static float FadeAlpha()
    {
        float pixels = Find.CameraDriver.CellSizePixels;
        float full = UI.screenHeight / (2f * FullRootSize);
        float zero = UI.screenHeight / (2f * ZeroRootSize);
        float t = Mathf.Clamp01((pixels - zero) / (full - zero));
        return t * t * (3f - 2f * t);
    }

    // Highest z, then lowest x (the top-left cell). Shared with the settings preview.
    public static IntVec3 AnchorOf(List<IntVec3> cells)
    {
        IntVec3 best = cells[0];
        for (int i = 1; i < cells.Count; i++)
        {
            IntVec3 c = cells[i];
            if (c.z > best.z || (c.z == best.z && c.x < best.x))
            {
                best = c;
            }
        }
        return best;
    }

    private static IntVec3 AnchorCell(Zone zone)
    {
        Anchor anchor = anchors.GetOrCreateValue(zone);
        if (!anchor.valid)
        {
            anchor.cell = AnchorOf(zone.cells);
            anchor.valid = true;
        }
        return anchor.cell;
    }

    private static float TextWidth(string text)
    {
        if (!widths.TryGetValue(text, out float width))
        {
            if (widths.Count >= MaxCachedWidths)
            {
                widths.Clear();
            }
            width = Text.CalcSize(text).x;
            widths[text] = width;
        }
        return width;
    }
}

// Before vanilla's thing overlays, so zone names sit under stack counts, the colonist bar and the drag box.
[HarmonyPatch(typeof(ThingOverlays), nameof(ThingOverlays.ThingOverlaysOnGUI))]
public static class ThingOverlays_ThingOverlaysOnGUI_Patch
{
    public static bool Prefix()
    {
        FloorLabels.Draw();
        return true;
    }
}
