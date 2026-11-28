# 03: Line styles for zones and areas

**What to build:** The player picks solid, dashed, long dash or dotted for the border line of zones and areas. Only the border line is patterned; the glow and fill stay continuous. Overlays and the selected-zone line stay solid.

**Blocked by:** 01 — Settings data and the three fill strengths

**Status:** resolved

**Recommended model:** sonnet

**Specification:** [Better Looking Overlays spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/zone-borders.md), "Line styles and corners" and the line-style row of "The look".

- [x] The line style is one global setting, default solid, added to the settings window.
- [x] The pattern is laid out per cell side with U running 0 to 1 and centred on cell corners, so every corner stays closed: dashed has a 0.35-cell gap mid-side, long dash a 0.2-cell gap, dotted 4 dots per cell.
- [x] The pattern depends only on the cell: it never shifts when a zone is edited and it matches across section seams.
- [x] The profile texture gains width along U for the pattern (the prototype used 64 columns), masked in the border rows only, so the glow is unchanged.
- [x] Border width stays 0.04 cells at alpha 0.7 for every style.
- [x] Changing the style regenerates zone and area meshes.
- [ ] Both builds pass; in game, each style shows on a zone with inside and outside corners and across a section border, with a selected zone still reading as a solid line.

## Resolution

Resolved on `zone-borders-impl` (2026-11-29). Harness batches `blo-patches`, `blo-look`, `blo-home-area`, `blo-settings-window` and `blo-timing` pass on 1.7.5021 with the default set; the 1.6 build is compile-checked only. Unticked items above are by-eye checks still pending in game.
