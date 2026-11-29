"""Stitch the Workshop promo video from a blo-showcase run; every section moves, with no still images.

Usage:
  python tools/render_promo.py            # renders work/promo/better-looking-overlays-promo.mp4
  python tools/render_promo.py --stills   # also writes two stills per segment into work/promo/stills/

Each live segment is cut around a named mark, cropped to 16:9, scaled to 1920x1080 and captioned; a chip in the top-left
corner names the setting the segment shows. The title and end cards set their text over blurred, dimmed footage that keeps
playing. Sections fade to and from black; segments inside a section join with hard cuts. The video is silent. The run is
chosen as overlay_art.py describes.
"""
import subprocess
import sys

from PIL import Image

import overlay_art as art
from overlay_art import fit, font, setting_chip, shadowed

OUT_DIR = art.ROOT / "work" / "promo"
OUT = OUT_DIR / "better-looking-overlays-promo.mp4"
PARTS = OUT_DIR / "parts"
STILLS = OUT_DIR / "stills"
W, H, FPS = 1920, 1080, 30
FADE = 0.35
L = art.LEAD

# 16:9 crops (width, height, left, top) in 2560x1440 frame pixels, clear of the bottom bar.
WIDE = (2368, 1332, 96, 40)
CLOSE = (2048, 1152, 260, 40)
FLOOR_NAMES = (1280, 720, 380, 120)
STOCKPILE_WIDE = (960, 540, 745, 670)
STOCKPILE_CLOSE = (1280, 720, 1080, 455)
PATTERN_CLOSE = (2016, 1134, 352, 52)
WINDOW = (1920, 1080, 320, 180)

VANILLA = ("BetterLookingOverlays_VanillaZone", "", None)
OURS = ("BetterLookingOverlays_SettingsCategory", "", None)
PATTERNS = ["Diagonal", "Crosshatch", "Dots", "Horizontal", "Waves", "Vertical", "Grid", "Zigzag", "Bricks", "Rings", "Crosses"]

# A live segment: (mark, start offset, end offset, crop, caption, freeze seconds, chip or None).
# A chip is (Keyed label, value or Keyed value, switch on/off or None for a choice).
COMPARE = [
    ("compare-vanilla", L, 3.5, WIDE, "the base game: a faint fill, and no edge until you select a zone", 0, VANILLA),
    ("compare-ours", L, 3.5, WIDE, "with the mod: every zone and area outlined in its own colour", 0, OURS),
    ("compare-vanilla-2", L, 2.5, WIDE, "range rings and placement previews too", 0, VANILLA),
    ("compare-ours-2", L, 2.5, WIDE, "range rings and placement previews too", 0, OURS),
]
SELECTED = [
    ("selected-vanilla", L, 3.0, STOCKPILE_WIDE, "a selected zone in the base game", 0, VANILLA),
    ("selected-ours", L, 3.0, STOCKPILE_WIDE, "the selected zone's border turns brighter", 0, OURS),
]
LINES = [
    ("line-" + mark, L, 2.2, WIDE, "pick a line style", 0, ("BetterLookingOverlays_LineStyle", "BetterLookingOverlays_LineStyle_" + key, None))
    for mark, key in [("solid", "Solid"), ("dashed", "Dashed"), ("longdash", "LongDash"), ("dotted", "Dotted")]
]
CORNERS = [
    ("corners-off", L, 3.0, CLOSE, "square corners", 0, ("BetterLookingOverlays_RoundedCorners", "", False)),
    ("corners-on", L, 3.0, CLOSE, "or rounded ones", 0, ("BetterLookingOverlays_RoundedCorners", "", True)),
]
PATTERN_BEATS = [
    ("patterns-off", L, 3.0, PATTERN_CLOSE, "fill patterns tell zone types apart", 0, ("BetterLookingOverlays_FillPatterns", "", False)),
    ("patterns-on", L, 3.0, PATTERN_CLOSE, "each zone type gets its own pattern", 0, ("BetterLookingOverlays_FillPatterns", "", True)),
] + [
    ("pattern-" + p.lower(), L, 2.0, PATTERN_CLOSE, f"{len(PATTERNS)} patterns to choose from", 0,
     ("BetterLookingOverlays_FillPatterns", "BetterLookingOverlays_Pattern_" + p, None))
    for p in PATTERNS
]
HIGHLIGHT = [
    ("highlight-off", L, 3.0, STOCKPILE_CLOSE, "a selected stockpile", 0, ("BetterLookingOverlays_HighlightSelectedPattern", "", False)),
    ("highlight-on", L, 3.0, STOCKPILE_CLOSE, "its pattern can brighten with the border", 0, ("BetterLookingOverlays_HighlightSelectedPattern", "", True)),
]
LABELS = [
    ("labels-on", L, 3.0, FLOOR_NAMES, "zone names on the floor", 0, ("BetterLookingOverlays_FloorLabels", "", True)),
    ("labels-zoom", 0.4, ("labels-zoomed", 1.2), CLOSE, "they fade out as you zoom out", 0, ("BetterLookingOverlays_FloorLabels", "", True)),
]
FILL = [
    ("fill-default", L, 3.0, WIDE, "set how strong the fills are", 0, ("BetterLookingOverlays_ZoneFill", "9", None)),
    ("fill-strong", L, 3.0, WIDE, "set how strong the fills are", 0, ("BetterLookingOverlays_ZoneFill", "30", None)),
]
SETTINGS = [
    ("settings-default", L, 2.5, WINDOW, "change it all in the mod settings", 0, None),
    ("settings-dashed", L, 2.5, WINDOW, "with a live preview", 0, None),
    ("settings-rounded", L, 2.5, WINDOW, "with a live preview", 0, None),
    ("settings-patterns", L, 2.5, WINDOW, "with a live preview", 0, None),
    ("settings-labels", L, 2.5, WINDOW, "with a live preview", 0.6, None),
]

# A card's footage: (mark, start offset, crop).
TITLE_FOOTAGE = ("compare-ours", L, WIDE)
END_FOOTAGE = ("fill-default", L, WIDE)

# (name, kind, content, seconds for cards)
SECTIONS = [
    ("title", "card", "title", 4.0),
    ("compare", "live", COMPARE, None),
    ("selected", "live", SELECTED, None),
    ("lines", "live", LINES, None),
    ("corners", "live", CORNERS, None),
    ("patterns", "live", PATTERN_BEATS, None),
    ("highlight", "live", HIGHLIGHT, None),
    ("labels", "live", LABELS, None),
    ("fill", "live", FILL, None),
    ("settings", "live", SETTINGS, None),
    ("end", "card", "end", 4.0),
]


def duration(path):
    out = subprocess.run([art.tool("ffprobe"), "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", str(path)],
                         check=True, capture_output=True, text=True).stdout
    return float(out.strip())


# ---------- overlays and cards (PIL) ----------

def caption_png(text, path, chip=None):
    """A full-frame transparent layer with a dark band and the caption at the bottom, and the setting's chip at the top left."""
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    band = 104
    img.alpha_composite(Image.new("RGBA", (W, band), (0, 0, 0, 160)), (0, H - band))
    shadowed(img, (W / 2, H - band / 2), text, fit(text, 50, W - 120), fill=art.CREAM)
    if chip:
        label, on = art.chip_text(chip)
        setting_chip(img, (28, 28), label, on, W - 56, size=30)
    img.save(path)


def dimmed():
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    img.alpha_composite(Image.new("RGBA", (W, H), (0, 0, 0, 170)))
    return img


def title_overlay(path):
    img = dimmed()
    shadowed(img, (W / 2, 360), "better looking", font(170), fill=art.CREAM, blur=8, offset=5)
    shadowed(img, (W / 2, 560), "overlays", font(170), fill=(142, 213, 255, 255), blur=8, offset=5)
    line = "one clean outline for zones, areas, ranges and previews"
    shadowed(img, (W / 2, 780), line, fit(line, 50, W - 160), fill=art.CREAM)
    img.save(path)


def end_overlay(path):
    img = dimmed()
    shadowed(img, (W / 2, 450), "better looking overlays", fit("better looking overlays", 130, W - 160), blur=8, offset=5)
    shadowed(img, (W / 2, 610), "on the steam workshop", font(64), fill=art.CREAM)
    versions = art.supported_versions()
    listed = " and ".join([", ".join(versions[:-1]), versions[-1]] if len(versions) > 1 else versions)
    shadowed(img, (W / 2, 700), f"for rimworld {listed}", font(40), fill=art.MUTED)
    img.save(path)


# ---------- rendering ----------

ENCODE = ["-c:v", "libx264", "-preset", "slow", "-crf", "16", "-pix_fmt", "yuv420p", "-r", str(FPS), "-an"]


def render_card(run, marks, name, source, seconds):
    overlay = PARTS / f"{name}-overlay.png"
    (title_overlay if source == "title" else end_overlay)(overlay)
    mark, offset, (cw, ch, cx, cy) = TITLE_FOOTAGE if source == "title" else END_FOOTAGE
    start = max(0.0, marks[mark] + offset)
    out = PARTS / f"{name}.mp4"
    # The first frame is the video's preview on Steam, Discord and YouTube, so the title opens on its text, not black.
    fade_in = "" if source == "title" else f"fade=t=in:st=0:d={FADE},"
    chain = (f"[0:v]crop={cw}:{ch}:{cx}:{cy},scale={W}:{H}:flags=lanczos,setsar=1,fps={FPS},gblur=sigma=14[v];"
             f"[v][1:v]overlay=0:0:format=auto,format=yuv420p,"
             f"{fade_in}fade=t=out:st={seconds - FADE:.3f}:d={FADE}[out]")
    subprocess.run([art.tool("ffmpeg"), "-v", "error", "-y", "-ss", f"{start:.3f}", "-t", f"{seconds:.3f}",
                    "-i", str(run / "build.mp4"), "-i", str(overlay), "-filter_complex", chain, "-map", "[out]",
                    "-t", f"{seconds:.3f}", *ENCODE, str(out)], check=True)
    return out


def render_live(run, marks, name, segments):
    pieces, report = [], []
    for i, (mark, begin, finish, (cw, ch, cx, cy), text, freeze, chip) in enumerate(segments):
        assert abs(cw / ch - 16 / 9) < 0.01, f"{name} segment {i} crop is not 16:9"
        start = max(0.0, marks[mark] + begin)
        span = art.end_time(marks, mark, finish) - start
        seconds = span + freeze
        cap = PARTS / f"{name}-{i}-caption.png"
        caption_png(text, cap, chip)
        chain = f"[0:v]crop={cw}:{ch}:{cx}:{cy},scale={W}:{H}:flags=lanczos,setsar=1,fps={FPS}"
        if freeze:
            chain += f",tpad=stop_mode=clone:stop_duration={freeze}"
        chain += "[v];[v][1:v]overlay=0:0:format=auto,format=yuv420p"
        if i == 0:
            chain += f",fade=t=in:st=0:d={FADE}"
        if i == len(segments) - 1:
            chain += f",fade=t=out:st={seconds - FADE:.3f}:d={FADE}"
        out = PARTS / f"{name}-{i}.mp4"
        subprocess.run([art.tool("ffmpeg"), "-v", "error", "-y", "-ss", f"{start:.3f}", "-t", f"{span:.3f}",
                        "-i", str(run / "build.mp4"), "-i", str(cap), "-filter_complex", chain + "[out]", "-map", "[out]",
                        "-t", f"{seconds:.3f}", *ENCODE, str(out)], check=True)
        pieces.append(out)
        report.append((f"{name}-{i}: {text}", duration(out), f"{mark} {start:.2f}-{start + span:.2f} s"))
    return pieces, report


def concat(pieces, out):
    listing = PARTS / "concat.txt"
    listing.write_text("".join(f"file '{p.as_posix()}'\n" for p in pieces), encoding="utf-8")
    subprocess.run([art.tool("ffmpeg"), "-v", "error", "-y", "-f", "concat", "-safe", "0", "-i", str(listing),
                    "-c", "copy", "-movflags", "+faststart", str(out)], check=True)


def main(argv):
    run = art.run_folder()
    marks = art.mark_times(run)
    PARTS.mkdir(parents=True, exist_ok=True)
    pieces, timeline = [], []
    for name, kind, content, seconds in SECTIONS:
        if kind == "card":
            out = render_card(run, marks, name, content, seconds)
            pieces.append(out)
            timeline.append((name, duration(out), "card"))
        else:
            parts, report = render_live(run, marks, name, content)
            pieces += parts
            timeline += report
    concat(pieces, OUT)
    print(f"Wrote {OUT.relative_to(art.ROOT)} ({OUT.stat().st_size / 1e6:.2f} MB, {duration(OUT):.2f} s) from {run.name}")
    if "--stills" in argv:
        STILLS.mkdir(parents=True, exist_ok=True)
    t = 0.0
    for i, (label, seconds, note) in enumerate(timeline):
        print(f"  {t:6.2f}-{t + seconds:6.2f}  {label}  ({note})")
        if "--stills" in argv:
            for tag, at in (("a", t + seconds * 0.45), ("b", t + seconds - FADE - 0.15)):
                path = STILLS / f"{i:02d}{tag}-{label.split(':')[0]}.png"
                subprocess.run([art.tool("ffmpeg"), "-v", "error", "-y", "-ss", f"{at:.3f}", "-i", str(OUT), "-frames:v", "1",
                                str(path)], check=True)
        t += seconds


if __name__ == "__main__":
    main(sys.argv[1:])
