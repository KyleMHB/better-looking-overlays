using System;
using System.Collections.Generic;
using RimWorldDevTests;

namespace BetterLookingOverlays.DevTests;

public sealed class ModHarness : HarnessSettings
{
    public override string DisplayName => "Better Looking Overlays";
    public override string ArgPrefix => "blo";
    public override string PackageId => "kylemhb.betterlookingoverlays";
    public override Type ProductionType => typeof(BetterLookingOverlaysMod);
    public override string IdentityPrefix => "BloTest-";
    public override string EvidenceFolder => "BetterLookingOverlaysTests";
    public override string ColonyName => "Overlay Test Colony";
    public override string[] RuntimeFolders => new[] { "About", "1.6", "1.7", "Defs", "Patches", "Languages", "Textures", "Extras" };
    public override string[] RuntimeFiles => new[] { "LoadFolders.xml" };
    // Any error the mod logs fails the run: a drawing mod that throws in a per-frame patch spams the log and hides the overlay.
    public override bool FailOnModErrors => true;

    public override IEnumerable<Batch> CreateBatches() => new Batch[]
    {
        new PatchesBatch(), new LookBatch(), new HomeAreaBatch(), new SettingsWindowBatch(), new TimingBatch(), new BehaviourBatch(),
        // Films the Workshop footage; run on its own with --record, never under run-all.
        new ShowcaseBatch(), new PreviewBatch(),
        // Needs Build Coverage Preview loaded: run on its own with --mods coveragepreview, never under run-all.
        new CoveragePreviewBatch(),
    };

    // The look batches are showcases (their own camera, no progress panel over the screenshots) and take long: they run
    // under run-all like any other, in this order.
    public override IEnumerable<string> RunAll => new[] { "blo-patches", "blo-look", "blo-home-area", "blo-settings-window", "blo-timing", "blo-behaviour" };

    // Drawing a batch asks for every frame (an area marked for draw, a preview ring), run from the harness's own frame hook.
    public static Action FrameHook;
    public override void OnFrame() => FrameHook?.Invoke();

    // Settings and debug flags are process-wide and outlive the colony: put the shipped look back after every batch.
    public override void OnBatchEnd()
    {
        FrameHook = null;
        OverlayProbe.ResetSettings();
        Verse.DebugViewSettings.drawRegions = false;
        Verse.DebugViewSettings.drawRegionTraversal = false;
    }
}
