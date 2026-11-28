# 05: Fill patterns per zone type

**What to build:** With fill patterns on, each zone type shows a pattern in its fill, and the player can change the pattern for each type, including zone types added by other mods. Off by default.

**Blocked by:** 01 — Settings data and the three fill strengths

**Status:** resolved

**Recommended model:** sonnet

**Specification:** [Better Looking Overlays spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/zone-borders.md), "Fill patterns and floor labels → Patterns" and player-facing behaviour item 7.

- [x] The choices are none, diagonal, crosshatch, dots, horizontal and waves, each with a translated name.
- [x] Defaults: growing zone dots, stockpile crosshatch, dumping stockpile diagonal hatch, fishing zone horizontal waves, zone types from other mods none.
- [x] Choices are stored in mod settings keyed by the zone class's full name; the dumping stockpile preset has a key of its own. Zone classes from other mods are found at load (subclasses of `Zone`) and listed with their mod's name.
- [ ] The pattern draws in the fill only, at about 18% alpha, in the zone's live colour. It is aligned to the world grid, so it lines up across neighbouring zones and never shifts on edit.
- [x] The settings window gets a patterns toggle, with the per-type list shown only while patterns are on; vanilla types first, then other mods' types tagged with their mod.
- [x] Changing the toggle or a type's pattern regenerates the zone meshes.
- [ ] Both builds pass; in game, each vanilla zone type shows its default pattern and changing one type's pattern updates only that type.

## Resolution

Resolved on `zone-borders-impl` (2026-11-29). Harness batches `blo-patches`, `blo-look`, `blo-home-area`, `blo-settings-window` and `blo-timing` pass on 1.7.5021 with the default set; the 1.6 build is compile-checked only. Unticked items above are by-eye checks still pending in game.
