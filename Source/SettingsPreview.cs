using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace BetterLookingOverlays;

// The settings window's live preview: a small made-up scene drawn with the same geometry, textures and colours
// as the map, but through a map-free cell shape and a private camera, so it works from the main menu.
// Directly drawing meshes from a GUI repaint draws nothing on RimWorld 1.7, so the scene is rendered into a cached
// RenderTexture the way vanilla renders pawn portraits, and only when a setting (or the size) changed.
[StaticConstructorOnStartup]
public static class SettingsPreview
{
    // Scene size in cells; the view is centred on it and scaled to fit the rect.
    public const int SceneWidth = 16;
    public const int SceneHeight = 22;

    private const float Supersample = 1.25f;
    // Layers are told apart by a tiny height step, so overlapping translucent draws stay in painter's order
    // whether or not the shader writes depth (DrawMeshNow ignores render queues).
    private const float LayerStep = 0.002f;
    private static readonly Color FloorColor = new Color(0.33f, 0.30f, 0.26f);

    private enum Kind
    {
        Zone,
        Area,
        Ring,
    }

    private class Shape : CellShape
    {
        private readonly bool[] grid = new bool[SceneWidth * SceneHeight];
        public readonly List<IntVec3> cells = new List<IntVec3>();

        // Unlike the map's shapes, outside the scene is outside the shape, so every edge is drawn.
        public override bool Inside(int x, int z) => x >= 0 && z >= 0 && x < SceneWidth && z < SceneHeight && grid[z * SceneWidth + x];

        public void AddRect(int x, int z, int width, int height)
        {
            for (int i = x; i < x + width; i++)
            {
                for (int j = z; j < z + height; j++)
                {
                    Add(i, j);
                }
            }
        }

        public void AddDisc(int cx, int cz, float radius)
        {
            for (int i = cx - 4; i <= cx + 4; i++)
            {
                for (int j = cz - 4; j <= cz + 4; j++)
                {
                    if ((i - cx) * (i - cx) + (j - cz) * (j - cz) <= radius * radius)
                    {
                        Add(i, j);
                    }
                }
            }
        }

        private void Add(int x, int z)
        {
            if (x >= 0 && z >= 0 && x < SceneWidth && z < SceneHeight && !grid[z * SceneWidth + x])
            {
                grid[z * SceneWidth + x] = true;
                cells.Add(new IntVec3(x, 0, z));
            }
        }
    }

    private class Item
    {
        public Kind kind;
        public Color color;
        public bool selected;
        public string patternKey;
        public string labelKey;
        public Shape shape = new Shape();
        // Highest z, then lowest x, as in game.
        public IntVec3 labelCell;
    }

    private struct Draw
    {
        public Mesh mesh;
        public Material material;
        public float y;
    }

    // The settings the picture depends on; floor labels are plain GUI text and are not part of it.
    private struct Snapshot : System.IEquatable<Snapshot>
    {
        public float zoneFill, overlayFill, areaFill;
        public LineStyle lineStyle;
        public bool rounded, patterns, highlightSelectedPattern;
        // Pattern choices are compared through ZoneFill.Revision, which moves on every change of them.
        public int revision;
        public int width, height;

        public bool Equals(Snapshot o) => zoneFill == o.zoneFill && overlayFill == o.overlayFill && areaFill == o.areaFill
            && lineStyle == o.lineStyle && rounded == o.rounded && patterns == o.patterns
            && highlightSelectedPattern == o.highlightSelectedPattern && revision == o.revision
            && width == o.width && height == o.height;

        public override bool Equals(object obj) => obj is Snapshot o && Equals(o);

        public override int GetHashCode() => width ^ height;
    }

    private static readonly List<Item> scene = BuildScene();
    private static readonly List<Draw> draws = new List<Draw>();
    private static readonly List<Vector3> verts = new List<Vector3>();
    private static readonly List<Vector3> uvs = new List<Vector3>();
    private static readonly List<int> tris = new List<int>();

    private static GameObject cameraObject;
    private static Camera camera;
    private static RenderTexture texture;
    private static Snapshot rendered;
    private static bool hasRendered;
    private static bool drawnThisRender;
    private static bool warnedNoPostRender;

    private static List<Item> BuildScene()
    {
        List<Item> items = new List<Item>();

        Item growing = new Item { kind = Kind.Zone, color = new Color(0.78f, 0.74f, 0.28f), patternKey = ZonePatterns.GrowingKey, labelKey = "BetterLookingOverlays_PreviewGrowing" };
        growing.shape.AddRect(0, 16, 8, 5);
        growing.shape.AddRect(8, 18, 4, 3);
        items.Add(growing);

        Item dumping = new Item { kind = Kind.Zone, color = new Color(0.86f, 0.46f, 0.34f), patternKey = ZonePatterns.DumpingKey, labelKey = "BetterLookingOverlays_PreviewDumping" };
        dumping.shape.AddRect(0, 10, 8, 5);
        items.Add(dumping);

        Item stockpile = new Item { kind = Kind.Zone, color = new Color(0.38f, 0.60f, 0.92f), patternKey = ZonePatterns.StockpileKey, labelKey = "BetterLookingOverlays_PreviewStockpile" };
        stockpile.shape.AddRect(9, 10, 6, 5);
        items.Add(stockpile);

        Item selected = new Item { kind = Kind.Zone, selected = true, color = new Color(0.72f, 0.45f, 0.86f), patternKey = ZonePatterns.StockpileKey, labelKey = "BetterLookingOverlays_PreviewSelected" };
        selected.shape.AddRect(0, 5, 5, 4);
        items.Add(selected);

        Item home = new Item { kind = Kind.Area, color = new Color(0.30f, 0.78f, 0.36f), patternKey = typeof(RimWorld.Area_Home).FullName };
        home.shape.AddRect(6, 0, 10, 4);
        home.shape.AddRect(8, 4, 6, 3);
        items.Add(home);

        Item ring = new Item { kind = Kind.Ring, color = new Color(1f, 0.55f, 0.20f) };
        ring.shape.AddDisc(2, 2, 2.4f);
        items.Add(ring);

        foreach (Item item in items)
        {
            item.labelCell = FloorLabels.AnchorOf(item.shape.cells);
        }
        return items;
    }

    // Draws the preview into rect, in window coordinates. Everything is clipped to the rect.
    public static void DoPreview(Rect rect)
    {
        Widgets.BeginGroup(rect);
        if (Event.current.type == EventType.Repaint)
        {
            Vector2 size = rect.size;
            Render(size);
            Rect local = new Rect(0f, 0f, size.x, size.y);
            if (texture != null)
            {
                GUI.DrawTexture(local, texture);
            }
            DoLabels(size);
        }
        Widgets.EndGroup();
        Widgets.DrawBox(rect);
    }

    private static float CellPixels(Vector2 size) => Mathf.Max(4f, Mathf.Floor(Mathf.Min(size.x / SceneWidth, size.y / SceneHeight)));

    private static void Render(Vector2 size)
    {
        int width = Mathf.Max(1, Mathf.RoundToInt(size.x * Prefs.UIScale * Supersample));
        int height = Mathf.Max(1, Mathf.RoundToInt(size.y * Prefs.UIScale * Supersample));
        BetterLookingOverlaysSettings settings = BetterLookingOverlaysMod.Settings;
        Snapshot now = new Snapshot
        {
            zoneFill = settings.zoneFill,
            overlayFill = settings.overlayFill,
            areaFill = settings.areaFill,
            lineStyle = settings.lineStyle,
            rounded = settings.roundedCorners,
            patterns = settings.fillPatterns,
            highlightSelectedPattern = settings.highlightSelectedPattern,
            revision = ZoneFill.Revision,
            width = width,
            height = height,
        };
        if (hasRendered && texture != null && now.Equals(rendered))
        {
            return;
        }

        if (texture == null || texture.width != width || texture.height != height)
        {
            FreeTexture();
            texture = new RenderTexture(width, height, 24) { useMipMap = false, filterMode = FilterMode.Bilinear };
        }
        BuildDraws(settings);
        EnsureCamera();

        float cellPx = CellPixels(size);
        camera.orthographicSize = size.y / cellPx / 2f;
        camera.transform.position = new Vector3(SceneWidth / 2f, 10f, SceneHeight / 2f);

        drawnThisRender = false;
        Camera.onPostRender += OnCameraPostRender;
        // Rendering a camera mid-repaint leaves the render target, the GL matrices and the GUI matrix wherever the
        // camera put them, which blanks the rest of the window's GUI for the frame; put them all back.
        RenderTexture previousTarget = RenderTexture.active;
        Matrix4x4 previousGuiMatrix = GUI.matrix;
        Color previousGuiColor = GUI.color;
        GL.PushMatrix();
        try
        {
            camera.SetTargetBuffers(texture.colorBuffer, texture.depthBuffer);
            camera.Render();
        }
        finally
        {
            Camera.onPostRender -= OnCameraPostRender;
            camera.targetTexture = null;
            GL.PopMatrix();
            RenderTexture.active = previousTarget;
            GUI.matrix = previousGuiMatrix;
            GUI.color = previousGuiColor;
        }
        // Answers the open question of which callback this game version delivers; either one draws once.
        if (!drawnThisRender && !warnedNoPostRender)
        {
            warnedNoPostRender = true;
            Log.Warning("[Better Looking Overlays] The settings preview camera received no post-render callback, so the preview stays empty."); // not translated
        }

        rendered = now;
        hasRendered = true;
    }

    private static void EnsureCamera()
    {
        if (cameraObject != null)
        {
            return;
        }
        cameraObject = new GameObject("BLO.PreviewCamera", typeof(Camera), typeof(PreviewRenderer));
        cameraObject.SetActive(false);
        cameraObject.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        camera = cameraObject.GetComponent<Camera>();
        camera.orthographic = true;
        // Nothing from the map may draw into the preview, even with a game loaded.
        camera.cullingMask = 0;
        camera.clearFlags = CameraClearFlags.SolidColor;
        // Opaque, so the soft glow never composites against transparent black.
        camera.backgroundColor = FloorColor;
        camera.nearClipPlane = 5f;
        camera.farClipPlane = 12f;
    }

    // Both delivery routes funnel here; the first one of a render wins.
    private static void OnCameraPostRender(Camera source)
    {
        if (source == camera)
        {
            DrawAll();
        }
    }

    private static void DrawAll()
    {
        if (drawnThisRender)
        {
            return;
        }
        drawnThisRender = true;
        for (int i = 0; i < draws.Count; i++)
        {
            Draw d = draws[i];
            d.material.SetPass(0);
            Graphics.DrawMeshNow(d.mesh, Matrix4x4.TRS(new Vector3(0f, d.y, 0f), Quaternion.identity, Vector3.one));
        }
    }

    // Vanilla portrait cameras receive OnPostRender through a component on the camera's object.
    public class PreviewRenderer : MonoBehaviour
    {
        public void OnPostRender()
        {
            DrawAll();
        }
    }

    // Rebuilds what the map would draw for each item under the current settings. Layers back to front:
    // zone fill, zone pattern, zone border, selected line, then areas, then rings (same order as the map).
    private static void BuildDraws(BetterLookingOverlaysSettings settings)
    {
        FreeMeshes();
        float radius = settings.ZoneCornerRadius;
        float borderDepth = OverlayTextures.ZoneBorderWidth + OverlayTextures.ZoneGlowWidth;
        Texture2D borderTexture = OverlayTextures.ZoneBorderFor(settings.lineStyle);

        foreach (Item item in scene)
        {
            if (item.kind != Kind.Zone)
            {
                continue;
            }
            if (ZonePatterns.IsVanilla(item.patternKey))
            {
                // Vanilla's square 9% fill; its selection strips are approximated by a thin plain line.
                Color vanillaFill = item.color;
                vanillaFill.a = BetterLookingOverlaysSettings.DefaultZoneFill;
                AddFill(item, 0f, vanillaFill, 0);
                if (item.selected)
                {
                    Color strip = item.color;
                    strip.a = 1f;
                    AddEdges(item, OverlayTextures.SelectedZoneWidth, 0f, OverlayTextures.Line, strip, 3);
                }
                continue;
            }
            // SectionLayer_ZoneBorders (rounded) or vanilla's SectionLayer_Zones draws the fill with the zone's own colour.
            Color fill = item.color;
            fill.a = settings.zoneFill;
            AddFill(item, radius, fill, 0);

            FillPattern pattern = settings.fillPatterns ? ZonePatterns.PatternFor(item.patternKey) : FillPattern.None;
            if (pattern != FillPattern.None)
            {
                Color patternColor = item.color;
                patternColor.a = ZonePatterns.Alpha;
                AddPatternFill(item, radius, PatternTextures.For(pattern), patternColor, 1);
            }

            Color border = item.color;
            border.a = 1f;
            AddEdges(item, borderDepth, radius, borderTexture, OverlayTextures.Mute(border), 2);

            if (item.selected)
            {
                if (pattern != FillPattern.None && settings.highlightSelectedPattern)
                {
                    Color highlight = OverlayTextures.SelectedLineColor(item.color);
                    highlight.a = ZonePatterns.SelectedAlpha;
                    AddPatternFill(item, radius, PatternTextures.For(pattern), highlight, 3);
                }
                AddEdges(item, OverlayTextures.SelectedZoneDepth, radius, OverlayTextures.SelectedLineGlow, OverlayTextures.SelectedLineColor(item.color), 3);
            }
        }

        foreach (Item item in scene)
        {
            if (item.kind == Kind.Area)
            {
                Color muted = OverlayTextures.Mute(item.color);
                Color fill = muted;
                fill.a *= settings.areaFill;
                AddFill(item, radius, fill, 4);
                FillPattern pattern = settings.fillPatterns ? ZonePatterns.PatternFor(item.patternKey) : FillPattern.None;
                if (pattern != FillPattern.None)
                {
                    Color patternColor = muted;
                    patternColor.a = ZonePatterns.Alpha;
                    AddPatternFill(item, radius, PatternTextures.For(pattern), patternColor, 5);
                }
                AddEdges(item, borderDepth, radius, borderTexture, muted, 6);
            }
        }

        foreach (Item item in scene)
        {
            if (item.kind == Kind.Ring)
            {
                // Other overlays keep square corners and a solid line.
                Color muted = OverlayTextures.Mute(item.color);
                Color fill = muted;
                fill.a *= settings.overlayFill;
                AddFill(item, 0f, fill, 7);
                AddEdges(item, borderDepth, 0f, OverlayTextures.ZoneBorderGlow, muted, 8);
            }
        }
    }

    private static void AddFill(Item item, float radius, Color color, int layer)
    {
        if (color.a <= 0f)
        {
            return;
        }
        AddPatternFill(item, radius, BaseContent.WhiteTex, color, layer);
    }

    private static void AddPatternFill(Item item, float radius, Texture2D texture, Color color, int layer)
    {
        verts.Clear();
        uvs.Clear();
        tris.Clear();
        foreach (IntVec3 c in item.shape.cells)
        {
            OutlineGeometry.AddCellFill(item.shape, c.x, c.z, 0f, Vector3.zero, radius, verts, uvs, tris);
        }
        Commit(texture, color, layer);
    }

    private static void AddEdges(Item item, float depth, float radius, Texture2D texture, Color color, int layer)
    {
        verts.Clear();
        uvs.Clear();
        tris.Clear();
        foreach (IntVec3 c in item.shape.cells)
        {
            OutlineGeometry.AddCellEdges(item.shape, c.x, c.z, depth, 0f, Vector3.zero, verts, uvs, tris, radius);
        }
        Commit(texture, color, layer);
    }

    private static void Commit(Texture2D texture, Color color, int layer)
    {
        if (verts.Count == 0)
        {
            return;
        }
        Mesh mesh = new Mesh { name = "BLO.PreviewMesh" };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        draws.Add(new Draw
        {
            mesh = mesh,
            material = MaterialPool.MatFrom(texture, ShaderDatabase.Transparent, color),
            y = layer * LayerStep,
        });
    }

    // Zone names over the picture, in the same style as on the map. Toggling them needs no re-render.
    private static void DoLabels(Vector2 size)
    {
        ZoneNameMode mode = BetterLookingOverlaysMod.Settings.zoneNames;
        if (mode == ZoneNameMode.Off)
        {
            return;
        }
        float cellPx = CellPixels(size);
        float minX = SceneWidth / 2f - size.x / cellPx / 2f;
        float topZ = SceneHeight / 2f + size.y / cellPx / 2f;
        // On hover, only the zone under the mouse is named, as on the map. Inside the group the mouse is local.
        Vector2 mouse = Event.current.mousePosition;
        int mouseX = Mathf.FloorToInt(mouse.x / cellPx + minX);
        int mouseZ = Mathf.FloorToInt(topZ - mouse.y / cellPx);
        bool mouseInside = mouse.x >= 0f && mouse.y >= 0f && mouse.x < size.x && mouse.y < size.y;

        using var textScope = new FloorLabels.TextScope();
        foreach (Item item in scene)
        {
            if (item.labelKey == null || (mode == ZoneNameMode.OnHover && !(mouseInside && item.shape.Inside(mouseX, mouseZ))))
            {
                continue;
            }
            string text = item.labelKey.Translate();
            Rect rect = new Rect((item.labelCell.x - minX) * cellPx + FloorLabels.OffsetX,
                (topZ - (item.labelCell.z + 1)) * cellPx + FloorLabels.OffsetY, Text.CalcSize(text).x, Text.LineHeight);
            GUI.color = FloorLabels.LabelColor(item.color);
            Widgets.Label(rect, text);
        }
    }

    private static void FreeMeshes()
    {
        foreach (Draw d in draws)
        {
            Object.Destroy(d.mesh);
        }
        draws.Clear();
    }

    private static void FreeTexture()
    {
        if (texture != null)
        {
            texture.Release();
            Object.Destroy(texture);
            texture = null;
        }
        hasRendered = false;
    }

    // Called when the settings window closes; everything is created again on the next open.
    public static void Free()
    {
        FreeMeshes();
        FreeTexture();
        if (cameraObject != null)
        {
            Object.Destroy(cameraObject);
            cameraObject = null;
            camera = null;
        }
    }
}
