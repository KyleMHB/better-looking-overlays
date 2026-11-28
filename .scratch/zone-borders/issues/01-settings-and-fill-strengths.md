# 01: Settings data and the three fill strengths

**What to build:** The mod gets its global settings, and the player can set how strong the zone fill, other-overlay fill and area fill are. Changing a fill updates the map at once: vanilla's zone fill takes the new alpha, and overlays and areas redraw with theirs. This lays down the settings plumbing every later ticket adds to.

**Blocked by:** None (can start immediately)

**Status:** ready-for-agent

**Recommended model:** sonnet

**Specification:** [Better Looking Overlays spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/zone-borders.md), sections "The look", "Rendering → Zones" (zone fill slider) and "Settings screen → Settings data".

- [ ] A global `ModSettings` holds the three fill values with the spec defaults (zone 9%, other overlay 9%, area 20%) and saves and loads them. It holds no save-game data.
- [ ] A postfix on `Zone.CreateMaterial` sets vanilla's zone fill alpha from the zone fill setting. Zone colour is still read live, never cached outside the mesh build.
- [ ] Changing a fill resets each zone's cached material, regenerates the zone meshes and clears the overlay mesh cache, only where the change affects them.
- [ ] A temporary, plain settings window with the three sliders (each showing a percentage) is enough here; ticket 07 replaces it with the final layout. All text goes through `Translate()` with `BetterLookingOverlays_` keys.
- [ ] Leftover code from earlier passes that the settings work makes unused is removed, including `OverlayLineWidth` (0.06) and the `Line` profile's use outside the selected zone.
- [ ] Check in game that colour and alpha set through the `MaterialPropertyBlock` show on the Transparent shader (an open question in the spec). If they don't, record what does and fix the overlay drawing.
- [ ] Both builds pass; in game, moving each slider visibly changes zones, a radius ring and the home area.
