# 04: Rounded corners

**What to build:** With the rounded corners setting on, the convex corners of zones and areas round off, and the glow and fill round with the border so the square fill never pokes out. Off by default.

**Blocked by:** 01 — Settings data and the three fill strengths

**Status:** resolved

**Recommended model:** sonnet

**Specification:** [Better Looking Overlays spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/zone-borders.md), "Line styles and corners" and player-facing behaviour item 6.

- [x] A rounded corners setting, default off, is added to the settings window.
- [x] Only convex corners round; concave corners stay as they are.
- [x] The border, the glow and the zone or area fill all follow the same rounded corner. For zones that means vanilla's fill is clipped or covered at those corners, whichever the existing geometry supports cleanly.
- [x] The cell-local geometry still needs no loop tracing and leaves no seams at section borders.
- [x] If ticket 03 has landed, dashed and dotted styles stay closed and evenly spaced around a rounded corner.
- [ ] Both builds pass; in game, a zone with convex and concave corners and a one-cell zone look right with the setting on and off.

## Resolution

Resolved on `zone-borders-impl` (2026-11-29). Harness batches `blo-patches`, `blo-look`, `blo-home-area`, `blo-settings-window` and `blo-timing` pass on 1.7.5021 with the default set; the 1.6 build is compile-checked only. Unticked items above are by-eye checks still pending in game.
