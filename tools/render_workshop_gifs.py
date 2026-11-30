"""Cut the Workshop description GIFs from a blo-showcase run.

Usage:
  python tools/render_workshop_gifs.py                        # every GIF into docs/images/workshop/
  python tools/render_workshop_gifs.py blo-patterns           # one GIF by name

Each GIF is a few segments cut around the batch's marks, cropped to the subject and joined with hard cuts, so it loops on
the change it shows. A segment may carry a label (Keyed label, value, switch) drawn as a chip in its top-left corner. The
run is chosen as overlay_art.py describes.
"""
import subprocess
import sys

from PIL import Image

import overlay_art as art

OUT = art.ROOT / "docs" / "images" / "workshop"
PARTS = art.ROOT / "work" / "gifs"
FPS = 12
L = art.LEAD

# Crops are (width, height, left, top) in 2560x1440 frame pixels. The batch films two cameras: WIDE holds the whole scene
# (zones, allowed area and the placement ring), CLOSE holds the four zones, and the others are tighter on one part.
WIDE = (2368, 1332, 96, 40)
ZONES = (1600, 900, 90, 380)
CLOSE = (2048, 1152, 260, 40)
FLOOR_NAMES = (1280, 720, 380, 120)
STOCKPILE_WIDE = (960, 540, 745, 670)
STOCKPILE_CLOSE = (1280, 720, 1080, 455)
PATTERN_CLOSE = (2016, 1134, 352, 52)
STOCKPILE_CORNER = (480, 270, 1840, 935)

PATTERNS = ["Diagonal", "Crosshatch", "Dots", "Horizontal", "Waves", "Vertical", "Grid", "Zigzag", "Bricks", "Rings", "Crosses"]
LINE_STYLES = [("solid", "Solid"), ("dashed", "Dashed"), ("longdash", "LongDash"), ("dotted", "Dotted")]

# name: (width, [(mark, start offset, end offset, crop, label or None), ...]). Offsets are seconds from the mark; every
# segment of a GIF has the crop aspect of its first.
GIFS = {
    # The same colony as the base game draws it, then with the mod.
    "blo-vanilla-vs-ours": (640, [
        ("compare-vanilla", L, 3.5, WIDE, ("BetterLookingOverlays_VanillaZone", "", None)),
        ("compare-ours", L, 3.5, WIDE, ("BetterLookingOverlays_SettingsCategory", "", None)),
    ]),
    # A selected stockpile: vanilla's edge strips, then the brighter border.
    "blo-selected-zone": (560, [
        ("selected-vanilla", L, 3.0, STOCKPILE_WIDE, ("BetterLookingOverlays_VanillaZone", "", None)),
        ("selected-ours", L, 3.0, STOCKPILE_WIDE, ("BetterLookingOverlays_SettingsCategory", "", None)),
    ]),
    # The stockpile's outer corner enlarged with patterns off, so a one-cell dash reads (the selected line is always solid).
    "blo-line-styles": (640, [
        ("lineup-line-" + mark, L, 2.2, STOCKPILE_CORNER, ("BetterLookingOverlays_LineStyle", "BetterLookingOverlays_LineStyle_" + key, None))
        for mark, key in LINE_STYLES
    ]),
    "blo-rounded-corners": (600, [
        ("corners-off", L, 3.0, CLOSE, ("BetterLookingOverlays_RoundedCorners", "", False)),
        ("corners-on", L, 3.0, CLOSE, ("BetterLookingOverlays_RoundedCorners", "", True)),
    ]),
    # Patterns off, each zone type's default, then all eleven in turn. Close and tight: the lines are faint by design.
    "blo-patterns": (640, [
        ("patterns-off", L, 3.0, PATTERN_CLOSE, ("BetterLookingOverlays_FillPatterns", "", False)),
        ("patterns-on", L, 3.0, PATTERN_CLOSE, ("BetterLookingOverlays_FillPatterns", "", True)),
    ] + [
        ("pattern-" + p.lower(), L, 2.0, PATTERN_CLOSE, ("BetterLookingOverlays_FillPatterns", "BetterLookingOverlays_Pattern_" + p, None))
        for p in PATTERNS
    ]),
    "blo-highlight": (560, [
        ("highlight-off", L, 3.0, STOCKPILE_CLOSE, ("BetterLookingOverlays_HighlightSelectedPattern", "", False)),
        ("highlight-on", L, 3.0, STOCKPILE_CLOSE, ("BetterLookingOverlays_HighlightSelectedPattern", "", True)),
    ]),
    # The names appear, then fade as the camera pulls out.
    "blo-floor-labels": (600, [
        ("labels-off", L, 2.5, FLOOR_NAMES, ("BetterLookingOverlays_FloorLabels", "", False)),
        ("labels-on", L, 3.0, FLOOR_NAMES, ("BetterLookingOverlays_FloorLabels", "", True)),
        ("labels-zoom", 0.4, ("labels-zoomed", 1.2), CLOSE, ("BetterLookingOverlays_FloorLabels", "", True)),
    ]),
    "blo-fill-strength": (600, [
        ("fill-default", L, 3.0, WIDE, ("BetterLookingOverlays_ZoneFill", "9", None)),
        ("fill-strong", L, 3.0, WIDE, ("BetterLookingOverlays_ZoneFill", "30", None)),
    ]),
}


def label_png(label, size, path):
    """A transparent layer the size of the GIF with the segment's chip in its top-left corner."""
    img = Image.new("RGBA", size, (0, 0, 0, 0))
    if label:
        text, on = art.chip_text(label)
        art.setting_chip(img, (10, 10), text, on, size[0] - 20, size=max(14, round(size[0] / 30)))
    img.save(path)


def render(name, width, segments):
    run = art.run_folder()
    marks = art.mark_times(run)
    w0, h0 = segments[0][3][:2]
    height = round(width * h0 / w0 / 2) * 2
    PARTS.mkdir(parents=True, exist_ok=True)
    inputs, parts, labels = ["-i", str(run / "build.mp4")], [], []
    for i, (mark, begin, finish, (w, h, x, y), label) in enumerate(segments):
        start = max(0.0, marks[mark] + begin)
        end = art.end_time(marks, mark, finish)
        png = PARTS / f"{name}-{i}.png"
        label_png(label, (width, height), png)
        inputs += ["-i", str(png)]
        parts.append(f"[0:v]trim=start={start:.3f}:end={end:.3f},setpts=PTS-STARTPTS,crop={w}:{h}:{x}:{y},"
                     f"fps={FPS},scale={width}:{height}:flags=lanczos,setsar=1[c{i}];[c{i}][{i + 1}:v]overlay=0:0[s{i}]")
        labels.append(f"[s{i}]")
    joined = f"{''.join(labels)}concat=n={len(labels)}:v=1:a=0[v]" if len(labels) > 1 else "[s0]null[v]"
    # More colours than usual: the faint pattern lines and the glow's falloff band into steps at 96.
    graph = (";".join(parts) + f";{joined};[v]split[a][b];[a]palettegen=max_colors=192:stats_mode=diff[p];"
             "[b][p]paletteuse=dither=none:diff_mode=rectangle")
    OUT.mkdir(parents=True, exist_ok=True)
    out = OUT / (name + ".gif")
    subprocess.run([art.tool("ffmpeg"), "-v", "error", "-y", *inputs, "-filter_complex", graph, "-loop", "0", str(out)],
                   check=True)
    print(f"Wrote {out.relative_to(art.ROOT)} ({out.stat().st_size / 1e6:.2f} MB) from {run.name}")


if __name__ == "__main__":
    wanted = sys.argv[1:]
    unknown = [n for n in wanted if n not in GIFS]
    if unknown:
        sys.exit(f"unknown GIF {unknown}; choose from {', '.join(GIFS)}")
    for gif, (width, segments) in GIFS.items():
        if not wanted or gif in wanted:
            render(gif, width, segments)
