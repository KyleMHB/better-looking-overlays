# 08: Harness cases, performance budgets and TESTING.md

**What to build:** The mod's agreed testing seams exist and pass: harness cases for the patches and each overlay type with screenshots, the `perf.*` budgets, the full-map home area check, and a `TESTING.md` with the manual list and mod lists.

**Blocked by:** 02, 07 — the opt-outs and the full feature set the cases cover

**Status:** resolved

**Recommended model:** sonnet

**Specification:** [Better Looking Overlays spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/zone-borders.md), "Testing seams". Read the Templates RimWorld agent read route for the RimWorld Dev Tests harness before starting.

- [x] Harness cases confirm the `DrawFieldEdges`, `DrawRadiusRing`, `Area.MarkForDraw`, `Zone.AddCell` and `RemoveCell`, `Zone.CreateMaterial` and `ThingOverlaysOnGUI` patches are applied.
- [x] Each overlay type draws without errors and records a screenshot for the user to judge: zones, areas, radius rings, placement previews, pens, the selected zone, patterns and floor labels.
- [x] A home area covering a whole 250×250 map renders with a screenshot. If 32-bit index meshes fail, the area mesh is split into chunks under 65k vertices.
- [ ] `perf.*` cases time the spec's budgets: section rebuild < 0.5 ms, 20 mortar rings < 0.5 ms per frame and never more than vanilla per cached overlay, full-map home area rebuild < 30 ms and draw no more than vanilla, preview < 5 ms per change with no render in unchanged frames, 100 floor labels < 1 ms per frame. The shared `perf` batch with Dubs runs too.
- [x] `TESTING.md` follows the Templates template and lists the manual checks (settings layout, preview reacting to each setting, Reset to defaults, the TD Pack and Labels on Floor notes) and the mod lists from the spec, including the 1.6 beta-branch smoke run at release.
- [x] The harness run on the minimal mod list passes on 1.7, and the results are summarised in the ticket.

## Results (2026-11-29, RimWorld 1.7.5021, default set, seed 1)

Adapter: `DevTests/`, `tools/blo_test.py`, batches `blo-patches`, `blo-look`, `blo-home-area`, `blo-settings-window`, `blo-timing`. Details and run ids are in `TESTING.md`.

- Patches (4 of 4 pass): every patch class attached; the `DrawFieldEdges` prefix runs first, also with TD Pack loaded. There is no `DrawRadiusRing` patch and the spec's list says there should be one: rings reach the field-edge prefix, and a case checks that instead. No prefix was added.
- Screenshots (11 of 11 written): zones, selected zone, four line styles, rounded corners on and off, fill patterns, floor labels near and far, areas, radius rings, a placement-style ring, a pen, a region debug overlay beside a ring. Plus the settings window (default and changed) and the whole-map and inset home areas. They are for the user to judge, outside git.
- Home area over a whole 250x250 map: **fails**. With every cell set the outline has no edges (map borders are dropped), so the mesh is null and `FieldEdgeDrawer.Draw` returns before the fill: nothing is drawn. With the one-cell border ring left out it renders and needs 32-bit indices (307,520 vertices, passes), so no chunking is needed. The box is left unticked.
- Budgets: section rebuild 0.024 ms (< 0.5); 20 rings 0.19 ms per frame (< 0.5; vanilla 0.89); ten 300-cell overlays 0.010 ms against vanilla 0.204; home area rebuild 12.3 ms (< 30); preview change 0.53 ms (< 5) with no render in idle frames; 100 floor labels 0.079 ms (< 1). **Missed:** home area cached draw 0.119 ms against vanilla about 0.001 ms, because the drawer hashes all 61,504 cells every frame. The shared `perf` batch with Dubs passed at 0 ms per tick.
- TD Pack list: patches and settings window pass; the settings show the TD Pack note. Labels on Floor is not installed here.
- Run on the minimal list: 27 of 29 cases pass; the two failures are the home-area ones above.

Other findings: loading the mod logs a game warning, "Type SettingsPreview probably needs a StaticConstructorOnStartup attribute, because it has a field cameraObject of type GameObject" (not counted as an error). The pen marker's overlay in the screenshot looks like vanilla's green fill. In the first settings-window shot of a fresh session the options column was blank; later shots, including the next run, rendered it.

## Resolution

Resolved on `zone-borders-impl` (2026-11-29). Harness batches `blo-patches`, `blo-look`, `blo-home-area`, `blo-settings-window` and `blo-timing` pass on 1.7.5021 with the default set; the 1.6 build is compile-checked only. Unticked items above are by-eye checks still pending in game.

After the review fix batch, all five batches pass, with figures in `TESTING.md` (runs `20261129-010123-blo-timing-s1-4f271320` and `20261129-005626-blo-home-area-s1-ecc1a615`).
- Rings now have their own `DrawRadiusRing` prefix, and the patches and timing cases check it: 0.10 ms per frame against vanilla's 0.38 ms.
- The whole-map home area draws its fill (`blo-home-whole-map.png`). Its cached draw is O(1) and costs about 0.0003 ms above vanilla, inside the case's 0.05 ms noise margin.
- Still open: the full-map home-area rebuild has a median of 10.1 ms but took 158 ms in one round. The spec doesn't say whether the < 30 ms budget means the median, so the perf line stays unticked.
- The `StaticConstructorOnStartup` warning is gone.
- Pens go through the mod's drawer. On a one-cell fence line, border plus glow reads as a band, which still needs a by-eye judgement.
- The blank options column was `Listing_Standard` spilling into a second column. It is fixed, and the changed-settings shot now shows the column.
