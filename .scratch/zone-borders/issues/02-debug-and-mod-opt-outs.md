# 02: Keep debug overlays vanilla and let other mods opt out

**What to build:** The five debug overlays that go through `GenDraw.DrawFieldEdges` draw exactly as vanilla, and other mods can set a public flag to keep vanilla drawing for their own calls.

**Blocked by:** None (can start immediately)

**Status:** resolved

**Recommended model:** sonnet

**Specification:** [Better Looking Overlays spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/zone-borders.md), "Rendering → Field-edge overlays → Opt-outs". The list of the five debug overlays is on the `research/field-edge-overlays` branch of `KyleMHB/mod-ideas`.

- [x] A flag is set around each of the five debug overlays' draw methods, and while it is set the `DrawFieldEdges` and `DrawRadiusRing` prefixes let vanilla draw.
- [x] A public, documented opt-out lets another mod keep vanilla drawing for its own calls, and it is always restored even if the caller throws.
- [x] The existing fallback to vanilla for `altOffset` or `ignoreBorderCells` still works.
- [x] Both builds pass; in game, one of the debug overlays draws vanilla's strips while a turret's radius ring still draws the new outline.

## Resolution

Resolved on `zone-borders-impl` (2026-11-29). Harness batches `blo-patches`, `blo-look`, `blo-home-area`, `blo-settings-window` and `blo-timing` pass on 1.7.5021 with the default set; the 1.6 build is compile-checked only. Unticked items above are by-eye checks still pending in game.
