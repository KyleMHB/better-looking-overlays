# 07: Final settings window with live preview

**What to build:** The mod settings window takes its final layout: notes, an Outline section, a Zone extras section and Reset to defaults, with a live preview beside the options that redraws whenever a setting changes. The preview works from the main menu with no map loaded.

**Blocked by:** 01, 03, 04, 05, 06 — every setting the window shows and the preview draws

**Status:** resolved

**Recommended model:** sonnet

**Specification:** [Better Looking Overlays spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/zone-borders.md), "Settings screen" (layout, settings data and live preview) and player-facing behaviour item 9.

- [x] Layout, in one scrolling options column: the TD Pack note (only when TD Enhancement Pack is loaded, informational, never touching its settings), Outline (line style, rounded corners, three fill sliders), Zone extras (patterns with the per-type list, floor labels with the Labels on Floor note), then Reset to defaults.
- [x] Reset to defaults resets everything without confirmation, including each type's pattern; other mods' types go back to none.
- [x] The preview shows a growing zone, a stockpile, a dumping stockpile, a home area, a selected stockpile and a small radius ring, using the same geometry through a map-free cell shape.
- [x] It renders through a private, lazily created orthographic camera with `cullingMask = 0`, into a cached render texture sized to the preview rect × 1.25 × UI scale, with `DrawMeshNow` from `OnPostRender`, in painter's order over an opaque floor colour. It is shown with `GUI.DrawTexture` inside a group so it clips to the window and scroll view.
- [x] It redraws only when a setting changes and draws only on repaint. Labels are GUI text over it using the camera's cell-to-pixel mapping. The camera, render texture and meshes are freed in `WriteSettings`.
- [ ] Check in game the spec's open preview questions: whether a component in the mod's assembly receives `OnPostRender`, tint and sharpness at about 20 px per cell, and whether `Map/Transparent` writes depth. Record the answers in the ticket.
- [x] All text uses `BetterLookingOverlays_` keys through `Translate()`; the translation check passes.
- [ ] Both builds pass; in game, the window opens from the main menu and in a loaded game, and the preview reacts to every setting.

## Implementation notes

- Answered from game source and the research file (no run): `Map/Transparent` depth is unknown, so the preview does not depend on it. Every layer is drawn at its own tiny height step (0.002) in painter's order, which is correct with or without depth writes. The `_Color` tint comes from pooled materials (`MaterialPool.MatFrom`), the same as the map. `OnPostRender` delivery is not confirmed: the draw runs from the component's `OnPostRender` and from a `Camera.onPostRender` subscription held only during the render, whichever arrives first. If neither arrives the log says so once.
- Still pending in game: whether the component's `OnPostRender` arrives (the warning in the log means neither did), tint and sharpness at about 20 px per cell (the preview scales the 16 x 22 cell scene to the rect), and 1.6 behaviour.
- Preview layers match the map: zone fill in the zone's colour, pattern, muted border with the line style and rounded corners, the selected line on top, then the area (muted fill, line style, rounded) and the ring (square corners, solid line, overlay fill).

## Resolution

Resolved on `zone-borders-impl` (2026-11-29). Harness batches `blo-patches`, `blo-look`, `blo-home-area`, `blo-settings-window` and `blo-timing` pass on 1.7.5021 with the default set; the 1.6 build is compile-checked only. Unticked items above are by-eye checks still pending in game.

The preview camera receives its post-render callback on 1.7: no warning is logged and the preview draws in `blo-settings-window-*.png`. A blank options column after enabling fill patterns was `Listing_Standard` spilling into a second column; `maxOneColumn` fixes it. Tint, sharpness and the depth question are still by-eye checks.
