# 07: Final settings window with live preview

**What to build:** The mod settings window takes its final layout: notes, an Outline section, a Zone extras section and Reset to defaults, with a live preview beside the options that redraws whenever a setting changes. The preview works from the main menu with no map loaded.

**Blocked by:** 01, 03, 04, 05, 06 — every setting the window shows and the preview draws

**Status:** ready-for-agent

**Recommended model:** sonnet

**Specification:** [Better Looking Overlays spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/zone-borders.md), "Settings screen" (layout, settings data and live preview) and player-facing behaviour item 9.

- [ ] Layout, in one scrolling options column: the TD Pack note (only when TD Enhancement Pack is loaded, informational, never touching its settings), Outline (line style, rounded corners, three fill sliders), Zone extras (patterns with the per-type list, floor labels with the Labels on Floor note), then Reset to defaults.
- [ ] Reset to defaults resets everything without confirmation, including each type's pattern; other mods' types go back to none.
- [ ] The preview shows a growing zone, a stockpile, a dumping stockpile, a home area, a selected stockpile and a small radius ring, using the same geometry through a map-free cell shape.
- [ ] It renders through a private, lazily created orthographic camera with `cullingMask = 0`, into a cached render texture sized to the preview rect × 1.25 × UI scale, with `DrawMeshNow` from `OnPostRender`, in painter's order over an opaque floor colour. It is shown with `GUI.DrawTexture` inside a group so it clips to the window and scroll view.
- [ ] It redraws only when a setting changes and draws only on repaint. Labels are GUI text over it using the camera's cell-to-pixel mapping. The camera, render texture and meshes are freed in `WriteSettings`.
- [ ] Check in game the spec's open preview questions: whether a component in the mod's assembly receives `OnPostRender`, tint and sharpness at about 20 px per cell, and whether `Map/Transparent` writes depth. Record the answers in the ticket.
- [ ] All text uses `BetterLookingOverlays_` keys through `Translate()`; the translation check passes.
- [ ] Both builds pass; in game, the window opens from the main menu and in a loaded game, and the preview reacts to every setting.
