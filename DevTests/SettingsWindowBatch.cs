using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using RimWorldDevTests;
using UnityEngine;
using Verse;

namespace BetterLookingOverlays.DevTests;

// The settings window with its live preview, opened over the test colony: screenshots with the shipped look and with other
// settings, the preview re-rendering for each setting and only then, and its camera and texture freed when the window closes.
// The layout and wording stay on TESTING.md's manual list.
public sealed class SettingsWindowBatch : Batch
{
    private static readonly FieldInfo CameraObject = AccessTools.Field(typeof(SettingsPreview), "cameraObject");
    private static readonly FieldInfo Texture = AccessTools.Field(typeof(SettingsPreview), "texture");
    private static readonly FieldInfo Rendered = AccessTools.Field(typeof(SettingsPreview), "rendered");
    private static readonly FieldInfo HasRendered = AccessTools.Field(typeof(SettingsPreview), "hasRendered");
    private static readonly FieldInfo DrawnThisRender = AccessTools.Field(typeof(SettingsPreview), "drawnThisRender");
    private static readonly FieldInfo WarnedNoPostRender = AccessTools.Field(typeof(SettingsPreview), "warnedNoPostRender");

    public override string Id => "blo-settings-window"; // not translated
    public override bool IsShowcase => true;
    public override int MapSize => 75;
    public override TimeSpan WallLimit => TimeSpan.FromMinutes(5);
    public override int SegmentCount => 1;
    public override IReadOnlyList<PlannedCase> Plan { get; } = new[]
    {
        new PlannedCase("settings.window-shows-the-preview", Levels.Evidence),
        new PlannedCase("settings.preview-reacts-to-each-setting", Levels.Mechanical),
        new PlannedCase("settings.preview-idle-frames-do-not-render", Levels.Mechanical),
        new PlannedCase("settings.preview-freed-on-close", Levels.Mechanical),
    };

    public override IEnumerable<Wait> Segment(int index, BatchContext ctx)
    {
        Kit.RemoveStartingColonists(ctx);
        Find.CameraDriver.JumpToCurrentMapLoc(ctx.Map.Center);
        var mod = LoadedModManager.ModHandles.OfType<BetterLookingOverlaysMod>().First();
        var settings = OverlayProbe.Settings;
        var dialog = new Dialog_ModSettings(mod);
        Find.WindowStack.Add(dialog);
        yield return Wait.Frames(15);

        var shots = new List<string>();
        foreach (var w in OverlayProbe.Shoot(ctx, "settings-window-default", shots, 10)) yield return w;
        var shows = ctx.Begin("settings.window-shows-the-preview");
        shows.Step(Find.WindowStack.IsOpen(dialog), "the settings window is open");
        shows.Step(CameraObject.GetValue(null) != null, "the preview created its camera");
        shows.Step(Texture.GetValue(null) != null && (bool)HasRendered.GetValue(null), "the preview rendered into its texture");
        shows.Step(!(bool)WarnedNoPostRender.GetValue(null), "the preview camera delivered its post-render callback (no warning)");

        // Each setting, one at a time from the default: the snapshot of what the preview drew must change.
        var mutations = new (string name, Action apply, Action undo)[]
        {
            ("zoneFill", () => settings.zoneFill = 0.3f, () => settings.zoneFill = BetterLookingOverlaysSettings.DefaultZoneFill),
            ("overlayFill", () => settings.overlayFill = 0.4f, () => settings.overlayFill = BetterLookingOverlaysSettings.DefaultOverlayFill),
            ("areaFill", () => settings.areaFill = 0.5f, () => settings.areaFill = BetterLookingOverlaysSettings.DefaultAreaFill),
            ("lineStyle", () => settings.lineStyle = LineStyle.Dotted, () => settings.lineStyle = LineStyle.Solid),
            ("roundedCorners", () => settings.roundedCorners = true, () => settings.roundedCorners = false),
            ("fillPatterns", () => settings.fillPatterns = true, () => settings.fillPatterns = false),
            ("growingPattern", () => { settings.fillPatterns = true; ZonePatterns.SetPattern(ZonePatterns.GrowingKey, FillPattern.Crosshatch); },
                () => { settings.fillPatterns = false; settings.zonePatterns.Clear(); }),
        };
        var reacts = ctx.Begin("settings.preview-reacts-to-each-setting");
        foreach (var (name, apply, undo) in mutations)
        {
            object before = Rendered.GetValue(null);
            apply();
            yield return Wait.Frames(4);
            object after = Rendered.GetValue(null);
            reacts.Observe(name, !after.Equals(before) ? "re-rendered" : "unchanged"); // not translated
            reacts.Step(!after.Equals(before), $"changing {name} re-rendered the preview"); // not translated
            undo();
            yield return Wait.Frames(4);
        }
        reacts.Conclude();

        // Several settings at once, to photograph the preview away from its default look.
        settings.lineStyle = LineStyle.Dashed;
        settings.roundedCorners = true;
        settings.fillPatterns = true;
        settings.zoneNames = ZoneNameMode.Always;
        settings.zoneFill = 0.25f;
        foreach (var w in OverlayProbe.Shoot(ctx, "settings-window-changed", shots, 10)) yield return w;
        shows.Evidence("screenshots " + string.Join(", ", shots)); // not translated
        shows.Step(shots.Count == 2, "the window was photographed with the shipped look and with dashed rounded patterned zones and labels");
        shows.Conclude();

        // Idle frames: nothing changed, so the camera must not render. Count renders through the preview's own flag.
        OverlayProbe.ResetSettings();
        yield return Wait.Frames(6);
        DrawnThisRender.SetValue(null, false);
        yield return Wait.Frames(30);
        bool renderedWhileIdle = (bool)DrawnThisRender.GetValue(null);
        var idle = ctx.Begin("settings.preview-idle-frames-do-not-render").Observe("renderedDuring30IdleFrames", renderedWhileIdle);
        idle.Check(!renderedWhileIdle, "the preview camera rendered during 30 frames with no setting changed"); // not translated

        // Closing the window frees the camera, texture and meshes.
        dialog.Close();
        yield return Wait.Frames(10);
        var freed = ctx.Begin("settings.preview-freed-on-close");
        freed.Step(!Find.WindowStack.IsOpen(dialog), "the settings window closed");
        freed.Step(CameraObject.GetValue(null) == null, "the preview camera was destroyed");
        freed.Step(Texture.GetValue(null) == null, "the preview render texture was released");
        freed.Conclude();
    }
}
