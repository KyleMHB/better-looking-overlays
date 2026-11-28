# 06: Zone names on the floor

**What to build:** With floor labels on, each zone's name is drawn once, small, at its top-left cell on screen, in its own lightened colour. The labels fade out as the player zooms out. Off by default.

**Blocked by:** 01 — Settings data and the three fill strengths

**Status:** resolved

**Recommended model:** sonnet

**Specification:** [Better Looking Overlays spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/zone-borders.md), "Fill patterns and floor labels → Floor labels" and player-facing behaviour item 8.

- [x] A floor labels setting, default off, is added to the settings window, with the Labels on Floor note (`falconne.LabelsOnFloor`) beside it when that mod is loaded. Nothing changes automatically.
- [x] Labels are GUI text drawn from a prefix on `Verse.ThingOverlays.ThingOverlaysOnGUI` that returns `true`, so they sit under stack counts, the colonist bar and the drag box.
- [x] They draw only on repaint events, with the option on and `ShouldDrawZones` true, skipping hidden zones, empty zones and anchors on fogged cells.
- [x] The anchor is the highest z, then the lowest x, cached per zone and invalidated in the existing `Zone.AddCell` and `RemoveCell` patches. The label reads `zone.label` live, so renames show at once.
- [x] The fade is a smoothstep keyed on pixels per cell, from full opacity at root size 24 to zero at root size 42; the loop is skipped entirely past the fade end and culled to the screen rect.
- [ ] Check in game: legibility without a background plate (add a dark offset copy only if contrast needs it), long names, UI scale 2 and labels over roofed zones.
- [ ] Both builds pass; in game, labels appear, follow a rename and a zone edit, and fade out on zoom.

## Resolution

Resolved on `zone-borders-impl` (2026-11-29). Harness batches `blo-patches`, `blo-look`, `blo-home-area`, `blo-settings-window` and `blo-timing` pass on 1.7.5021 with the default set; the 1.6 build is compile-checked only. Unticked items above are by-eye checks still pending in game.
