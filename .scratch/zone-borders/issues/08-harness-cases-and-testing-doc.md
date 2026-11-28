# 08: Harness cases, performance budgets and TESTING.md

**What to build:** The mod's agreed testing seams exist and pass: harness cases for the patches and each overlay type with screenshots, the `perf.*` budgets, the full-map home area check, and a `TESTING.md` with the manual list and mod lists.

**Blocked by:** 02, 07 — the opt-outs and the full feature set the cases cover

**Status:** ready-for-agent

**Recommended model:** sonnet

**Specification:** [Better Looking Overlays spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/zone-borders.md), "Testing seams". Read the Templates RimWorld agent read route for the RimWorld Dev Tests harness before starting.

- [ ] Harness cases confirm the `DrawFieldEdges`, `DrawRadiusRing`, `Area.MarkForDraw`, `Zone.AddCell` and `RemoveCell`, `Zone.CreateMaterial` and `ThingOverlaysOnGUI` patches are applied.
- [ ] Each overlay type draws without errors and records a screenshot for the user to judge: zones, areas, radius rings, placement previews, pens, the selected zone, patterns and floor labels.
- [ ] A home area covering a whole 250×250 map renders with a screenshot. If 32-bit index meshes fail, the area mesh is split into chunks under 65k vertices.
- [ ] `perf.*` cases time the spec's budgets: section rebuild < 0.5 ms, 20 mortar rings < 0.5 ms per frame and never more than vanilla per cached overlay, full-map home area rebuild < 30 ms and draw no more than vanilla, preview < 5 ms per change with no render in unchanged frames, 100 floor labels < 1 ms per frame. The shared `perf` batch with Dubs runs too.
- [ ] `TESTING.md` follows the Templates template and lists the manual checks (settings layout, preview reacting to each setting, Reset to defaults, the TD Pack and Labels on Floor notes) and the mod lists from the spec, including the 1.6 beta-branch smoke run at release.
- [ ] The harness run on the minimal mod list passes on 1.7, and the results are summarised in the ticket.
